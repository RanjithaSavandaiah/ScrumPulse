namespace ScrumPulse.Api.Security;

/// <summary>
/// Sign-in with the accounts of one company, over OpenID Connect. Off unless it is configured completely.
/// </summary>
/// <param name="Name">Shown on the button.</param>
/// <param name="Problem">Why it is off although somebody tried to configure it.</param>
public sealed record CompanySignIn(string Authority, string ClientId, string ClientSecret, string Name, string? Problem)
{
    public const string Scheme = "CompanyAccount";
    public const string CallbackPath = "/signin-oidc";

    private const string Section = "Sso";

    // Anybody in the world can have an account there, and choose what its email address says.
    private static readonly string[] SharedTenants = ["common", "organizations", "consumers"];

    public bool IsEnabled => Problem is null && Authority.Length > 0;

    public static CompanySignIn Read(IConfiguration configuration)
    {
        string Setting(string name) => configuration[$"{Section}:{name}"]?.Trim() ?? "";

        var (authority, clientId, clientSecret) = (Setting("Authority"), Setting("ClientId"), Setting("ClientSecret"));
        var name = Setting("Name") is { Length: > 0 } chosen ? chosen : "company account";

        return new CompanySignIn(authority, clientId, clientSecret, name, FindProblem(authority, clientId, clientSecret));
    }

    private static string? FindProblem(string authority, string clientId, string clientSecret)
    {
        if (authority.Length + clientId.Length + clientSecret.Length == 0) return null;
        if (authority.Length == 0 || clientId.Length == 0 || clientSecret.Length == 0)
            return "Sso__Authority, Sso__ClientId and Sso__ClientSecret are needed together";
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
            return "Sso__Authority must start with https://";

        return address.Segments.Any(segment => SharedTenants.Contains(segment.Trim('/'), StringComparer.OrdinalIgnoreCase))
            ? "Sso__Authority must contain the id of your own tenant"
            : null;
    }
}
