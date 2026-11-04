using Wdid.Core.Simulation;
using Wdid.Core.Randomness;
using Wdid.Core.Events;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

public sealed class SerializationTests
{
    [Fact]
    public void WorldState_RoundTripsThroughJson()
    {
        var world = World.CreateNew(TestWorlds.DefaultConfig, 3);
        var script = DeterminismTests.ChaoticScript(1500);
        for (var t = 0; t < 1500; t++)
        {
            if (script.TryGetValue(t, out var cs)) foreach (var c in cs) world.Enqueue(c);
            world.Tick();
        }

        var json = WorldStateSerializer.Serialize(world.State);
        var restored = WorldStateSerializer.Deserialize(json);

        WorldStateSerializer.Serialize(restored).Should().Be(json);
        restored.Log.Count.Should().Be(world.State.Log.Count);
    }

    [Fact]
    public void LoadedState_ContinuesExactlyLikeTheOriginal()
    {
        var original = World.CreateNew(TestWorlds.DefaultConfig, 9);
        original.Run(600);
        var saved = WorldStateSerializer.Serialize(original.State);
        var loaded = new World(TestWorlds.DefaultConfig, WorldStateSerializer.Deserialize(saved), new SplitMix64Random(0), new EventBus());

        original.Run(800);
        loaded.Run(800);

        WorldStateSerializer.Serialize(loaded.State).Should().Be(WorldStateSerializer.Serialize(original.State));
    }
}
