using Wdid.Core.Simulation;

namespace Wdid.Core.Tests.Simulation;

public sealed class FixedStepClockTests
{
    [Fact]
    public void Advance_ReturnsWholeStepsAndKeepsRemainder()
    {
        var clock = new FixedStepClock(0.05, 10);

        clock.Advance(0.12).Should().Be(2);
        clock.Alpha.Should().BeApproximately(0.4, 1e-9);
        clock.Advance(0.03).Should().Be(1);
    }

    [Fact]
    public void Advance_ClampsHugeFrameTimes()
    {
        var clock = new FixedStepClock(0.05, 4);

        clock.Advance(10).Should().Be(4);
        clock.Alpha.Should().Be(0);
    }
}
