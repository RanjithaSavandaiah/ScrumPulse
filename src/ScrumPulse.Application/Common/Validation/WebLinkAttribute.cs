namespace ScrumPulse.Application.Common.Validation;

using System.ComponentModel.DataAnnotations;

/// <summary>Links are shown to the whole squad, so only web addresses are accepted. Empty is allowed.</summary>
public sealed class WebLinkAttribute() : ValidationAttribute("The {0} field must be a full web address, starting with https://.")
{
    public override bool IsValid(object? value) => value is not string text || string.IsNullOrWhiteSpace(text) || IsWebLink(text);

    public static bool IsWebLink(string text) =>
        Uri.TryCreate(text.Trim(), UriKind.Absolute, out var link) && (link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeHttp);
}
