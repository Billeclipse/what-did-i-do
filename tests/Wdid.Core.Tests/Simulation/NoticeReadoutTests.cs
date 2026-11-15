using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

/// <summary>The "being noticed" readout the views draw: watchers, worst mood, one pulse per noticed act, shocks and alarms.</summary>
public sealed class NoticeReadoutTests
{
    private static readonly string[] Room =
    {
        "#########",
        "#.......#",
        "#.......#",
        "#.......#",
        "#########",
    };

    private const int A = 0;
    private const int B = 1;
    private const int C = 2;

    private static World ThreeNpcsAndAContact()
    {
        var npcs = new[]
        {
            TestWorlds.Npc("a", 1, 1), TestWorlds.Npc("b", 3, 1), TestWorlds.Npc("c", 5, 1),
            TestWorlds.Npc("contact", 7, 1) with { Contact = true },
        };
        return TestWorlds.Create(TestWorlds.Custom(Room, 4, 3, npcs: npcs)).World;
    }

    private static NpcState Npc(World world, string id) => world.State.Npcs.Single(n => n.Id == id);

    private static AnomalyNoticed Noticed(long tick, string action, string npc, bool shocked = false) =>
        new(tick, npc, new Anomaly(tick, tick, "conformity", action, 0.5, 0, "test", "test", new Vec2(4.5f, 3.5f), "room"), 0.5f, false, Shocked: shocked);

    private static void Notice(NoticeReadout readout, long tick, string action, params string[] ids) =>
        readout.Update(ids.Select(id => (IWorldEvent)Noticed(tick, action, id)).ToList());

    [Fact]
    public void Watchers_CountsWhoSeesThePlayer_WorstMoodWins_ContactsNeverCount()
    {
        var world = ThreeNpcsAndAContact();
        foreach (var npc in world.State.Npcs) npc.SeesPlayer = false;
        var readout = new NoticeReadout(world);
        readout.Watchers.Should().Be(0);
        readout.WorstWatcherMood.Should().Be(NpcMood.Friendly);

        Npc(world, "a").SeesPlayer = true;
        Npc(world, "a").Mood = NpcMood.Uneasy;
        Npc(world, "b").SeesPlayer = true;
        Npc(world, "b").Mood = NpcMood.Hostile;
        Npc(world, "c").Mood = NpcMood.Searching; // alarming, but not looking
        Npc(world, "contact").SeesPlayer = true;
        readout.Update(Array.Empty<IWorldEvent>());

        readout.Watchers.Should().Be(2);
        readout.WorstWatcherMood.Should().Be(NpcMood.Hostile);
    }

    [Fact]
    public void Pulse_StartsWhenAnActIsNoticed_AndCountsItsWitnesses()
    {
        var readout = new NoticeReadout(ThreeNpcsAndAContact());
        readout.PulseTick.Should().Be(-1);

        Notice(readout, 10, "bend", "a", "c");

        readout.PulseTick.Should().Be(10);
        readout.PulseWitnesses.Should().Be(2);
        readout.PulseShocked.Should().BeFalse();
        readout.IsWitness(A).Should().BeTrue();
        readout.IsWitness(B).Should().BeFalse();
        readout.IsWitness(C).Should().BeTrue();
    }

    [Fact]
    public void Pulse_TheNextSampleOfTheSameAct_IsNotNews_UnlessMoreSeeIt()
    {
        var world = ThreeNpcsAndAContact();
        var readout = new NoticeReadout(world);
        var sample = world.Context.SampleTicks;

        Notice(readout, 10, "run", "a");
        Notice(readout, 10 + sample, "run", "a");
        readout.PulseTick.Should().Be(10, "still the same run");

        Notice(readout, 10 + (2 * sample), "run", "a", "b");
        readout.PulseTick.Should().Be(10 + (2 * sample), "a second Projection now sees it");
        readout.PulseWitnesses.Should().Be(2);

        Notice(readout, 10 + (3 * sample), "run", "a");
        readout.PulseTick.Should().Be(10 + (2 * sample), "fewer witnesses of the same act: no new pulse");
        readout.IsWitness(A).Should().BeTrue();
    }

    [Fact]
    public void Pulse_ADifferentAct_OrTheSameActAfterAPause_PulsesAgain()
    {
        var world = ThreeNpcsAndAContact();
        var readout = new NoticeReadout(world);
        var sample = world.Context.SampleTicks;

        Notice(readout, 10, "run", "a", "b");
        Notice(readout, 11, "jump", "a");
        readout.PulseTick.Should().Be(11);
        readout.PulseWitnesses.Should().Be(1);
        readout.IsWitness(B).Should().BeFalse("b saw the run, not the jump");

        var later = 11 + (4 * sample);
        Notice(readout, later, "jump", "a");
        readout.PulseTick.Should().Be(later, "the act stopped and started again");
    }

    [Fact]
    public void Shock_MarksThePulseAndTheWitness_AndPulsesEvenMidAct()
    {
        var world = ThreeNpcsAndAContact();
        var readout = new NoticeReadout(world);
        var sample = world.Context.SampleTicks;

        Notice(readout, 10, "lurk", "a");
        readout.Update(new IWorldEvent[] { Noticed(10 + sample, "lurk", "a", shocked: true) });

        readout.PulseTick.Should().Be(10 + sample, "the first shock of a continuing act is news");
        readout.PulseShocked.Should().BeTrue();
        readout.IsShocked(A).Should().BeTrue();
        readout.IsShocked(B).Should().BeFalse();

        readout.Update(new IWorldEvent[] { Noticed(10 + (2 * sample), "lurk", "a", shocked: true) });
        readout.PulseTick.Should().Be(10 + sample, "already shocked: the next sample is not news");
    }

    [Fact]
    public void Alarm_RemembersWhoAlarmedWhom_UntilTheNextAlarm()
    {
        var readout = new NoticeReadout(ThreeNpcsAndAContact());
        readout.AlarmTick.Should().Be(-1);
        readout.AlarmedBy(B).Should().Be(-1);

        readout.Update(new IWorldEvent[]
        {
            Noticed(10, "bend", "a", shocked: true),
            new AlarmRaised(10, "b", "a", 0.25f, 0.25f),
        });

        readout.AlarmTick.Should().Be(10);
        readout.AlarmedBy(B).Should().Be(A);
        readout.AlarmedBy(C).Should().Be(-1);
        readout.IsWitness(B).Should().BeFalse("b saw nothing itself");

        readout.Update(new IWorldEvent[] { Noticed(50, "bend", "b", shocked: true), new AlarmRaised(50, "c", "b", 0.25f, 0.25f) });
        readout.AlarmedBy(B).Should().Be(-1, "that was the previous alarm");
        readout.AlarmedBy(C).Should().Be(B);
    }

    [Theory]
    [InlineData("chaotic.json")]
    [InlineData("human.json")]
    public void RealRun_AgreesWithTheEvents_OnEveryTick_AndAllocatesNothing(string script)
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, 7);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", script)));
        var readout = new NoticeReadout(world);
        var contacts = world.Config.Level.Npcs.Where(n => n.Contact).Select(n => n.Id).ToHashSet();
        var pulses = 0;
        var shockedPulses = 0;
        long lastPulse = -1;
        long allocated = 0;
        while (!runner.Finished && !world.State.Mission.Completed)
        {
            runner.BeforeTick();
            var seen = events.Count;
            world.Tick();
            var before = GC.GetAllocatedBytesForCurrentThread();
            readout.Update();
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;

            readout.Watchers.Should().Be(world.State.Npcs.Count(n => n.SeesPlayer && !contacts.Contains(n.Id)));
            var alarms = events.Skip(seen).OfType<AlarmRaised>().ToList();
            if (alarms.Count > 0)
            {
                readout.AlarmTick.Should().Be(alarms[0].Tick);
                foreach (var alarm in alarms)
                    world.State.Npcs[readout.AlarmedBy(world.State.Npcs.FindIndex(n => n.Id == alarm.NpcId))].Id.Should().BeOneOf(alarms.Where(a => a.NpcId == alarm.NpcId).Select(a => a.WitnessId));
            }

            if (readout.PulseTick == lastPulse) continue;
            var noticedNow = events.Skip(seen).OfType<AnomalyNoticed>().ToList();
            lastPulse = readout.PulseTick;
            pulses++;
            if (readout.PulseShocked) shockedPulses++;
            noticedNow.Should().NotBeEmpty("a pulse only starts when something was noticed this tick");
            readout.PulseTick.Should().Be(noticedNow[0].Tick, "a pulse starts on the tick the act was noticed");
            readout.PulseWitnesses.Should().Be(noticedNow.Select(e => e.NpcId).Distinct().Count(), "the pulse counts exactly who noticed on that tick");
            readout.PulseShocked.Should().Be(noticedNow.Any(e => e.Shocked));
        }

        runner.ShouldHaveNoRequiredTimeouts();
        pulses.Should().BeGreaterThan(3, "the run is noticed again and again");
        pulses.Should().BeLessThan(events.OfType<AnomalyNoticed>().Count(), "samples of one continuous act share a pulse");
        shockedPulses.Should().BeGreaterThan(0, "a heavy act in plain sight shocks someone");
        allocated.Should().Be(0);
    }
}
