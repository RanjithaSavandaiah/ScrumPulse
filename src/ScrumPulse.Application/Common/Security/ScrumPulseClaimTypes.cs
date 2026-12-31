namespace ScrumPulse.Application.Common.Security;

/// <summary>Renaming one of these signs everybody out.</summary>
public static class ScrumPulseClaimTypes
{
    public const string TeamId = "sp:tid";

    public const string TeamRole = "sp:rol";

    public const string DisplayName = "sp:usr";

    /// <summary>Only set after signing in with a personal code.</summary>
    public const string SignInCodeId = "sp:sic";

    /// <summary>Only set after signing in with an account of the company.</summary>
    public const string MemberId = "sp:mid";
}
