namespace ScrumPulse.AI.Configuration;

/// <summary>Settings for the AI coach. The defaults fit the free tiers of Groq and Gemini.</summary>
public sealed class AgentConfiguration
{
    public string Persona { get; set; } =
        "an experienced agile delivery coach who reasons only from the metrics provided";

    // Includes what the model thinks before it answers. Groq counts it with the question, and allows 8000 a minute.
    public int MaxResponseTokens { get; set; } = 3072;

    public int MaxContextTokens { get; set; } = 4096;

    public float Temperature { get; set; } = 0.2f;

    // How often the assistant may look something up for one question. Each round is a request to the provider.
    public int MaxToolRounds { get; set; } = 3;

    // One model call per hour and squad, not one per page view.
    public TimeSpan CacheTtl { get; set; } = TimeSpan.FromHours(1);

    public bool EnableEvaluation { get; set; } = true;

    // Below this the rule-based analysis is shown.
    public int MinQualityScore { get; set; } = 60;

    // The token count is an estimate.
    public double HeadroomPercentage { get; set; } = 0.15;

    public bool IsApprovedForPersonalData(string providerName) =>
        Providers.LastOrDefault(provider =>
            string.Equals(provider.Name, providerName, StringComparison.OrdinalIgnoreCase))?.ApprovedForPersonalData ?? false;

    public int HeadroomTokens => (int)(MaxContextTokens * HeadroomPercentage);

    public int EffectiveContextTokens => MaxContextTokens - HeadroomTokens;

    public AudioTranscriptionOptions AudioTranscription { get; set; } = new();

    // Tried in this order. Providers without a key are skipped.
    public List<AiProviderOptions> Providers { get; set; } =
    [
        new AiProviderOptions
        {
            Name = "Groq",
            Endpoint = "https://api.groq.com/openai/v1",
            Model = "openai/gpt-oss-120b",
            ModelEnvironmentVariable = "GROQ_MODEL",
            ApiKeyEnvironmentVariable = "GROQ_API_KEY",
            // The free plan allows 100.
            DailyRequestBudget = 90,
            ApprovedForPersonalData = true
        },
        new AiProviderOptions
        {
            Name = "Gemini",
            Endpoint = "https://generativelanguage.googleapis.com/v1beta/openai/",
            Model = "gemini-3.5-flash-lite",
            ModelEnvironmentVariable = "GEMINI_MODEL",
            ApiKeyEnvironmentVariable = "GEMINI_API_KEY",
            // The free plan allows 500.
            DailyRequestBudget = 450,
            // Google improves its products with what is sent on the free plan.
            ApprovedForPersonalData = false
        }
    ];
}

public sealed class AudioTranscriptionOptions
{
    // Must be one of the providers above, it shares their budget.
    public string ProviderName { get; set; } = "Groq";

    // Recordings are personal data. False turns voice standup off.
    public bool ApprovedForPersonalData { get; set; } = true;

    public string Endpoint { get; set; } = "https://api.groq.com/openai/v1/audio/transcriptions";

    public string Model { get; set; } = "whisper-large-v3-turbo";

    public string ApiKeyEnvironmentVariable { get; set; } = "GROQ_API_KEY";

    // Can be empty, but detection is unreliable for short sentences full of jargon.
    public string Language { get; set; } = "en";

    public string AudioContentType { get; set; } = "audio/webm";

    // Groq accepts up to 25 MB.
    public int MaxChunkBytes { get; set; } = 20 * 1024 * 1024;
}
