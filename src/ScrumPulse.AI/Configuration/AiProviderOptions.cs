namespace ScrumPulse.AI.Configuration;

/// <summary>One AI provider. Holds the name of the environment variable with the API key, never the key itself.</summary>
public sealed class AiProviderOptions
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Base address, including the version in the path.</summary>
    public string Endpoint { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    /// <summary>Replaces <see cref="Model"/>, for when a provider switches a model off between two releases.</summary>
    public string ModelEnvironmentVariable { get; set; } = string.Empty;

    public string ApiKeyEnvironmentVariable { get; set; } = string.Empty;

    /// <summary>Requests per day on the current plan.</summary>
    public int DailyRequestBudget { get; set; }

    /// <summary>
    /// Allows standup transcripts to be sent to this provider. Chat and insights never contain personal data.
    /// </summary>
    public bool ApprovedForPersonalData { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApiKeyEnvironmentVariable) &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable));

    public string? ReadApiKey() => Read(ApiKeyEnvironmentVariable);

    public string ReadModel() => Read(ModelEnvironmentVariable) is { Length: > 0 } model ? model.Trim() : Model;

    private static string? Read(string variable) =>
        string.IsNullOrWhiteSpace(variable) ? null : Environment.GetEnvironmentVariable(variable);
}
