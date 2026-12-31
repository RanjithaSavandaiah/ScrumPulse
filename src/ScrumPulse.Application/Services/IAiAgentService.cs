namespace ScrumPulse.Application.Services;
using ScrumPulse.Application.DTOs;

public interface IAiAgentService
{
    Task<AiSuggestionResponse> GenerateIndividualCoachingAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<AiSuggestionResponse> GenerateProjectSprintInsightsAsync(Guid sprintId, CancellationToken cancellationToken = default);
    Task<AiSuggestionResponse> GenerateCompanyStrategicInsightsAsync(CancellationToken cancellationToken = default);
    Task<CopilotChatResponse> ProcessCopilotChatAsync(CopilotChatRequest request, CancellationToken cancellationToken = default);
}
