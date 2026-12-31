namespace ScrumPulse.AI.Demo;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using ScrumPulse.AI.Prompt;

/// <summary>Chooses a tool by keyword and repeats what it returned. Says so, because it must not pass for AI.</summary>
internal sealed class DemoChatClient : IChatClient
{
    private const string Origin = "(This demo answers without AI. In your own squad, a model puts the same figures into words.)";

    private static readonly (string Skill, string[] Words)[] Explanations =
    [
        ("sprint-health-score", ["health"]),
        ("team-grade", ["grade"]),
        ("capacity", ["capacity", "recommended"]),
        ("developer-report", ["developer report"]),
        ("overview-and-patterns", ["pattern", "map"])
    ];

    private static readonly (string Tool, string[] Words)[] Topics =
    [
        ("get_open_blockers", ["block", "stuck", "waiting", "sla"]),
        ("get_delivery_trends", ["trend", "say-do", "velocity", "history", "bug", "defect", "quality", "sprints"])
    ];

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ChatResponse(Answer([.. messages])));

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates()) yield return update;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static ChatMessage Answer(List<ChatMessage> messages)
    {
        if (messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().LastOrDefault() is { } found)
        {
            // Tables of a skill become sentences, and its tags and headers are left out.
            var lines = $"{found.Result}".Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(line => !line.StartsWith('<') && !line.StartsWith("|---", StringComparison.Ordinal))
                .Select(line => string.Join(", ", line.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).TrimEnd('.'));
            return new ChatMessage(ChatRole.Assistant, $"{string.Join("; ", lines)}. {Origin}");
        }

        var question = messages.LastOrDefault(message => message.Role == ChatRole.User)?.Text ?? string.Empty;
        if (question.Contains(PersonalDataRedactor.Placeholder, StringComparison.Ordinal))
        {
            return new ChatMessage(ChatRole.Assistant, "I only cover the squad as a whole and hold no data about single people. The name was removed before your question got here.");
        }

        var skill = Explanations.FirstOrDefault(topic => IsAbout(topic.Words)).Skill;
        if (skill is not null && IsAbout("how", "what", "calculat", "mean", "explain"))
        {
            return Call(AgentSkillsProvider.LoadSkillToolName, new() { ["skillName"] = skill });
        }

        return Call(Topics.FirstOrDefault(topic => IsAbout(topic.Words)).Tool ?? "get_active_sprint_status");

        bool IsAbout(params string[] words) => words.Any(word => question.Contains(word, StringComparison.OrdinalIgnoreCase));

        static ChatMessage Call(string tool, Dictionary<string, object?>? arguments = null) =>
            new(ChatRole.Assistant, [new FunctionCallContent("demo", tool, arguments)]);
    }
}
