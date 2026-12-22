namespace Wdid.Presentation;

/// <summary>
/// Moments that only exist on the screen, so no Core event marks them. Raised by <see cref="GameRoot.Cue"/> for whoever
/// plays sounds; everything else (train arriving, doors, leaving) is an event on the bus.
/// </summary>
public enum UiCue
{
    /// <summary>The ending: the last train closes its doors with the player on board.</summary>
    LastTrainLeaves,

    /// <summary>The ending: "YOU WOKE UP" appears.</summary>
    WokeUp,

    /// <summary>The verdict's stamp hits the paper.</summary>
    Stamp,

    /// <summary>A "new best" appears.</summary>
    NewBest,
}
