namespace ScrumPulse.Api;

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;
using ScrumPulse.Api.Security;

/// <summary>Serves the prerendered public pages and the shell of the application.</summary>
public static class PublicSite
{
    /// <summary>The page Angular fills in the browser.</summary>
    private const string AppShell = "index.csr.html";
    private const string NotFoundPage = "not-found/index.html";

    private static readonly Dictionary<string, string> Moved = new()
    {
        ["/privacy"] = "/privacy-policy",
        ["/terms-of-service"] = "/terms",
        ["/dashboard"] = "/app"
    };

    /// <summary>Whether a page belongs to the application, which shows personal data and never ads.</summary>
    public static bool IsApplication(PathString path) =>
        path.StartsWithSegments("/app") || path.StartsWithSegments("/demo") || path.StartsWithSegments("/api");

    /// <summary>Hashes of the inline scripts in the built page, for the content security policy.</summary>
    public static string InlineScriptHashes(IFileProvider files)
    {
        var shell = files.GetFileInfo(AppShell);
        if (!shell.Exists) return string.Empty;

        using var reader = new StreamReader(shell.CreateReadStream());
        var scripts = Regex.Matches(reader.ReadToEnd().ReplaceLineEndings("\n"), "<script>(.*?)</script>", RegexOptions.Singleline);
        return string.Join(' ', scripts.Select(script => $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script.Groups[1].Value)))}'"));
    }

    /// <summary>Serves /about/index.html when a visitor asks for /about.</summary>
    public static IApplicationBuilder UsePrerenderedPages(this IApplicationBuilder app, IFileProvider files)
    {
        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsGet(context.Request.Method) && FindPage(context.Request.Path, files) is { } page)
            {
                await SendPublicPageAsync(context, page);
                return;
            }

            await next();
        });

        return app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            OnPrepareResponse = context =>
            {
                context.Context.Response.Headers.CacheControl = Path.GetExtension(context.File.Name) switch
                {
                    // Angular puts a hash in the name of scripts and styles, so a changed file has a new name.
                    ".js" or ".css" => "public, max-age=31536000, immutable",
                    ".svg" or ".webp" or ".png" or ".ico" => "public, max-age=86400",
                    _ => "no-cache"
                };
            }
        });
    }

    private static IFileInfo? FindPage(PathString path, IFileProvider files)
    {
        const string fileName = "/index.html";
        var address = path.Value ?? string.Empty;
        if (address.EndsWith(fileName, StringComparison.Ordinal)) address = address[..^fileName.Length];
        if (Path.HasExtension(address) || IsApplication(address)) return null;

        var page = files.GetFileInfo($"{address.TrimEnd('/')}{fileName}");
        return page.Exists ? page : null;
    }

    /// <summary>
    /// The scripts of the page get a random value that is also in the policy. A script somebody injects does not
    /// have it. The value is new each time, so there is no ETag to compare.
    /// </summary>
    private static async Task SendPublicPageAsync(HttpContext context, IFileInfo page)
    {
        using var reader = new StreamReader(page.CreateReadStream());
        var html = await reader.ReadToEndAsync(context.RequestAborted);
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.ContentSecurityPolicy = html.Contains("/adsbygoogle.js", StringComparison.Ordinal)
            ? ContentSecurityPolicy.WithAds(nonce)
            : ContentSecurityPolicy.WithoutOtherSites($"'nonce-{nonce}'");

        await context.Response.WriteAsync(
            html.Replace("<script", $"<script nonce=\"{nonce}\"", StringComparison.Ordinal)
                .Replace("<link rel=\"modulepreload\"", $"<link nonce=\"{nonce}\" rel=\"modulepreload\"", StringComparison.Ordinal),
            context.RequestAborted);
    }

    /// <summary>
    /// Everything that is neither a file nor an API call. Unknown addresses get a 404, otherwise search engines
    /// index them as copies of the home page.
    /// </summary>
    public static void MapPagesWithoutAFile(this IEndpointRouteBuilder endpoints, IFileProvider files)
    {
        foreach (var (from, to) in Moved)
        {
            endpoints.MapGet(from, () => Results.Redirect(to, permanent: true)).AllowAnonymous();
        }

        endpoints.MapFallback("{*path}", async context =>
        {
            var isKnown = context.Request.Path.StartsWithSegments("/app") || context.Request.Path.StartsWithSegments("/demo");
            var page = files.GetFileInfo(isKnown ? AppShell : NotFoundPage);
            context.Response.StatusCode = isKnown ? StatusCodes.Status200OK : StatusCodes.Status404NotFound;
            if (!page.Exists || context.Request.Path.StartsWithSegments("/api")) return;

            if (isKnown)
            {
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.Headers.CacheControl = "no-cache";
                await context.Response.SendFileAsync(page);
            }
            else
            {
                await SendPublicPageAsync(context, page);
            }
        }).AllowAnonymous();
    }
}
