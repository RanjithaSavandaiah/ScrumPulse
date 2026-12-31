namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Entities;

[Route("api/[controller]")]
[Route("api/feedback")]
[Route("api/monthly-feedback")]
/// <summary>Monthly 1:1 feedback for privileged roles. Members read their own through MyFeedbackController.</summary>
[RequireScrumMaster]
public class MonthlyFeedbackController(IAppDbContext dbContext) : BaseApiController
{
    private const int DefaultSentimentScore = 5;

    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<MonthlyFeedbackDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<MonthlyFeedbackDto>>> GetAll([FromQuery] Guid? memberId, CancellationToken cancellationToken)
    {
        var query = dbContext.Monthly1on1Feedbacks.Include(feedback => feedback.TeamMember).AsQueryable();
        if (memberId.HasValue) query = query.Where(feedback => feedback.TeamMemberId == memberId.Value);

        var list = await query.OrderByDescending(feedback => feedback.CreatedAtUtc).AsNoTracking().ToListAsync(cancellationToken);
        return Ok(list.ToDtos());
    }

    [HttpPost]
    [ProducesResponseType(typeof(MonthlyFeedbackDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MonthlyFeedbackDto>> Submit([FromBody] SubmitMonthlyFeedbackRequest request, CancellationToken cancellationToken)
    {
        var smRating = request.SmRating > 0 ? request.SmRating : DefaultSentimentScore;
        var happinessIndex = request.HappinessIndex > 0 ? request.HappinessIndex : DefaultSentimentScore;

        var feedback = new Monthly1on1Feedback
        {
            TeamMemberId = request.TeamMemberId,
            MonthYear = string.IsNullOrWhiteSpace(request.MonthYear) ? DateTime.UtcNow.ToString("yyyy-MM") : request.MonthYear,
            ScrumMasterFeedback = request.ScrumMasterFeedback?.Trim() ?? string.Empty,
            CdlFeedback = request.CdlFeedback?.Trim() ?? string.Empty,
            ClientFeedback = request.ClientFeedback?.Trim() ?? string.Empty,
            SelfReflection = request.SelfReflection?.Trim() ?? string.Empty,
            SmRating = smRating,
            HappinessIndex = happinessIndex,
            ActionItems = request.ActionItems?.Trim() ?? string.Empty,
            NextMonthGoals = request.NextMonthGoals?.Trim() ?? string.Empty,
            AiSynthesizedStrengths = string.Empty,
            AiGrowthRecommendations = string.Empty,
            AiBurnoutRiskAssessment = happinessIndex < Monthly1on1Feedback.LowHappinessThreshold ? "Medium Risk" : "Low Risk"
        };

        dbContext.Monthly1on1Feedbacks.Add(feedback);
        await dbContext.SaveChangesAsync(cancellationToken);

        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(teamMember => teamMember.Id == request.TeamMemberId, cancellationToken);
        feedback.TeamMember = member;

        return Ok(feedback.ToDto());
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(MonthlyFeedbackDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MonthlyFeedbackDto>> Update(Guid id, [FromBody] SubmitMonthlyFeedbackRequest request, CancellationToken cancellationToken)
    {
        var feedback = await dbContext.Monthly1on1Feedbacks
            .Include(existingFeedback => existingFeedback.TeamMember)
            .FirstOrDefaultAsync(existingFeedback => existingFeedback.Id == id, cancellationToken);
        if (feedback == null) return NotFound();

        var smRating = request.SmRating > 0 ? request.SmRating : DefaultSentimentScore;
        var happinessIndex = request.HappinessIndex > 0 ? request.HappinessIndex : DefaultSentimentScore;

        feedback.TeamMemberId = request.TeamMemberId;
        if (!string.IsNullOrWhiteSpace(request.MonthYear)) feedback.MonthYear = request.MonthYear;
        if (request.ScrumMasterFeedback != null) feedback.ScrumMasterFeedback = request.ScrumMasterFeedback.Trim();
        if (request.CdlFeedback != null) feedback.CdlFeedback = request.CdlFeedback.Trim();
        if (request.ClientFeedback != null) feedback.ClientFeedback = request.ClientFeedback.Trim();
        if (request.SelfReflection != null) feedback.SelfReflection = request.SelfReflection.Trim();
        feedback.SmRating = smRating;
        feedback.HappinessIndex = happinessIndex;
        if (request.ActionItems != null) feedback.ActionItems = request.ActionItems.Trim();
        if (request.NextMonthGoals != null) feedback.NextMonthGoals = request.NextMonthGoals.Trim();
        feedback.AiBurnoutRiskAssessment = happinessIndex < Monthly1on1Feedback.LowHappinessThreshold ? "Medium Risk" : "Low Risk";

        await dbContext.SaveChangesAsync(cancellationToken);

        feedback.TeamMember ??= await dbContext.TeamMembers.FirstOrDefaultAsync(teamMember => teamMember.Id == request.TeamMemberId, cancellationToken);

        return Ok(feedback.ToDto());
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var feedback = await dbContext.Monthly1on1Feedbacks.FirstOrDefaultAsync(existingFeedback => existingFeedback.Id == id, cancellationToken);
        if (feedback == null) return NotFound();
        dbContext.Monthly1on1Feedbacks.Remove(feedback);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
