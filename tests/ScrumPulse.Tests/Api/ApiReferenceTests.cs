namespace ScrumPulse.Tests.Api;

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed partial class ApiReferenceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void EveryAddressInTheReferenceExists_AndEveryControllerIsInIt()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .Select(endpoint => (
                Methods: endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods,
                Path: Normalise(endpoint.RoutePattern.RawText!["api".Length..]),
                Controller: endpoint.Metadata.GetRequiredMetadata<ControllerActionDescriptor>().ControllerName))
            .ToList();
        var documented = ReadReference();

        Assert.NotEmpty(documented);
        Assert.DoesNotContain(documented, address => !endpoints.Any(endpoint =>
            (address.Method is null || endpoint.Methods.Contains(address.Method)) && Matches(address.Path, endpoint.Path)));

        var documentedControllers = endpoints
            .Where(endpoint => documented.Any(address => Matches(address.Path, endpoint.Path)))
            .Select(endpoint => endpoint.Controller)
            .ToHashSet();
        Assert.DoesNotContain(endpoints, endpoint => !documentedControllers.Contains(endpoint.Controller));
    }

    /// <summary>Reads the first column of the tables, where <c>`GET`, `POST /sprints`</c> means both methods.</summary>
    private static List<(string? Method, string Path)> ReadReference()
    {
        List<(string? Method, string Path)> addresses = [];

        foreach (var row in File.ReadLines(ReferencePath()).Where(line => line.StartsWith("| `", StringComparison.Ordinal)))
        {
            List<string> methods = [];
            foreach (var code in Code().Matches(row.Split('|')[1]).Select(match => match.Groups[1].Value.Split(' ')))
            {
                if (!code[0].StartsWith('/')) methods.Add(code[0]);
                if (!code[^1].StartsWith('/')) continue;

                var path = Normalise(code[^1]);
                addresses.AddRange(methods.Count == 0 ? [(null, path)] : [.. methods.Select(method => ((string?)method, path))]);
                methods.Clear();
            }
        }

        return addresses;
    }

    private static bool Matches(string documented, string path) =>
        documented.EndsWith("/*", StringComparison.Ordinal) ? path.StartsWith(documented[..^2], StringComparison.Ordinal) : path == documented;

    private static string Normalise(string path) => Parameter().Replace(path.Split('?')[0], "{}").ToLowerInvariant();

    private static string ReferencePath([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "wiki", "API-Reference.md");

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Code();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Parameter();
}
