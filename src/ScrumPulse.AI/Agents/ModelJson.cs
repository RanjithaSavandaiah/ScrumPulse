namespace ScrumPulse.AI.Agents;

using System.Text.Json;

internal static class ModelJson
{
    /// <summary>
    /// Models sometimes put the JSON in a code fence or a sentence in front of it, so only the outer object is read.
    /// Null when that is not possible.
    /// </summary>
    public static T? Read<T>(string? answer) where T : class
    {
        var start = answer?.IndexOf('{') ?? -1;
        var end = answer?.LastIndexOf('}') ?? -1;
        if (start < 0 || end <= start) return null;

        try
        {
            return JsonSerializer.Deserialize<T>(answer![start..(end + 1)], JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
