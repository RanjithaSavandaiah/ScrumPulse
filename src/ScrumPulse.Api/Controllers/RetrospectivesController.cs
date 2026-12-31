namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Entities;

public class RetrospectivesController(IAppDbContext dbContext) : BaseApiController
{
    private const int InitialUpvotesCount = 1;

    /// <summary>An anonymous card keeps no author, so nobody can look it up later.</summary>
    private static Guid? AuthorToStore(Guid? authorId, bool isAnonymous) => isAnonymous ? null : authorId;

    [HttpGet("cards")]
    [ProducesResponseType(typeof(IEnumerable<RetroCardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RetroCardDto>>> GetCards([FromQuery] Guid? sprintId, CancellationToken cancellationToken)
    {
        var query = dbContext.RetroCards.Include(retroCard => retroCard.Author).AsQueryable();
        if (sprintId.HasValue) query = query.Where(retroCard => retroCard.SprintId == sprintId.Value);

        var list = await query.OrderByDescending(retroCard => retroCard.UpvotesCount).AsNoTracking().ToListAsync(cancellationToken);
        return Ok(list.ToDtos());
    }

    [HttpPost("cards")]
    [ProducesResponseType(typeof(RetroCardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RetroCardDto>> CreateCard([FromBody] CreateRetroCardRequest request, CancellationToken cancellationToken)
    {
        var retroCard = new RetroCard
        {
            SprintId = request.SprintId,
            Category = request.Category,
            Content = request.Content,
            AuthorId = AuthorToStore(request.AuthorId, request.IsAnonymous),
            IsAnonymous = request.IsAnonymous,
            UpvotesCount = InitialUpvotesCount
        };
        dbContext.RetroCards.Add(retroCard);
        await dbContext.SaveChangesAsync(cancellationToken);

        retroCard.Author = await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == retroCard.AuthorId, cancellationToken);

        return Ok(retroCard.ToDto());
    }

    [HttpPost("cards/{id:guid}/vote")]
    [ProducesResponseType(typeof(RetroCardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VoteCard(Guid id, CancellationToken cancellationToken)
    {
        var card = await dbContext.RetroCards.Include(retroCard => retroCard.Author).FirstOrDefaultAsync(retroCard => retroCard.Id == id, cancellationToken);
        if (card == null) return NotFound();
        await dbContext.SaveWithRetryAsync(card, retroCard => retroCard.UpvotesCount += 1, cancellationToken);

        return Ok(card.ToDto());
    }

    [HttpGet("actions")]
    [ProducesResponseType(typeof(IEnumerable<RetroActionItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RetroActionItemDto>>> GetActionItems([FromQuery] Guid? sprintId, CancellationToken cancellationToken)
    {
        var query = dbContext.RetroActionItems.Include(actionItem => actionItem.Assignee).AsQueryable();
        if (sprintId.HasValue) query = query.Where(actionItem => actionItem.SprintId == sprintId.Value);

        var list = await query.OrderBy(actionItem => actionItem.IsCompleted).ThenBy(actionItem => actionItem.DueDate)
            .AsNoTracking().ToListAsync(cancellationToken);
        return Ok(list.ToDtos());
    }

    [HttpPost("actions")]
    [ProducesResponseType(typeof(RetroActionItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RetroActionItemDto>> CreateActionItem([FromBody] CreateRetroActionItemRequest request, CancellationToken cancellationToken)
    {
        var actionItem = new RetroActionItem
        {
            SprintId = request.SprintId,
            Title = request.Title,
            AssigneeId = request.AssigneeId,
            DueDate = request.DueDate,
            IsCompleted = false
        };
        dbContext.RetroActionItems.Add(actionItem);
        await dbContext.SaveChangesAsync(cancellationToken);

        var assignee = await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == request.AssigneeId, cancellationToken);
        actionItem.Assignee = assignee;

        return Ok(actionItem.ToDto());
    }

    [HttpPut("cards/{id:guid}")]
    [ProducesResponseType(typeof(RetroCardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RetroCardDto>> UpdateCard(Guid id, [FromBody] UpdateRetroCardRequest request, CancellationToken cancellationToken)
    {
        var card = await dbContext.RetroCards.Include(retroCard => retroCard.Author).FirstOrDefaultAsync(retroCard => retroCard.Id == id, cancellationToken);
        if (card == null) return NotFound();

        card.Category = request.Category;
        card.Content = request.Content;
        card.SprintId = request.SprintId;
        card.AuthorId = AuthorToStore(request.AuthorId, request.IsAnonymous);
        card.IsAnonymous = request.IsAnonymous;

        await dbContext.SaveChangesAsync(cancellationToken);

        card.Author ??= await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == card.AuthorId, cancellationToken);

        return Ok(card.ToDto());
    }

    [RequireScrumMaster]
    [HttpDelete("cards/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCard(Guid id, CancellationToken cancellationToken)
    {
        var card = await dbContext.RetroCards.FirstOrDefaultAsync(retroCard => retroCard.Id == id, cancellationToken);
        if (card == null) return NotFound();
        dbContext.RetroCards.Remove(card);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut("actions/{id:guid}")]
    [ProducesResponseType(typeof(RetroActionItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RetroActionItemDto>> UpdateActionItem(Guid id, [FromBody] UpdateRetroActionItemRequest request, CancellationToken cancellationToken)
    {
        var item = await dbContext.RetroActionItems.Include(actionItem => actionItem.Assignee).FirstOrDefaultAsync(actionItem => actionItem.Id == id, cancellationToken);
        if (item == null) return NotFound();

        item.Title = request.Title;
        item.SprintId = request.SprintId;
        item.AssigneeId = request.AssigneeId;
        item.DueDate = request.DueDate;
        item.IsCompleted = request.IsCompleted;

        await dbContext.SaveChangesAsync(cancellationToken);

        item.Assignee ??= await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == item.AssigneeId, cancellationToken);

        return Ok(item.ToDto());
    }

    [RequireScrumMaster]
    [HttpDelete("actions/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteActionItem(Guid id, CancellationToken cancellationToken)
    {
        var item = await dbContext.RetroActionItems.FirstOrDefaultAsync(actionItem => actionItem.Id == id, cancellationToken);
        if (item == null) return NotFound();
        dbContext.RetroActionItems.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("actions/{id:guid}/toggle")]
    [ProducesResponseType(typeof(RetroActionItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RetroActionItemDto>> ToggleActionItem(Guid id, CancellationToken cancellationToken)
    {
        var actionItem = await dbContext.RetroActionItems.Include(item => item.Assignee).FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (actionItem == null) return NotFound();
        actionItem.IsCompleted = !actionItem.IsCompleted;
        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(actionItem.ToDto());
    }
}
