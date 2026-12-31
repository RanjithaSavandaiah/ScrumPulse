namespace ScrumPulse.AI.Prompt;
/// <summary>
/// Estimates prompt size and cuts it to the budget. Counts a little too high, so prompts get shorter instead of
/// rejected.
/// </summary>
public static class TokenBudget
{
    private const double ProseCharactersPerToken = 4.0;

    // Digits and punctuation take more tokens than words.
    private const double SymbolCharactersPerToken = 2.5;

    public static int Estimate(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var symbolCharacters = 0;
        foreach (var character in text)
        {
            if (char.IsDigit(character) || (char.IsPunctuation(character) && character != '\''))
            {
                symbolCharacters++;
            }
        }

        var proseCharacters = text.Length - symbolCharacters;

        return (int)Math.Ceiling(
            (proseCharacters / ProseCharactersPerToken) +
            (symbolCharacters / SymbolCharactersPerToken));
    }

    // Cuts whole lines, half a number would be misleading.
    public static string TrimToBudget(string text, int maximumTokens)
    {
        if (maximumTokens <= 0 || Estimate(text) <= maximumTokens)
        {
            return text;
        }

        var lines = text.Split('\n');
        List<string> kept = [with(capacity: lines.Length)];
        var runningTotal = 0;

        foreach (var line in lines)
        {
            // +1 for the line break.
            var lineTokens = Estimate(line) + 1;

            if (runningTotal + lineTokens > maximumTokens)
            {
                break;
            }

            kept.Add(line);
            runningTotal += lineTokens;
        }

        return string.Join('\n', kept);
    }
}
