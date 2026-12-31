namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.WorkItems;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;

public class WorkItemsController(
    IMediator mediator,
    IIdempotencyStore idempotencyStore,
    IAppDbContext dbContext,
    ILogger<WorkItemsController>? logger = null
) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<WorkItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<WorkItemDto>>> GetAll(
        [FromQuery] Guid? sprintId = null,
        [FromQuery] WorkItemStatus? status = null,
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        int? skip = null;
        int? take = null;
        if (pageSize.HasValue && pageSize.Value > 0)
        {
            take = Math.Clamp(pageSize.Value, 1, 100);
            var pageNumber = Math.Max(page ?? 1, 1);
            skip = (pageNumber - 1) * take;
        }

        return Ok(await mediator.QueryAsync(new GetWorkItemsQuery(sprintId, status, skip, take), cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType(typeof(WorkItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WorkItemDto>> Create(
        [FromBody] CreateWorkItemRequest request,
        [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        idempotencyKey = User.OwnRequestKey("WorkItem", idempotencyKey);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var cached = await idempotencyStore.GetResponseAsync<WorkItemDto>(idempotencyKey, cancellationToken);
            if (cached != null) return Ok(cached);
        }

        if (WorkItemValidator.Validate(request.Title, request.Type, request.Description) is { } problem)
            return Explain(problem);

        // Somebody clicked twice.
        var window = DateTime.UtcNow.AddSeconds(-2);
        var duplicate = await dbContext.WorkItems
            .Include(item => item.Assignee)
            .Include(item => item.PrReviewer)
            .AsNoTracking()
            .FirstOrDefaultAsync(workItem => workItem.SprintId == request.SprintId && workItem.Title == request.Title && workItem.CreatedAtUtc >= window, cancellationToken);
        if (duplicate != null)
        {
            return Ok(duplicate.ToDto());
        }

        var result = await mediator.SendAsync(new CreateWorkItemCommand(request), cancellationToken);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            await idempotencyStore.SaveResponseAsync(idempotencyKey, result, null, cancellationToken);
        }

        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(WorkItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkItemDto>> Update(Guid id, [FromBody] UpdateWorkItemRequest request, CancellationToken cancellationToken)
    {
        if (WorkItemValidator.Validate(request.Title, request.Type, request.Description) is { } problem)
            return Explain(problem);

        var workItem = await dbContext.WorkItems
            .Include(item => item.Assignee)
            .Include(item => item.PrReviewer)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (workItem == null) return NotFound();

        workItem.Title = request.Title ?? workItem.Title;
        workItem.Description = request.Description ?? string.Empty;
        workItem.Type = request.Type;
        workItem.Priority = request.Priority;
        workItem.StoryPoints = request.StoryPoints;
        workItem.EstimatedHours = request.EstimatedHours;
        workItem.ParentKey = request.ParentKey == workItem.Key ? null : request.ParentKey;
        workItem.AssigneeId = request.AssigneeId;
        workItem.SprintId = request.SprintId;
        if (request.PrNumber != null) workItem.PrNumber = request.PrNumber;
        if (request.PrUrl != null) workItem.PrUrl = request.PrUrl;
        if (request.PrBranch != null) workItem.PrBranch = request.PrBranch;
        if (request.TargetBranch != null) workItem.TargetBranch = request.TargetBranch;

        await dbContext.SaveChangesAsync(cancellationToken);

        var updated = await dbContext.WorkItems
            .Include(item => item.Assignee)
            .Include(item => item.PrReviewer)
            .FirstAsync(item => item.Id == id, cancellationToken);

        return Ok(updated.ToDto());
    }

    [RequireScrumMaster]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var workItem = await dbContext.WorkItems.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (workItem == null) return NotFound();

        dbContext.WorkItems.Remove(workItem);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/advance")]
    [HttpPost("{id:guid}/advance-stage")]
    [ProducesResponseType(typeof(WorkItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WorkItemDto>> AdvanceStage(Guid id, [FromBody] AdvanceStageRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await mediator.SendAsync(new AdvanceWorkItemStageCommand(id, request), cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException exception)
        {
            logger?.LogWarning(exception, "Work item {Id} not found when advancing stage", id);
            return NotFound();
        }
        catch (InvalidOperationException exception)
        {
            logger?.LogWarning(exception, "Invalid operation when advancing work item {Id} stage: {Message}", id, exception.Message);
            return BadRequest(new { error = exception.Message });
        }
    }

    [HttpPost("{id:guid}/quality-gates")]
    [ProducesResponseType(typeof(WorkItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkItemDto>> UpdateQualityGates(Guid id, [FromBody] UpdateQualityGatesRequest request, CancellationToken cancellationToken)
    {
        var workItem = await dbContext.WorkItems.Include(item => item.Assignee).Include(item => item.PrReviewer)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (workItem == null) return NotFound();

        workItem.DorAcceptanceCriteriaDefined = request.DorAcceptanceCriteria;
        workItem.DorDependenciesIdentified = request.DorDependencies;
        workItem.DorWireframeAvailable = request.DorWireframe;
        workItem.DodUnitTestsPassed = request.DodUnitTests;
        workItem.DodPeerReviewCompleted = request.DodPeerReview;
        workItem.DodMergedToMaster = request.DodMergedToMaster;
        workItem.DodStagingVerified = request.DodStagingVerified;

        if (request.CustomCriteriaChecks != null)
        {
            var checks = new Dictionary<string, bool>(request.CustomCriteriaChecks)
            {
                ["dor-ac"] = request.DorAcceptanceCriteria,
                ["dor-dep"] = request.DorDependencies,
                ["dor-wireframe"] = request.DorWireframe,
                ["dod-tests"] = request.DodUnitTests,
                ["dod-review"] = request.DodPeerReview,
                ["dod-master"] = request.DodMergedToMaster,
                ["dod-staging"] = request.DodStagingVerified
            };

            workItem.QualityGateResultsJson = System.Text.Json.JsonSerializer.Serialize(checks);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(workItem.ToDto());
    }
}
