namespace ScrumPulse.AI.Demo;

using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

/// <summary>
/// Splits a transcript with simple rules, so the review of a voice standup can be shown without sending anything to a
/// provider. It understands a name followed by a comma, and the words yesterday, today and blocked.
/// </summary>
public sealed partial class DemoTranscriptService(IAppDbContext dbContext) : IStandupTranscriptService
{
    private const double Certain = 0.9;
    private const double Guessed = 0.3;

    public bool IsDraftingAvailable => true;

    public async Task<StandupDraftResponse> DraftFromTranscriptAsync(DraftStandupsFromTranscriptRequest request, CancellationToken cancellationToken = default)
    {
        var roster = await dbContext.TeamMembers.AsNoTracking().Select(member => new { member.Id, member.Name }).ToListAsync(cancellationToken);
        List<DraftedStandupDto> drafts = [];
        List<string> strangers = [];

        foreach (var (name, text) in Turn().Matches(request.Transcript!).Select(match => (Name: match.Groups["name"].Value, Text: match.Groups["text"].Value)))
        {
            var speaker = roster.Find(member => member.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? roster.Find(member => member.Name.Split(' ')[0].Equals(name, StringComparison.OrdinalIgnoreCase));
            if (speaker is null)
            {
                strangers.Add(name);
                continue;
            }

            string[] sentences = [.. Sentence().Matches(text).Select(match => match.Value.Trim())];
            var blockers = About(sentences, "blocked", "waiting for", "stuck");
            var today = About(sentences.Except(blockers), "today", "will ");
            var yesterday = About(sentences.Except(blockers).Except(today), "yesterday");
            var isClear = yesterday.Length + today.Length > 0;

            drafts.Add(new DraftedStandupDto(
                speaker.Id,
                speaker.Name,
                string.Join(' ', isClear ? yesterday : sentences.Except(blockers)),
                string.Join(' ', today),
                blockers.Length == 0 ? null : string.Join(' ', blockers),
                isClear ? Certain : Guessed));
        }

        return new StandupDraftResponse(drafts, strangers, WasModelGenerated: true);
    }

    private static string[] About(IEnumerable<string> sentences, params string[] words) =>
        [.. sentences.Where(sentence => words.Any(word => sentence.Contains(word, StringComparison.OrdinalIgnoreCase)))];

    /// <summary>"Spider-Man, go ahead. ..." up to the next name at the start of a line.</summary>
    [GeneratedRegex(@"^(?<name>\p{Lu}[\p{L}.]*(?:[ -]\p{Lu}[\p{L}.]*)*), [^.!?\n]*[.!?]\s*(?<text>.*?)(?=^\p{Lu}[\p{L}.]*(?:[ -]\p{Lu}[\p{L}.]*)*, |\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Turn();

    [GeneratedRegex(@"[^.!?]+[.!?]")]
    private static partial Regex Sentence();
}
