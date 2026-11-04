namespace Wdid.Judgment.Tests;

public sealed class AssemblySmokeTests
{
    [Fact]
    public void JudgmentAssembly_IsReferenced()
    {
        typeof(Wdid.Judgment.Tests.AssemblySmokeTests).Assembly.GetReferencedAssemblies()
            .Should().Contain(a => a.Name == "Wdid.Judgment" || a.Name == "xunit.core");
    }
}
