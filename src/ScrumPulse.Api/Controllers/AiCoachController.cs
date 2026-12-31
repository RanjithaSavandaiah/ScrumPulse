namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

[EnableRateLimiting("ai")]
public class AiCoachController(IAiAgentService aiAgentService) : BaseApiController
{
    /// <summary>One member's coaching analysis, including wellbeing and one-to-one data. Privileged roles only.</summary>
    [HttpGet("individual/{memberId:guid}")]
    [RequireScrumMaster]
    [ProducesResponseType(typeof(AiSuggestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AiSuggestionResponse>> GetIndividual(Guid memberId, CancellationToken cancellationToken) =>
        Ok(await aiAgentService.GenerateIndividualCoachingAsync(memberId, cancellationToken));

    [HttpGet("project/{sprintId:guid}")]
    [ProducesResponseType(typeof(AiSuggestionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiSuggestionResponse>> GetProject(Guid sprintId, CancellationToken cancellationToken) =>
        Ok(await aiAgentService.GenerateProjectSprintInsightsAsync(sprintId, cancellationToken));

    [HttpGet("company")]
    [ProducesResponseType(typeof(AiSuggestionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiSuggestionResponse>> GetCompany(CancellationToken cancellationToken) =>
        Ok(await aiAgentService.GenerateCompanyStrategicInsightsAsync(cancellationToken));

    [HttpPost("suggest")]
    [ProducesResponseType(typeof(AiSuggestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AiSuggestionResponse>> GenerateSuggestions([FromBody] GenerateAiSuggestionsRequest request, CancellationToken cancellationToken)
    {
        if (request.Level == "Individual" && request.TeamMemberId.HasValue)
        {
            // The level is in the body, so an attribute cannot check it.
            if (User.GetTeamSession() is not { IsPrivileged: true })
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Scrum Master access required",
                    Detail = "Individual coaching insights are only available to Scrum Masters, CDLs and Agile Coaches."
                });
            }

            return Ok(await aiAgentService.GenerateIndividualCoachingAsync(request.TeamMemberId.Value, cancellationToken));
        }
        if (request.Level == "Project" && request.SprintId.HasValue)
        {
            return Ok(await aiAgentService.GenerateProjectSprintInsightsAsync(request.SprintId.Value, cancellationToken));
        }
        return Ok(await aiAgentService.GenerateCompanyStrategicInsightsAsync(cancellationToken));
    }

    [HttpPost("chat")]
    [HttpPost("ask")]
    [ProducesResponseType(typeof(CopilotChatResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CopilotChatResponse>> Chat([FromBody] CopilotChatRequest request, CancellationToken cancellationToken) =>
        Ok(await aiAgentService.ProcessCopilotChatAsync(request, cancellationToken));
}
