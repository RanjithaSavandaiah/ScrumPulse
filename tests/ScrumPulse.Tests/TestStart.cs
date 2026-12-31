namespace ScrumPulse.Tests;

using System.Runtime.CompilerServices;

internal static class TestStart
{
    /// <summary>Npgsql reads this once, so it has to be set before the first test that uses it. Program.cs does the same.</summary>
    [ModuleInitializer]
    internal static void UseTheTimestampsOfTheApplication() =>
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
}
