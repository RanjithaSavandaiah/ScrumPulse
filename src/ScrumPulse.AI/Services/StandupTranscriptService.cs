namespace ScrumPulse.AI.Services;

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Providers;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Entities;

/// <summary>
/// Splits a standup transcript into updates per member. Names that are not on the roster are reported, never
/// guessed.
/// </summary>
public sealed class StandupTranscriptService(
    IAppDbContext dbContext,
    IAgentProvider agentProvider,
    ProviderRequestBudgets requestBudgets,
    AgentConfiguration configuration,
    ITenantContext tenantContext,
    ILogger<StandupTranscriptService> logger) : IStandupTranscriptService
{
    private static readonly JsonSerializerOptions TranscriptSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const double RuleBasedConfidence = 0.0;

    private const int NeutralMoodScore = 3;

    /// <inheritdoc />
    public bool IsDraftingAvailable =>
        agentProvider.IsLiveInferenceAvailable &&
        configuration.Providers.Any(provider => configuration.IsApprovedForPersonalData(provider.Name));

    /// <inheritdoc />
    public async Task<StandupDraftResponse> DraftFromTranscriptAsync(
        DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default)
    {
        // Only members of this squad.
        var roster = await dbContext.TeamMembers
            .AsNoTracking()
            .Select(member => new { member.Id, member.Name })
            .ToListAsync(cancellationToken);

        if (roster.Count == 0)
        {
            return new StandupDraftResponse([], [], WasModelGenerated: false);
        }

        if (!IsDraftingAvailable)
        {
            logger.LogInformation(
                "Transcript drafting requested with no provider approved for personal data. Returning an unattributed draft.");

            return BuildUnattributedFallback(request.Transcript!);
        }

        var rosterNames = roster.Select(member => member.Name).ToList();
        var transcript = TokenBudget.TrimToBudget(request.Transcript!, configuration.EffectiveContextTokens);

        // People rarely say their own name, so the agent is told who is running the standup.
        var facilitatorName = rosterNames.FirstOrDefault(name =>
            string.Equals(name, tenantContext.CurrentUser, StringComparison.OrdinalIgnoreCase));

        var facilitatorGuidance = facilitatorName is null
            ? "- The facilitator is not identifiable on the roster, so leave their own update out."
            : $"""
               - The facilitator running this standup is {facilitatorName}. They will not call
                 their own name, so attribute any update that is clearly theirs to them.
               """;

        var instructions = $$"""
            You split a daily standup transcript into one update per person.

            The squad roster is exactly: {{string.Join(", ", rosterNames)}}

            How this standup is run:
            The Scrum Master facilitates by calling out one person's name, and that person then
            gives their update. So a roster name spoken on its own, or as an invitation such as
            "Priya, go ahead" or "over to you Rahul", marks the START of that person's turn.
            Everything said after it belongs to them until the next roster name is called.

            Use that structure as your primary signal for attribution. It is far more reliable
            than guessing from the content of what was said.

            Rules:
            - Attribute each update only to a name on that roster. Never invent a person.
            - Treat the facilitator's prompts, chit-chat and scheduling talk as boundaries, not
              as part of anyone's update. Do not include "go ahead" or "thanks, next" in a field.
            {{facilitatorGuidance}}
            - If a speaker cannot be matched to the roster, list their name under unmatchedSpeakers.
            - Use only what was actually said. Do not embellish or infer work nobody mentioned.
            - Leave a field as an empty string when the person did not cover it.
            - confidence is 0 to 1: how sure you are the update belongs to that person.
              Use 0.9 or above when a clear name call preceded the update. Use below 0.5 when no
              name was called, the transcription was garbled, or two people talked over a
              handover.
            - mood is 1 to 5, judged from how the person sounded, not from how much work they
              reported. Frustration, apologising for slipping, or a blocker they have raised
              before scores low. Energy and momentum score high. Use 3 when there is nothing to
              go on: a flat factual update is not evidence of a bad mood.

            Respond with JSON only:
            {
              "drafts": [
                {
                  "name": "roster name",
                  "yesterday": "what they said they completed",
                  "today": "what they said they are doing next",
                  "blockers": "impediment mentioned, or empty string",
                  "confidence": 0.0,
                  "mood": 3
                }
              ],
              "unmatchedSpeakers": ["name heard but not on the roster"]
            }
            """;

        var agentChain = agentProvider.BuildAgentChain(instructions, "ScrumPulse standup scribe");

        foreach (var provisioned in agentChain)
        {
            if (!configuration.IsApprovedForPersonalData(provisioned.ProviderName) ||
                !requestBudgets.TryReserve(provisioned.ProviderName))
            {
                continue;
            }

            try
            {
                var response = await provisioned.Agent.RunAsync(
                    $"Standup transcript:\n\n{transcript}",
                    options: new ChatClientAgentRunOptions(new ChatOptions
                    {
                        ResponseFormat = ChatResponseFormat.Json
                    }),
                    cancellationToken: cancellationToken);

                var parsed = ParseTranscriptSplit(response.Text);
                if (parsed?.Drafts is null or { Count: 0 })
                {
                    continue;
                }

                var drafts = MatchDraftsToRoster(
                    parsed,
                    roster.ToDictionary(member => member.Name, member => member.Id, StringComparer.OrdinalIgnoreCase),
                    out var unmatchedSpeakers);

                logger.LogInformation(
                    "Drafted {DraftCount} standup update(s) from transcript via {Provider}, {UnmatchedCount} speaker(s) unmatched",
                    drafts.Count,
                    provisioned.ProviderName,
                    unmatchedSpeakers.Count);

                return new StandupDraftResponse(drafts, unmatchedSpeakers, WasModelGenerated: true);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "{Provider} failed while drafting standups from a transcript.",
                    provisioned.ProviderName);
            }
        }

        return BuildUnattributedFallback(request.Transcript!);
    }

    /// <summary>The model does not always stick to the roster names, so they are checked here.</summary>
    private static List<DraftedStandupDto> MatchDraftsToRoster(
        TranscriptSplit parsed,
        Dictionary<string, Guid> rosterByName,
        out List<string> unmatchedSpeakers)
    {
        unmatchedSpeakers = [.. parsed.UnmatchedSpeakers ?? []];
        List<DraftedStandupDto> drafts = [];

        foreach (var draft in parsed.Drafts!)
        {
            if (string.IsNullOrWhiteSpace(draft.Name))
            {
                continue;
            }

            var speakerName = draft.Name.Trim();

            if (!rosterByName.TryGetValue(speakerName, out var memberId))
            {
                if (!unmatchedSpeakers.Contains(speakerName, StringComparer.OrdinalIgnoreCase))
                {
                    unmatchedSpeakers.Add(speakerName);
                }

                continue;
            }

            drafts.Add(new DraftedStandupDto(
                memberId,
                speakerName,
                draft.Yesterday?.Trim() ?? string.Empty,
                draft.Today?.Trim() ?? string.Empty,
                string.IsNullOrWhiteSpace(draft.Blockers) ? null : draft.Blockers.Trim(),
                Math.Clamp(draft.Confidence, 0, 1),
                // Models sometimes return 0 or 7 on a scale of 1 to 5. Zero means not mentioned.
                Math.Clamp(draft.Mood == 0 ? NeutralMoodScore : draft.Mood, 1, 5)));
        }

        // Least certain first, those need checking.
        return [.. drafts.OrderBy(draft => draft.Confidence)];
    }

    /// <summary>Without a model nobody is guessed. The Scrum Master assigns the text.</summary>
    private static StandupDraftResponse BuildUnattributedFallback(string transcript) =>
        new(
            [
                new DraftedStandupDto(
                    TeamMemberId: null,
                    TeamMemberName: "Unassigned",
                    YesterdaySummary: transcript.Trim(),
                    TodayPlan: string.Empty,
                    BlockersText: null,
                    Confidence: RuleBasedConfidence,
                    MoodScore: NeutralMoodScore)
            ],
            [],
            WasModelGenerated: false);

    /// <inheritdoc />
    public async Task<AutoLoggedStandupsResponse> AutoLogFromTranscriptAsync(
        DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default)
    {
        var drafted = await DraftFromTranscriptAsync(request, cancellationToken);

        // Without a member there is nobody to save it for.
        var attributed = drafted.Drafts.Where(draft => draft.TeamMemberId.HasValue).ToList();

        if (attributed.Count == 0)
        {
            return new AutoLoggedStandupsResponse(
                0,
                [],
                [.. drafted.UnmatchedSpeakers],
                drafted.WasModelGenerated);
        }

        var standupDate = DateTime.UtcNow.Date;
        var memberIds = attributed.Select(draft => draft.TeamMemberId!.Value).ToList();

        var existingToday = await dbContext.DailyStandups
            .Where(standup => standup.StandupDate == standupDate && memberIds.Contains(standup.TeamMemberId))
            .ToListAsync(cancellationToken);

        var auditIdentity = BuildAuditIdentity();
        List<string> savedNames = [with(capacity: attributed.Count)];

        foreach (var draft in attributed)
        {
            var memberId = draft.TeamMemberId!.Value;
            var existing = existingToday.FirstOrDefault(standup => standup.TeamMemberId == memberId);

            if (existing is not null)
            {
                existing.YesterdaySummary = draft.YesterdaySummary;
                existing.TodayPlan = draft.TodayPlan;
                existing.BlockersText = draft.BlockersText;
                existing.MoodScore = draft.MoodScore;
                existing.SprintId = request.SprintId ?? existing.SprintId;
            }
            else
            {
                dbContext.DailyStandups.Add(new DailyStandup
                {
                    TeamMemberId = memberId,
                    SprintId = request.SprintId,
                    StandupDate = standupDate,
                    YesterdaySummary = draft.YesterdaySummary,
                    TodayPlan = draft.TodayPlan,
                    BlockersText = draft.BlockersText,
                    MoodScore = draft.MoodScore,

                    // The context only fills CreatedBy when it is empty.
                    CreatedBy = auditIdentity
                });
            }

            savedNames.Add(draft.TeamMemberName);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Auto-logged {SavedCount} standup(s) from transcript; {SkippedCount} speaker(s) unmatched",
            savedNames.Count,
            drafted.UnmatchedSpeakers.Count);

        return new AutoLoggedStandupsResponse(
            savedNames.Count,
            savedNames,
            [.. drafted.UnmatchedSpeakers],
            drafted.WasModelGenerated);
    }

    /// <summary>Shows in the audit trail that the entry was logged automatically, and by whom.</summary>
    private string BuildAuditIdentity()
    {
        var facilitator = tenantContext.CurrentUser;

        return string.IsNullOrWhiteSpace(facilitator)
            ? "AI scribe"
            : $"AI scribe (via {facilitator})";
    }

    private TranscriptSplit? ParseTranscriptSplit(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
        {
            return null;
        }

        var start = rawResponse.IndexOf('{');
        var end = rawResponse.LastIndexOf('}');

        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<TranscriptSplit>(
                rawResponse[start..(end + 1)],
                TranscriptSerializerOptions);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Transcript split response was not valid JSON.");
            return null;
        }
    }

    private sealed class TranscriptSplit
    {
        [JsonPropertyName("drafts")]
        public List<TranscriptDraft>? Drafts { get; set; }

        [JsonPropertyName("unmatchedSpeakers")]
        public List<string>? UnmatchedSpeakers { get; set; }
    }

    private sealed class TranscriptDraft
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("yesterday")]
        public string? Yesterday { get; set; }

        [JsonPropertyName("today")]
        public string? Today { get; set; }

        [JsonPropertyName("blockers")]
        public string? Blockers { get; set; }

        [JsonPropertyName("confidence")]
        public double Confidence { get; set; }

        [JsonPropertyName("mood")]
        public int Mood { get; set; }
    }
}
