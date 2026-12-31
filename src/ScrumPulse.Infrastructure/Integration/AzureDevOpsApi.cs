namespace ScrumPulse.Infrastructure.Integration;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ScrumPulse.Domain.Entities;

/// <summary>Sends requests to the project of one board connection, with the token of that squad.</summary>
internal sealed class AzureDevOpsApi(HttpClient httpClient, BoardConnection connection, string token)
{
    // Fixed version, the response format differs between versions.
    private const string ApiVersion = "7.1";

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public string OrganizationUrl { get; } = connection.OrganizationUrl.TrimEnd('/');

    public string ProjectUrl => $"{OrganizationUrl}/{Uri.EscapeDataString(connection.ProjectName)}";

    public Task<HttpResponseMessage> GetAsync(string url, CancellationToken cancellationToken) => SendAsync(HttpMethod.Get, url, null, cancellationToken);

    public Task<HttpResponseMessage> PostAsync(string url, object body, CancellationToken cancellationToken) => SendAsync(HttpMethod.Post, url, body, cancellationToken);

    public static Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        response.Content.ReadFromJsonAsync<T>(SerializerOptions, cancellationToken);

    /// <summary>
    /// The token is set per request. The HttpClient is shared, so a default header would send it to other
    /// organisations.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body, CancellationToken cancellationToken)
    {
        var separator = url.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        using var request = new HttpRequestMessage(method, $"{url}{separator}api-version={ApiVersion}");

        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($":{token}")));

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        return await httpClient.SendAsync(request, cancellationToken);
    }
}
