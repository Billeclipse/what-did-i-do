namespace Wdid.Core.Config;

/// <summary>
/// The train as a thing that moves (milestone V1): it rolls in, opens its doors, stands, and leaves with everyone who
/// lives on it. Null in a mission recorded before it, where the train is simply there or not and its passengers stand on
/// the rails meanwhile, so those recordings keep replaying exactly. The times never change when the train can be
/// boarded, only what happens around it (<c>TrainTraffic</c>).
/// </summary>
public sealed record TrainConfig
{
    /// <summary>The zone the train stands in. NPCs whose start tile lies in it ride along: they are gone while it is.</summary>
    public required string Zone { get; init; }

    /// <summary>The zone people are set down in when the train needs the rails.</summary>
    public required string PlatformZone { get; init; }

    /// <summary>Seconds from coming into view until it stands with open doors (the last <see cref="DoorSeconds"/> of them).</summary>
    public required float ArriveSeconds { get; init; }

    /// <summary>Seconds from its departure until it is out of view (the first <see cref="DoorSeconds"/> close the doors).</summary>
    public required float LeaveSeconds { get; init; }

    /// <summary>Seconds the doors take to open or close.</summary>
    public required float DoorSeconds { get; init; }
}
