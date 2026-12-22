using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.Systems;

namespace Wdid.Presentation;

/// <summary>
/// Where the train is drawn this frame. Core only knows when it arrives, stands and leaves
/// (<see cref="TrainTraffic.Of"/>); this turns that into a movement — braking in, pulling away — that the train, its
/// passengers and the light on the platform all share. It comes out of a tunnel at the east end and goes back into it.
/// In the ending, when the simulation rests, it drives off by itself with everyone on board.
/// </summary>
public sealed class TrainPose
{
    /// <summary>How long the last train takes to pull out of sight.</summary>
    public const float EndingSeconds = 2.2f;
    private const float EndingDoors = 0.4f;

    private Rect2 _zone;
    private bool _ending;

    /// <summary>True if the level has a train at all.</summary>
    public bool Exists { get; private set; }

    /// <summary>The rails, in world pixels.</summary>
    public Rect2 Zone => _zone;

    /// <summary>False while there is only the empty track.</summary>
    public bool Visible { get; private set; }

    /// <summary>How far east of its place at the platform the train is, in pixels.</summary>
    public float Offset { get; private set; }

    /// <summary>0 = doors closed, 1 = open.</summary>
    public float Doors { get; private set; }

    /// <summary>How strongly it lights the platform: grows as it comes in, gone once its doors are open.</summary>
    public float Light { get; private set; }

    public void Bind(World world)
    {
        var zone = world.Config.Mission.Train?.Zone ?? "train";
        var (minX, minY, maxX, maxY) = (int.MaxValue, int.MaxValue, -1, -1);
        for (var y = 0; y < world.Map.Height; y++)
        for (var x = 0; x < world.Map.Width; x++)
        {
            if (world.Map.TileAt(new GridPos(x, y)).ZoneId != zone) continue;
            (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
        }

        Exists = maxX >= 0;
        if (Exists) _zone = new Rect2(new Vector2(minX, minY) * Palette.Tile, new Vector2(maxX - minX + 1, maxY - minY + 1) * Palette.Tile);
        Update(world, 1f);
    }

    /// <summary>Follows the simulation, <paramref name="alpha"/> of the way from the previous tick to the current one.</summary>
    public void Update(World world, float alpha)
    {
        if (!Exists || _ending) return;
        var train = world.Config.Mission.Train;
        var (phase, progress) = TrainTraffic.Of(train, world.State.Mission);
        Visible = phase != TrainPhase.Away;
        (Offset, Doors, Light) = (0f, 1f, 0f);
        if (train is null) return;
        var late = (1f - alpha) * world.TickSeconds;
        if (phase == TrainPhase.Arriving) Arrive((progress * train.ArriveSeconds) - late, train.ArriveSeconds, train.DoorSeconds);
        if (phase == TrainPhase.Leaving) Leave((progress * train.LeaveSeconds) - late, train.LeaveSeconds, train.DoorSeconds);
    }

    /// <summary>The ending: <paramref name="seconds"/> since the train started to leave with everyone on it.</summary>
    public void DriveOff(float seconds)
    {
        _ending = true;
        Visible = true;
        Light = 0f;
        Leave(seconds, EndingSeconds, EndingDoors);
    }

    /// <summary>
    /// Where something standing at <paramref name="at"/> is drawn: in the ending whatever is on the train moves with it.
    /// </summary>
    public Vector2 Carry(Vector2 at) => _ending && _zone.HasPoint(at) ? at + new Vector2(Offset, 0) : at;

    /// <summary>True for a place on the rails that the tunnel already hides.</summary>
    public bool Swallows(Vector2 at) => Exists && at.X > _zone.End.X - 10f && at.Y < _zone.End.Y && at.Y > _zone.Position.Y;

    private void Arrive(float seconds, float total, float doors)
    {
        var roll = Math.Clamp(seconds / (total - doors), 0f, 1f);
        Offset = _zone.Size.X * (1f - roll) * (1f - roll); // braking: fast in, gently to a stop
        Doors = Math.Clamp((seconds - (total - doors)) / doors, 0f, 1f);
        Light = Math.Min(1f, roll * 2f) * (1f - Doors);
    }

    private void Leave(float seconds, float total, float doors)
    {
        var roll = Math.Clamp((seconds - doors) / (total - doors), 0f, 1f);
        Doors = 1f - Math.Clamp(seconds / doors, 0f, 1f);
        Offset = _zone.Size.X * roll * roll;
    }
}
