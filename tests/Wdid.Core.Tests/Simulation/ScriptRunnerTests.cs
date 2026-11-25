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
    public void Unless_SkipsAStepWhoseGoalAlreadyHolds_AndRunsItOtherwise()
    {
        var script = CommandScript.Parse("""
            { "name": "t", "steps": [
              { "do": "moveTo", "x": 9, "y": 9, "unless": "missionComplete" },
              { "wait": "arrived", "timeout": 60, "unless": "missionComplete" },
              { "wait": "seconds", "seconds": 1, "unless": "arrived" }
            ] }
            """);
        var done = World.CreateNew(TestWorlds.DefaultConfig, 1);
        done.State.Mission.Completed = true;
        var start = done.State.Player.Position;
        var skipping = new ScriptRunner(done, script);

        for (var i = 0; i < 40 && !skipping.Finished; i++) { skipping.BeforeTick(); done.Tick(); }

        skipping.Finished.Should().BeTrue();
        done.State.Player.Position.Should().Be(start, "the moveTo was skipped: the mission was already complete");
        done.State.Tick.Should().BeLessThan(20, "the one-second wait was skipped too: the player was standing still");
        skipping.Messages.Should().Equal(
            new[] { "[0.0s] already missionComplete: skipped 2 steps", "[0.0s] already arrived: skipped 1 step" },
            "a run of skipped steps is one line per reason, so a report shows which retries a run needed");

        var open = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var running = new ScriptRunner(open, script);
        while (!running.Finished) { running.BeforeTick(); open.Tick(); }

        running.Timeouts.Should().Be(0);
        running.Messages.Should().ContainSingle().Which.Should().EndWith("already arrived: skipped 1 step", "only the wait after arriving was skipped");
        GridPos.FromWorld(open.State.Player.Position).Should().Be(new GridPos(9, 9));
    }

    [Fact]
    public void ImpossibleWait_TimesOutInsteadOfHanging()
    {
        var script = CommandScript.Parse("""{ "name": "t", "steps": [ { "wait": "missionComplete", "timeout": 2 } ] }""");
        var world = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var runner = new ScriptRunner(world, script);

        while (!runner.Finished) { runner.BeforeTick(); world.Tick(); }

        runner.Timeouts.Should().Be(1);
        runner.Failed.Should().BeTrue("a required wait that times out fails the run");
        runner.Messages.Should().ContainSingle(m => m.Contains("TIMEOUT"));
        world.TimeSeconds.Should().BeApproximately(2, 0.1);
    }

    [Fact]
    public void OptionalWait_TimingOut_IsLoggedButDoesNotFailTheRun()
    {
        var script = CommandScript.Parse("""
            { "name": "t", "steps": [
              { "wait": "hidden", "timeout": 1, "optional": true },
              { "wait": "seconds", "seconds": 0.5 }
            ] }
            """);
        var world = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var runner = new ScriptRunner(world, script);

        while (!runner.Finished) { runner.BeforeTick(); world.Tick(); }

        runner.Failed.Should().BeFalse(runner.Report);
        runner.OptionalTimeouts.Should().Be(1);
        runner.Messages.Should().ContainSingle(m => m.Contains("skipped") && m.Contains("(optional)"));
    }

    [Fact]
    public void ScriptTimeLimit_ReachedBeforeTheLastStep_FailsTheRun()
    {
        var script = CommandScript.Parse("""
            { "name": "t", "maxSeconds": 2, "steps": [ { "wait": "missionComplete", "timeout": 60 } ] }
            """);
        var world = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var runner = new ScriptRunner(world, script);

        while (!runner.Finished) { runner.BeforeTick(); world.Tick(); }

        runner.Failed.Should().BeTrue();
        runner.Messages.Should().ContainSingle(m => m.Contains("script time limit"));
        world.TimeSeconds.Should().BeApproximately(2, 0.1);
    }

    [Fact]
    public void ScriptThatEndsExactlyAtItsTimeLimit_DoesNotFail()
    {
        var script = CommandScript.Parse("""{ "name": "t", "maxSeconds": 2, "steps": [ { "wait": "seconds", "seconds": 2 } ] }""");
        var world = World.CreateNew(TestWorlds.DefaultConfig, 1);
        var runner = new ScriptRunner(world, script);

        while (!runner.Finished) { runner.BeforeTick(); world.Tick(); }

        runner.Failed.Should().BeFalse(runner.Report);
    }

    [Fact]
    public void UnknownAction_Throws()
    {
        var script = CommandScript.Parse("""{ "name": "t", "steps": [ { "do": "fly" } ] }""");
        var runner = new ScriptRunner(World.CreateNew(TestWorlds.DefaultConfig, 1), script);

        runner.Invoking(r => r.BeforeTick()).Should().Throw<InvalidDataException>();
    }
}
