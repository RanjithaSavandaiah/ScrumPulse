namespace ScrumPulse.Application.Sagas.WorkItemCompletion;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Application.Specifications;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Entities;

/// <summary>Completes a work item step by step, and undoes the finished steps when one fails.</summary>
public class WorkItemCompletionSaga(
    IEnumerable<ISagaStep<WorkItemCompletionContext>> steps,
    IUnitOfWork unitOfWork,
    ILogger<WorkItemCompletionSaga>? logger = null) : ISagaOrchestrator<WorkItemCompletionContext, WorkItemDto>
{
    private readonly List<ISagaStep<WorkItemCompletionContext>> _steps = [.. steps];

    [ActivatorUtilitiesConstructor]
    public WorkItemCompletionSaga(
        ValidateQualityGatesStep step1,
        TransitionWorkItemStatusStep step2,
        RecalculateSprintVelocityStep step3,
        IUnitOfWork unitOfWork,
        ILogger<WorkItemCompletionSaga>? logger = null)
        : this([step1, step2, step3], unitOfWork, logger)
    {
    }

    public async Task<SagaOutcome<WorkItemDto>> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        List<string> executedSteps = [];
        List<string> compensatedSteps = [];

        foreach (var step in _steps)
        {
            try
            {
                var success = await step.ExecuteAsync(context, cancellationToken);
                if (!success)
                {
                    logger?.LogWarning("Saga failed at step {StepName} for work item {WorkItemId}", step.StepName, context.WorkItemId);
                    await CompensateExecutedStepsAsync(executedSteps, compensatedSteps, context, cancellationToken);
                    return new SagaRolledBack<WorkItemDto>($"Saga failed at step: {step.StepName}", executedSteps, compensatedSteps);
                }
                executedSteps.Add(step.StepName);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                logger?.LogWarning(exception, "Work item {WorkItemId} changed while it was being completed", context.WorkItemId);
                await CompensateExecutedStepsAsync(executedSteps, compensatedSteps, context, cancellationToken);
                return new SagaRolledBack<WorkItemDto>("Somebody else just changed this item. Refresh and try again.", executedSteps, compensatedSteps);
            }
            catch (Exception exception)
            {
                logger?.LogError(exception, "Unhandled exception at saga step {StepName} for work item {WorkItemId}", step.StepName, context.WorkItemId);
                await CompensateExecutedStepsAsync(executedSteps, compensatedSteps, context, cancellationToken);
                return new SagaRolledBack<WorkItemDto>($"Exception at step {step.StepName}: {exception.Message}", executedSteps, compensatedSteps);
            }
        }

        var workItemRepo = unitOfWork.Repository<WorkItem>();
        var refreshedItem = await workItemRepo.FirstOrDefaultAsync(new WorkItemWithRelationsByIdSpecification(context.WorkItemId), cancellationToken);
        var item = refreshedItem ?? context.WorkItem!;

        return new SagaCompleted<WorkItemDto>(item.ToDto(), executedSteps);
    }

    private async Task CompensateExecutedStepsAsync(
        List<string> executedSteps,
        List<string> compensatedSteps,
        WorkItemCompletionContext context,
        CancellationToken cancellationToken)
    {
        for (var index = _steps.Count - 1; index >= 0; index--)
        {
            var step = _steps[index];
            if (executedSteps.Contains(step.StepName))
            {
                try
                {
                    await step.CompensateAsync(context, cancellationToken);
                    compensatedSteps.Add(step.StepName);
                }
                catch (Exception exception)
                {
                    // The other steps still have to be undone.
                    logger?.LogError(exception, "Failed to compensate saga step {StepName} for work item {WorkItemId}", step.StepName, context.WorkItemId);
                }
            }
        }
    }
}
