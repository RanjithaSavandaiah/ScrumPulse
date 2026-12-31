namespace ScrumPulse.Api.Security;

/// <summary>What a page may load and run. An injected script does nothing, because the policy does not know it.</summary>
public static class ContentSecurityPolicy
{
    private const string Always = "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>
    /// Nothing from other sites. Trusted types make the browser refuse text as HTML, unless Angular has cleaned it.
    /// Styles stay inline, because Angular adds those of a component while the page runs.
    /// </summary>
    /// <param name="scripts">Hashes or a nonce for the inline scripts of the page.</param>
    public static string WithoutOtherSites(string scripts) =>
        "default-src 'self'; " +
        $"script-src 'self' {scripts}; " +
        "style-src 'self' 'unsafe-inline'; " +
        "font-src 'self' data:; " +
        "img-src 'self' data: blob:; " +
        "connect-src 'self' blob: data:; " +
        "media-src 'self' blob:; " +
        "worker-src 'self' blob:; " +
        "require-trusted-types-for 'script'; trusted-types angular angular#bundler angular#unsafe-bypass; " +
        Always;

    /// <summary>
    /// For pages with ads, as Google describes it. Scripts need the nonce or have to be loaded by one that has it.
    /// Browsers that know nonces ignore 'unsafe-inline' and https: for scripts, they are for old ones.
    /// </summary>
    public static string WithAds(string nonce) =>
        "default-src 'self'; " +
        $"script-src 'nonce-{nonce}' 'strict-dynamic' 'unsafe-eval' 'unsafe-inline' https:; " +
        "style-src 'self' 'unsafe-inline' https:; " +
        "font-src 'self' https: data:; " +
        "img-src 'self' https: data:; " +
        "connect-src 'self' https:; " +
        "frame-src https:; " +
        Always;
}
