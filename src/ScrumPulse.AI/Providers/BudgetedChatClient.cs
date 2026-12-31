namespace ScrumPulse.AI.Providers;

using System.ClientModel;
using System.Globalization;
using Microsoft.Extensions.AI;

/// <summary>
/// Counts every request to a provider, also the extra ones an agent makes to use a tool, and refuses when today's
/// are used up.
/// </summary>
public sealed class BudgetedChatClient(IChatClient innerClient, string providerName, ProviderRequestBudgets budgets)
    : DelegatingChatClient(innerClient)
{
    private const int TooManyRequests = 429;

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Reserve();

        try
        {
            return await base.GetResponseAsync(messages, options, cancellationToken);
        }
        catch (ClientResultException exception) when (exception.Status == TooManyRequests)
        {
            budgets.RecordQuotaExhausted(providerName, ReadRetryAfter(exception));
            throw new ProviderOverLimitException(providerName, exception);
        }
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Reserve();
        return base.GetStreamingResponseAsync(messages, options, cancellationToken);
    }

    private void Reserve()
    {
        if (!budgets.TryReserve(providerName)) throw new ProviderOverLimitException(providerName);
    }

    private static TimeSpan? ReadRetryAfter(ClientResultException exception) =>
        exception.GetRawResponse()?.Headers.TryGetValue("Retry-After", out var value) == true
        && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;
}

/// <summary>The provider was not asked, or refused, because of its limits. Not an error: the next one is tried.</summary>
public sealed class ProviderOverLimitException(string providerName, Exception? innerException = null)
    : Exception($"{providerName} has no requests left for now.", innerException);
