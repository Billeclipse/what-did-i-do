using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Missions;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class ObjectiveAndJudgingTests
{
    [Fact]
    public void ObjectiveRegistry_KnowsTheDefaultTypes_AndRejectsDuplicates()
    {
        var registry = ObjectiveRegistry.CreateDefault();

        registry.Types.Should().BeEquivalentTo("interact", "hold_item", "reach_zone", "catch_train", "give_item");
        registry.Invoking(r => r.Register(new HoldItemObjective())).Should().Throw<ArgumentException>();
        registry.Invoking(r => r.Get("dance")).Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void NewObjectiveTypes_PlugInWithoutTouchingTheMissionSystem()
    {
        var rows = new[] { "######", "#....#", "######" };
        var config = TestWorlds.Custom(rows, 1, 1);
        var (world, events) = TestWorlds.Create(config);

        world.Run(10);

        events.OfType<MissionCompleted>().Should().BeEmpty("the test-only 'never' objective is registered and never met");
        world.Context.CurrentStep.Objective.Type.Should().Be(NeverObjective.TypeId);
    }

    /// <summary>The hand-over is recorded by the mission system, after the norm pass: it must still be judged and perceived live.</summary>
    [Fact]
    public void ActionsRecordedLateInTheTick_AreJudgedAndPerceivedLive()
    {
        var rows = new[] { "##########", "#........#", "##########" };
        var contact = TestWorlds.Npc("contact", 4, 1, alertness: 0) with { Contact = true };
        var watcher = TestWorlds.Npc("watcher", 7, 1);
        var items = new[] { new ItemConfig { Id = "gem", Name = "gem", X = 2, Y = 1, TheftScore = 0 } };
        var mission = new MissionConfig
        {
            Id = "m", Name = "m",
            Steps = new[]
            {
                new MissionStepConfig
                {
                    Id = "give", Text = "give", CheckpointX = 1, CheckpointY = 1,
                    Objective = new ObjectiveConfig { Type = GiveItemObjective.TypeId, Item = "gem", Target = "contact" },
                },
            },
        };
        var config = TestWorlds.Custom(rows, 3, 1, npcs: new[] { contact, watcher }, items: items, mission: mission);
        var handover = new NormConfig
        {
            Id = "handover", Name = "Don't hand things to strangers",
            Actions = new[] { new NormActionConfig { Action = ActionTypes.GiveItem, Score = 1, Loudness = 0, Reason = "Handed over the {target}", NoticeText = "Someone saw the hand-over" } },
        };
        config = config with { Norms = new NormsConfig { Norms = config.Norms.Norms.Append(handover).ToList() } };
        var (world, events) = TestWorlds.Create(config);
        world.State.Npcs[1].Facing = new Vec2(-1, 0);

        world.Enqueue(new TakeItemCommand("gem"));
        world.Tick();
        world.Enqueue(new InteractCommand());
        world.Tick();

        world.State.Mission.Completed.Should().BeTrue();
        var tick = events.OfType<MissionCompleted>().Single().Tick;
        events.OfType<AnomalyCommitted>().Should().ContainSingle(a => a.Anomaly.NormId == "handover").Which.Tick.Should().Be(tick);
        events.OfType<AnomalyNoticed>().Should().Contain(n => n.NpcId == "watcher" && n.Anomaly.NormId == "handover" && n.Tick == tick);
    }

    [Theory]
    [InlineData("scripts/chaotic.json")]
    [InlineData("godot/Tests/smoke_script.json")]
    public void LiveJudgement_EqualsReplayOfTheLog(string script)
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig, 7);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File(script.Split('/'))));
        while (!runner.Finished && !world.State.Mission.Completed) { runner.BeforeTick(); world.Tick(); }
        runner.ShouldHaveNoRequiredTimeouts();

        var live = world.State.Log.Query(new() { ActorId = ActorIds.World, ActionType = ActionTypes.Anomaly })
            .Select(r => (r.Tick, Norm: r.Tags[0])).OrderBy(x => x.Tick).ThenBy(x => x.Norm).ToList();
        var replay = LevelSummaryBuilder.Build(world.Config, world.State.Log, world.State.Tick).Replay.Results
            .Select(r => (r.Tick, Norm: r.RuleId)).OrderBy(x => x.Tick).ThenBy(x => x.Norm).ToList();

        live.Should().NotBeEmpty();
        live.Should().Equal(replay);
    }
}
