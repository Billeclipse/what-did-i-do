namespace Wdid.Core.Systems;

/// <summary>What the train is doing, worked out from the departure clock (<see cref="TrainTraffic.Of"/>), so no state can disagree with it.</summary>
public enum TrainPhase
{
    /// <summary>Out of view: the rails are empty.</summary>
    Away,

    /// <summary>Rolling in and opening its doors: the rails are closed to everyone.</summary>
    Arriving,

    /// <summary>At the platform with open doors: it can be boarded, and its passengers are in the world.</summary>
    Standing,

    /// <summary>Closing its doors and pulling away: the rails are closed to everyone.</summary>
    Leaving,
}
