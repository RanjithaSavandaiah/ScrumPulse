namespace ScrumPulse.Api.Controllers;

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Entities;

public class KudosController(IAppDbContext dbContext) : BaseApiController
{
    private const int MaxReactionLength = 32;
    private const int MaxDifferentReactions = 20;

    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<KudosDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<KudosDto>>> GetAll(CancellationToken cancellationToken)
    {
        var list = await dbContext.KudosCards
            .Include(kudos => kudos.Sender)
            .Include(kudos => kudos.Receiver)
            .OrderByDescending(kudos => kudos.CreatedAtUtc)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return Ok(list.ToDtos());
    }

    [HttpPost]
    [ProducesResponseType(typeof(KudosDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<KudosDto>> Send([FromBody] SendKudosRequest request, CancellationToken cancellationToken)
    {
        var kudos = new KudosCard
        {
            SenderId = request.SenderId,
            ReceiverId = request.ReceiverId,
            Badge = request.Badge,
            Message = request.Message,
            ReactionEmojisJson = "{}"
        };

        dbContext.KudosCards.Add(kudos);
        await dbContext.SaveChangesAsync(cancellationToken);

        kudos.Sender = await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == request.SenderId, cancellationToken);
        kudos.Receiver = await dbContext.TeamMembers.FirstOrDefaultAsync(member => member.Id == request.ReceiverId, cancellationToken);

        return Ok(kudos.ToDto());
    }

    [HttpPost("{id:guid}/reaction")]
    [HttpPost("{id:guid}/react")]
    [ProducesResponseType(typeof(KudosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddReaction(Guid id, [FromQuery] string? emoji, [FromBody] ReactToKudosRequest? bodyRequest = null, CancellationToken cancellationToken = default)
    {
        var reactionKey = !string.IsNullOrWhiteSpace(emoji)
            ? emoji
            : (bodyRequest?.ReactionType ?? bodyRequest?.Emoji ?? "rocket");

        if (reactionKey.Length > MaxReactionLength) return BadRequest(new { message = "That is not a reaction." });

        var kudos = await dbContext.KudosCards
            .Include(kudosCard => kudosCard.Sender)
            .Include(kudosCard => kudosCard.Receiver)
            .FirstOrDefaultAsync(kudosEntity => kudosEntity.Id == id, cancellationToken);
        if (kudos == null) return NotFound();

        await dbContext.SaveWithRetryAsync(kudos, card =>
        {
            var reactions = JsonSerializer.Deserialize<Dictionary<string, int>>(card.ReactionEmojisJson) ?? [];
            reactions[reactionKey] = reactions.GetValueOrDefault(reactionKey, 0) + 1;
            if (reactions.Count <= MaxDifferentReactions) card.ReactionEmojisJson = JsonSerializer.Serialize(reactions);
        }, cancellationToken);

        return Ok(kudos.ToDto());
    }
}
