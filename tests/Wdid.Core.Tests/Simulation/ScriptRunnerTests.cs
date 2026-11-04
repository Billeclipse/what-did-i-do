using Wdid.Core.Geometry;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

public sealed class ScriptRunnerTests
{
    [Fact]
    public void MoveToThenArrived_ReachesTile()
    {
        var script = CommandScript.Parse("""
            { "name": "t", "steps": [
              { "do": "moveTo", "x": 9, "y": 9 },
              { "wait": "arrived", "timeout": 60 },
              { "do": "interact" },
              { "wait": "step", "value": "find_briefcase", "timeout": 5 }
            ] }
            """);
        var world = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var runner = new ScriptRunner(world, script);

        while (!runner.Finished) { runner.BeforeTick(); world.Tick(); }

        runner.Timeouts.Should().Be(0, string.Join("\n", runner.Messages));
        GridPos.FromWorld(world.State.Player.Position).Should().Be(new GridPos(9, 9));
        world.Context.CurrentStep.Id.Should().Be("find_briefcase");
    }

    [Fact]
    public void ImpossibleWait_TimesOutInsteadOfHanging()
    {
        var script = CommandScript.Parse("""{ "name": "t", "steps": [ { "wait": "missionComplete", "timeout": 2 } ] }""");
        var world = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var runner = new ScriptRunner(world, script);

        while (!runner.Finished) { runner.BeforeTick(); world.Tick(); }

        runner.Timeouts.Should().Be(1);
        world.TimeSeconds.Should().BeApproximately(2, 0.1);
    }

    [Fact]
    public void UnknownAction_Throws()
    {
        var script = CommandScript.Parse("""{ "name": "t", "steps": [ { "do": "fly" } ] }""");
        var runner = new ScriptRunner(World.CreateNew(TestWorlds.DefaultConfig, 1), script);

        runner.Invoking(r => r.BeforeTick()).Should().Throw<InvalidDataException>();
    }
}
