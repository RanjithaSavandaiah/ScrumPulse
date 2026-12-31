namespace ScrumPulse.AI.Agents;

using Microsoft.Agents.AI;
using Microsoft.Extensions.Logging;

/// <summary>
/// How ScrumPulse calculates its figures, as skills: the assistant sees the names, and loads the text only when somebody
/// asks for it. The text is the one in the wiki, so both always say the same.
/// </summary>
public static class CalculationSkills
{
    private static readonly (string Heading, string Name, string Description)[] Topics =
    [
        ("Overview", "overview-and-patterns", "What the map, the travel speeds and the patterns on the Overview mean, and from when a pattern is present."),
        ("Leave and capacity", "capacity", "How available hours and the recommended commitment are calculated from leave, roles and blockers."),
        ("Sprint health score", "sprint-health-score", "Which parts the sprint health score has and how much each of them weighs."),
        ("Team performance", "team-grade", "How the grade from A+ to D is calculated and what limits it."),
        ("Developer report", "developer-report", "What the developer report counts, and why it is not made to judge people.")
    ];

    public static AgentSkillsProvider CreateProvider(ILoggerFactory loggerFactory) => new(
        ReadAll(),
        new AgentSkillsProviderOptions
        {
            // They are our own texts. There is nothing to approve.
            DisableLoadSkillApproval = true
        },
        loggerFactory);

    public static IReadOnlyList<AgentSkill> ReadAll()
    {
        using var stream = typeof(CalculationSkills).Assembly.GetManifestResourceStream("Features.md")!;
        using var reader = new StreamReader(stream);
        var sections = $"\n{reader.ReadToEnd().ReplaceLineEndings("\n")}".Split("\n## ");

        return [.. Topics.Select(topic =>
        {
            var section = sections.First(text => text.StartsWith($"{topic.Heading}\n", StringComparison.Ordinal));
            return new AgentInlineSkill(topic.Name, topic.Description, section[topic.Heading.Length..].Trim());
        })];
    }
}
