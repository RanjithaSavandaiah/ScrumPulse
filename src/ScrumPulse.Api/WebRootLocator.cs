namespace ScrumPulse.Api;

/// <summary>Finds the folder that holds the built front end.</summary>
public static class WebRootLocator
{
    /// <summary>
    /// Looks for wwwroot next to the application (Docker), then where a local build puts it. The API also runs
    /// without one.
    /// </summary>
    public static string Find(string contentRoot, string workingDirectory)
    {
        var defaultRoot = Path.Combine(contentRoot, "wwwroot");

        string[] candidates =
        [
            defaultRoot,
            Path.Combine(workingDirectory, "wwwroot"),
            Path.Combine(workingDirectory, "src", "ScrumPulse.Api", "wwwroot"),
            Path.Combine(workingDirectory, "..", "ScrumPulse.Api", "wwwroot"),
            Path.Combine(workingDirectory, "src", "ScrumPulse.UI", "dist", "scrum-pulse.ui", "browser"),
            Path.Combine(workingDirectory, "..", "ScrumPulse.UI", "dist", "scrum-pulse.ui", "browser"),
            Path.Combine(contentRoot, "..", "ScrumPulse.UI", "dist", "scrum-pulse.ui", "browser"),
            Path.Combine(contentRoot, "..", "..", "..", "wwwroot"),
            Path.Combine(contentRoot, "..", "..", "..", "..", "ScrumPulse.UI", "dist", "scrum-pulse.ui", "browser")
        ];

        var found = candidates.FirstOrDefault(candidate => File.Exists(Path.Combine(candidate, "index.html")));

        return found is null ? Directory.CreateDirectory(defaultRoot).FullName : Path.GetFullPath(found);
    }
}
