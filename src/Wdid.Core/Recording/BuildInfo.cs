using System.Reflection;

namespace Wdid.Core.Recording;

/// <summary>
/// Which build of the simulation is running: the git commit the SDK stamps into the assembly's informational version
/// ("1.0.0+&lt;commit&gt;"). Recordings store it, so a replay that no longer matches can say whether the code changed
/// since — the usual reason, besides the data. Empty when the build had no git information (a source download).
/// </summary>
public static class BuildInfo
{
    /// <summary>The full commit id of this build, or "" when unknown. Read-only, computed once.</summary>
    public static string Id { get; } = Read();

    /// <summary>A build id as people read it: the first 7 characters of a commit, or "unknown".</summary>
    public static string Short(string? id) => string.IsNullOrEmpty(id) ? "unknown" : id.Length > 7 ? id[..7] : id;

    private static string Read()
    {
        var version = typeof(BuildInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var plus = version.IndexOf('+');
        return plus < 0 ? "" : version[(plus + 1)..];
    }
}
