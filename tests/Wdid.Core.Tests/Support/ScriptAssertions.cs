using Wdid.Core.Scripting;

namespace Wdid.Core.Tests.Support;

/// <summary>
/// Shared check for every test that plays a repository script: a required wait that timed out means the scenario no longer
/// happens as written, and the test must say so instead of passing on whatever the run did next.
/// </summary>
public static class ScriptAssertions
{
    public static void ShouldHaveNoRequiredTimeouts(this ScriptRunner runner) =>
        runner.Failed.Should().BeFalse($"every required script wait must be met (mark it \"optional\": true otherwise):{Environment.NewLine}{runner.Report}");
}
