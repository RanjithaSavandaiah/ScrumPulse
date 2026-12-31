namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public class TechHubController(IAppDbContext dbContext) : BaseApiController
{
    [HttpGet("debt")]
    [HttpGet("tech-debt")]
    [ProducesResponseType(typeof(IEnumerable<TechDebtItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<TechDebtItemDto>>> GetTechDebt(CancellationToken cancellationToken)
    {
        var list = await dbContext.TechDebtItems
            .Include(techDebt => techDebt.Assignee)
            .OrderByDescending(techDebt => techDebt.CreatedAtUtc)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return Ok(list.ToDtos());
    }

    [HttpPost("debt")]
    [HttpPost("tech-debt")]
    [ProducesResponseType(typeof(TechDebtItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TechDebtItemDto>> CreateTechDebt([FromBody] CreateTechDebtRequest request, CancellationToken cancellationToken)
    {
        var item = new TechDebtItem
        {
            Title = request.Title,
            Description = request.Description,
            Severity = request.Severity,
            EstimatedHours = request.EstimatedHours,
            Status = request.Status,
            PayoffSprintId = request.PayoffSprintId,
            AssigneeId = request.AssigneeId
        };

        dbContext.TechDebtItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (item.AssigneeId.HasValue)
        {
            item.Assignee = await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == item.AssigneeId.Value, cancellationToken);
        }

        return Ok(item.ToDto());
    }

    [HttpPost("debt/{id:guid}/resolve")]
    [HttpPost("tech-debt/{id:guid}/resolve")]
    [ProducesResponseType(typeof(TechDebtItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechDebtItemDto>> ResolveTechDebt(Guid id, [FromBody] ResolveTechDebtRequest? request, CancellationToken cancellationToken)
    {
        var item = await dbContext.TechDebtItems.Include(techDebt => techDebt.Assignee).FirstOrDefaultAsync(techDebt => techDebt.Id == id, cancellationToken);
        if (item == null) return NotFound();
        item.Status = request?.Status ?? TechDebtStatus.Resolved;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(item.ToDto());
    }

    [HttpPut("debt/{id:guid}")]
    [HttpPut("tech-debt/{id:guid}")]
    [ProducesResponseType(typeof(TechDebtItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechDebtItemDto>> UpdateTechDebt(Guid id, [FromBody] UpdateTechDebtRequest request, CancellationToken cancellationToken)
    {
        var item = await dbContext.TechDebtItems.Include(techDebt => techDebt.Assignee).FirstOrDefaultAsync(techDebt => techDebt.Id == id, cancellationToken);
        if (item == null) return NotFound();

        item.Title = request.Title;
        item.Description = request.Description;
        item.Severity = request.Severity;
        item.EstimatedHours = request.EstimatedHours;
        item.Status = request.Status;
        item.PayoffSprintId = request.PayoffSprintId;
        item.AssigneeId = request.AssigneeId;
        await dbContext.SaveChangesAsync(cancellationToken);

        if (item.AssigneeId.HasValue && item.Assignee == null)
        {
            item.Assignee = await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == item.AssigneeId.Value, cancellationToken);
        }

        return Ok(item.ToDto());
    }

    [RequireScrumMaster]
    [HttpDelete("debt/{id:guid}")]
    [HttpDelete("tech-debt/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTechDebt(Guid id, CancellationToken cancellationToken)
    {
        var item = await dbContext.TechDebtItems.FindAsync([id], cancellationToken);
        if (item == null) return NotFound();
        dbContext.TechDebtItems.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("talks")]
    [HttpGet("tech-talks")]
    [ProducesResponseType(typeof(IEnumerable<TechTalkLogDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<TechTalkLogDto>>> GetTechTalks(CancellationToken cancellationToken)
    {
        var list = await dbContext.TechTalkLogs
            .Include(talk => talk.Presenter)
            .OrderByDescending(talk => talk.TalkDate)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return Ok(list.ToDtos());
    }

    [HttpPost("talks")]
    [HttpPost("tech-talks")]
    [ProducesResponseType(typeof(TechTalkLogDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TechTalkLogDto>> CreateTechTalk([FromBody] CreateTechTalkRequest request, CancellationToken cancellationToken)
    {
        var log = new TechTalkLog
        {
            Topic = request.Topic,
            PresenterId = request.PresenterId,
            TalkDate = request.TalkDate ?? DateTime.UtcNow,
            DurationMinutes = request.DurationMinutes,
            KeyTakeaways = request.KeyTakeaways,
            SlidesUrl = request.SlidesUrl
        };

        dbContext.TechTalkLogs.Add(log);
        await dbContext.SaveChangesAsync(cancellationToken);
        var presenter = await dbContext.TeamMembers.FindAsync([log.PresenterId], cancellationToken);
        log.Presenter = presenter;

        return Ok(log.ToDto());
    }

    [HttpPut("talks/{id:guid}")]
    [HttpPut("tech-talks/{id:guid}")]
    [ProducesResponseType(typeof(TechTalkLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechTalkLogDto>> UpdateTechTalk(Guid id, [FromBody] UpdateTechTalkRequest request, CancellationToken cancellationToken)
    {
        var talk = await dbContext.TechTalkLogs.FindAsync([id], cancellationToken);
        if (talk == null) return NotFound();
        talk.Topic = request.Topic;
        talk.PresenterId = request.PresenterId;
        talk.TalkDate = request.TalkDate;
        talk.DurationMinutes = request.DurationMinutes;
        talk.KeyTakeaways = request.KeyTakeaways;
        talk.SlidesUrl = request.SlidesUrl;
        await dbContext.SaveChangesAsync(cancellationToken);

        var presenter = await dbContext.TeamMembers.FindAsync([talk.PresenterId], cancellationToken);
        talk.Presenter = presenter;
        return Ok(talk.ToDto());
    }

    [RequireScrumMaster]
    [HttpDelete("talks/{id:guid}")]
    [HttpDelete("tech-talks/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTechTalk(Guid id, CancellationToken cancellationToken)
    {
        var talk = await dbContext.TechTalkLogs.FindAsync([id], cancellationToken);
        if (talk == null) return NotFound();
        dbContext.TechTalkLogs.Remove(talk);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
