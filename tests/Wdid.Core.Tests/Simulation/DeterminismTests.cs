using Wdid.Core.Commands;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

public sealed class DeterminismTests
{
    /// <summary>A fixed pseudo-random command script (its own seeded generator, independent of the world's).</summary>
    public static IReadOnlyDictionary<int, ICommand[]> ChaoticScript(int ticks)
    {
        var rng = new System.Random(12345);
        var script = new Dictionary<int, ICommand[]>();
        for (var t = 0; t < ticks; t += 1 + rng.Next(30))
        {
            ICommand c = rng.Next(9) switch
            {
                0 => new MoveCommand(new Vec2(rng.Next(-1, 2), rng.Next(-1, 2))),
                1 => new RunCommand(rng.Next(2) == 0),
                2 => new JumpCommand(),
                3 => new InteractCommand(),
                4 => new BendCommand(),
                5 => new HideCommand(),
                6 => new MoveToCommand(rng.Next(1, 47), rng.Next(1, 33), rng.Next(2) == 0),
                7 => new MiniGameInputCommand(rng.Next(2) == 0 ? Wdid.Core.MiniGames.MiniGameInput.Press : Wdid.Core.MiniGames.MiniGameInput.Release),
                _ => new MoveCommand(Vec2.Zero),
            };
            script[t] = new[] { c };
        }

        return script;
    }

    public static string RunScripted(ulong seed, int ticks)
    {
        var world = World.CreateNew(TestWorlds.DefaultConfig, seed);
        var script = ChaoticScript(ticks);
        for (var t = 0; t < ticks; t++)
        {
            if (script.TryGetValue(t, out var commands))
                foreach (var c in commands) world.Enqueue(c);
            world.Tick();
        }

        return WorldStateSerializer.Serialize(world.State);
    }

    [Fact]
    public void SameSeedAndCommands_GiveIdenticalStateAfter10000Ticks()
    {
        var a = RunScripted(42, 10_000);
        var b = RunScripted(42, 10_000);

        a.Should().Be(b);
        a.Length.Should().BeGreaterThan(1000);
    }
}
