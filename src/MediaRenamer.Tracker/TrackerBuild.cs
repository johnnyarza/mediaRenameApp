using System.Reflection;

namespace MediaRenamer.Tracker;

/// <summary>Which build of the tracker this is, for the status answer and the Settings page.</summary>
public static class TrackerBuild
{
    /// <summary>
    /// "0.1.0 (abc1234)": the project version and, in an image built by the workflow, the commit it was built from
    /// (passed to the Dockerfile as SOURCE_REVISION).
    /// </summary>
    public static string Version { get; } = Describe(
        typeof(TrackerBuild).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public static string Describe(string? informationalVersion)
    {
        var parts = (informationalVersion ?? "0.0.0").Split('+', 2);
        return parts.Length == 2 && parts[1].Length > 0 ? $"{parts[0]} ({parts[1][..Math.Min(7, parts[1].Length)]})" : parts[0];
    }
}
