namespace ScrumPulse.Tests.Architecture;

using ScrumPulse.Application.DTOs;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Application.Sagas;
using ScrumPulse.Application.Sagas.WorkItemCompletion;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Repositories;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class SagaOrchestrationTests
{
    private (AppDbContext db, WorkItemCompletionSaga saga, EfUnitOfWork uow) CreateTestEnvironment()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_SagaTest_{Guid.NewGuid()}")
            .Options;

        var dbContext = new AppDbContext(options);
        var eventDispatcher = new DomainEventDispatcher(
            new ServiceCollection().BuildServiceProvider(),
            NullLogger<DomainEventDispatcher>.Instance);
        var uow = new EfUnitOfWork(dbContext, eventDispatcher, NullLogger<EfUnitOfWork>.Instance);

        var step1 = new ValidateQualityGatesStep(uow);
        var step2 = new TransitionWorkItemStatusStep(uow);
        var step3 = new RecalculateSprintVelocityStep(uow);

        var saga = new WorkItemCompletionSaga(step1, step2, step3, uow);
        return (dbContext, saga, uow);
    }

    [Fact]
    public async Task WorkItemCompletionSaga_ExecutesAllStepsSuccessfully()
    {
        var (dbContext, saga, _) = CreateTestEnvironment();

        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Sprint 1", DeliveredStoryPoints = 10 };
        var workItem = new WorkItem
        {
            Id = Guid.NewGuid(),
            Key = "SP-201",
            Title = "Implement Distributed Saga",
            StoryPoints = 8,
            SprintId = sprint.Id,
            Status = WorkItemStatus.InQa,
            DorAcceptanceCriteriaDefined = true,
            DodUnitTestsPassed = true
        };

        dbContext.Sprints.Add(sprint);
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync();

        var context = new WorkItemCompletionContext { WorkItemId = workItem.Id };
        var result = await saga.ExecuteAsync(context);

        var completed = Assert.IsType<SagaCompleted<WorkItemDto>>(result);
        Assert.Equal(WorkItemStatus.Done, completed.Result.Status);
        Assert.Equal(3, result.ExecutedSteps.Count);
        Assert.Empty(result.CompensatedSteps);

        var updatedSprint = await dbContext.Sprints.FindAsync(sprint.Id);
        Assert.Equal(18, updatedSprint!.DeliveredStoryPoints);
    }

    [Fact]
    public async Task WorkItemCompletionSaga_CompensatesExecutedSteps_WhenFailureOccurs()
    {
        var (dbContext, _, uow) = CreateTestEnvironment();

        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Sprint 1", DeliveredStoryPoints = 10 };
        var workItem = new WorkItem
        {
            Id = Guid.NewGuid(),
            Key = "SP-202",
            Title = "Rollback Test",
            StoryPoints = 5,
            SprintId = sprint.Id,
            Status = WorkItemStatus.InQa,
            DorAcceptanceCriteriaDefined = true,
            DodUnitTestsPassed = true
        };

        dbContext.Sprints.Add(sprint);
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync();

        var step1 = new ValidateQualityGatesStep(uow);
        var step2 = new TransitionWorkItemStatusStep(uow);
        var step3 = new RecalculateSprintVelocityStep(uow);

        var context = new WorkItemCompletionContext { WorkItemId = workItem.Id };

        await step1.ExecuteAsync(context);
        await step2.ExecuteAsync(context);

        await step3.ExecuteAsync(context);
        Assert.Equal(15, sprint.DeliveredStoryPoints);

        await step3.CompensateAsync(context);
        await step2.CompensateAsync(context);

        Assert.Equal(10, sprint.DeliveredStoryPoints);
        Assert.Equal(WorkItemStatus.InQa, workItem.Status);
    }

    [Fact]
    public async Task WorkItemCompletionSaga_WhenWorkItemNotFound_FailsAtStep1WithoutCompensation()
    {
        var (_, saga, _) = CreateTestEnvironment();
        var context = new WorkItemCompletionContext { WorkItemId = Guid.NewGuid() };

        var result = await saga.ExecuteAsync(context);

        var rolledBack = Assert.IsType<SagaRolledBack<WorkItemDto>>(result);
        Assert.Contains("ValidateQualityGates", rolledBack.Reason);
        Assert.Empty(result.ExecutedSteps);
        Assert.Empty(result.CompensatedSteps);
    }

    [Fact]
    public async Task WorkItemCompletionSaga_WhenStepThrows_CompensatesPreviousStepsAndReturnsFailure()
    {
        var (dbContext, _, uow) = CreateTestEnvironment();

        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Sprint Error Test", DeliveredStoryPoints = 5 };
        var workItem = new WorkItem
        {
            Id = Guid.NewGuid(),
            Key = "SP-301",
            Title = "Error Recovery Test",
            StoryPoints = 3,
            SprintId = sprint.Id,
            Status = WorkItemStatus.InQa,
            DorAcceptanceCriteriaDefined = true,
            DodUnitTestsPassed = true
        };

        dbContext.Sprints.Add(sprint);
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync();

        var step1 = new ValidateQualityGatesStep(uow);
        var step2 = new TransitionWorkItemStatusStep(uow);
        var faultyStep = new FaultyStep("FaultyExternalService");

        var customSaga = new WorkItemCompletionSaga([step1, step2, faultyStep], uow);
        var context = new WorkItemCompletionContext { WorkItemId = workItem.Id };

        var result = await customSaga.ExecuteAsync(context);

        var rolledBack = Assert.IsType<SagaRolledBack<WorkItemDto>>(result);
        Assert.Contains("Exception at step FaultyExternalService", rolledBack.Reason);
        Assert.Contains("TransitionWorkItemStatus", result.CompensatedSteps);

        var updatedItem = await dbContext.WorkItems.FindAsync(workItem.Id);
        Assert.Equal(WorkItemStatus.InQa, updatedItem!.Status);
    }

    [Fact]
    public async Task WorkItemCompletionSaga_KeepsUndoingWhenOneStepCannotBeUndone()
    {
        var (_, _, uow) = CreateTestEnvironment();
        var undone = new List<string>();
        var saga = new WorkItemCompletionSaga(
            [
                new StubStep("first", () => true, () => undone.Add("first")),
                new StubStep("second", () => true, () => throw new InvalidOperationException()),
                new StubStep("third", () => false, () => undone.Add("third"))
            ],
            uow,
            NullLogger<WorkItemCompletionSaga>.Instance);

        var result = await saga.ExecuteAsync(new WorkItemCompletionContext());

        Assert.IsType<SagaRolledBack<WorkItemDto>>(result);
        Assert.Equal(["first"], undone);
    }

    [Fact]
    public async Task WorkItemCompletionSaga_CountsThePointsOnce_WhenTwoPeopleCompleteTheSameItem()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"ScrumPulse_SagaTest_{Guid.NewGuid()}").Options;
        var sprint = new Sprint { Name = "Sprint 1", DeliveredStoryPoints = 10 };
        var item = new WorkItem { Key = "SP-202", Title = "Popular item", StoryPoints = 8, SprintId = sprint.Id, Status = WorkItemStatus.InQa };
        await using var mine = new AppDbContext(options);
        mine.AddRange(sprint, item);
        await mine.SaveChangesAsync();

        void SomebodyElseCompletesIt()
        {
            using var theirs = new AppDbContext(options);
            theirs.WorkItems.IgnoreQueryFilters().Single(other => other.Id == item.Id).Status = WorkItemStatus.Done;
            theirs.Sprints.IgnoreQueryFilters().Single(other => other.Id == sprint.Id).DeliveredStoryPoints += 8;
            theirs.SaveChanges();
        }

        var events = new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider(), NullLogger<DomainEventDispatcher>.Instance);
        var uow = new EfUnitOfWork(mine, events, NullLogger<EfUnitOfWork>.Instance);
        var saga = new WorkItemCompletionSaga(
            [
                new ValidateQualityGatesStep(uow),
                new StubStep("meanwhile", () => { SomebodyElseCompletesIt(); return true; }, () => { }),
                new TransitionWorkItemStatusStep(uow),
                new RecalculateSprintVelocityStep(uow)
            ],
            uow,
            NullLogger<WorkItemCompletionSaga>.Instance);

        var result = await saga.ExecuteAsync(new WorkItemCompletionContext { WorkItemId = item.Id });

        var rolledBack = Assert.IsType<SagaRolledBack<WorkItemDto>>(result);
        Assert.Equal("Somebody else just changed this item. Refresh and try again.", rolledBack.Reason);
        await using var later = new AppDbContext(options);
        Assert.Equal(WorkItemStatus.Done, later.WorkItems.IgnoreQueryFilters().Single().Status);
        Assert.Equal(18, later.Sprints.IgnoreQueryFilters().Single().DeliveredStoryPoints);
    }

    private sealed class StubStep(string name, Func<bool> execute, Action undo) : ISagaStep<WorkItemCompletionContext>
    {
        public string StepName => name;

        public Task<bool> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default) => Task.FromResult(execute());

        public Task CompensateAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
        {
            undo();
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task WorkItemCompletionSaga_WhenStepReturnsFalse_TriggersCompensationInReverseOrder()
    {
        var (dbContext, _, uow) = CreateTestEnvironment();

        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Sprint Order Test", DeliveredStoryPoints = 20 };
        var workItem = new WorkItem
        {
            Id = Guid.NewGuid(),
            Key = "SP-302",
            Title = "Reverse Order Test",
            StoryPoints = 4,
            SprintId = sprint.Id,
            Status = WorkItemStatus.InQa,
            DorAcceptanceCriteriaDefined = true,
            DodUnitTestsPassed = true
        };

        dbContext.Sprints.Add(sprint);
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync();

        var step1 = new ValidateQualityGatesStep(uow);
        var step2 = new TransitionWorkItemStatusStep(uow);
        var step3 = new RecalculateSprintVelocityStep(uow);
        var failingStep = new FailingStep("FailingFinalStep");

        var customSaga = new WorkItemCompletionSaga([step1, step2, step3, failingStep], uow);
        var context = new WorkItemCompletionContext { WorkItemId = workItem.Id };

        var result = await customSaga.ExecuteAsync(context);

        Assert.IsType<SagaRolledBack<WorkItemDto>>(result);
        Assert.Equal(3, result.ExecutedSteps.Count);
        Assert.Equal("RecalculateSprintVelocity", result.CompensatedSteps[0]);
        Assert.Equal("TransitionWorkItemStatus", result.CompensatedSteps[1]);

        var updatedSprint = await dbContext.Sprints.FindAsync(sprint.Id);
        Assert.Equal(20, updatedSprint!.DeliveredStoryPoints);
    }

    private sealed class FaultyStep(string name) : ISagaStep<WorkItemCompletionContext>
    {
        public string StepName => name;
        public Task<bool> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException($"Step {name} failed with simulated exception");
        public Task CompensateAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FailingStep(string name) : ISagaStep<WorkItemCompletionContext>
    {
        public string StepName => name;
        public Task<bool> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
        public Task CompensateAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
