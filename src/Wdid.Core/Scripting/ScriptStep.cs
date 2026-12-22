namespace Wdid.Core.Scripting;

/// <summary>
/// One line of a command script: either an action (<see cref="Do"/>) or a wait (<see cref="Wait"/>).
/// Scripts drive SimRunner, tests and the Godot smoke test with the exact same commands a player would send.
/// </summary>
public sealed record ScriptStep
{
    /// <summary>
    /// Action: move (dx, dy), stop, run (on), moveTo (x, y, run), moveToNpc (value = NPC id, run), interact, take, jump, bend, hide (toggle), enterHiding / leaveHiding (only if needed), descend (go one layer deeper once the mission is complete),
    /// changeRole (hidden at a uniform spot: put the uniform on, or take it off), autoMiniGames (mode = win | lose | off),
    /// autoDuties (mode = serve | off: serve every request of the worn role — walk over, E, walk back — pausing the script
    /// meanwhile), note (text, printed only).
    /// </summary>
    public string? Do { get; init; }

    /// <summary>
    /// Wait condition: seconds, arrived, hidden, notHidden, step (value = step id), missionComplete, layer (count = 1-based layer number),
    /// anyHostile, noHostile, allFriendly, miniGameActive, noMiniGame, miniGamesWon (count), tensionBelow (amount), collapsed (count, default 1: the dream collapsed at least that often), trainPresent, npcAt (value = NPC id, x, y; amount = seconds they must still stay there), unseen (no townsperson sees the player), unwatched (no townsperson's view covers the player's spot, even hidden — what
    /// decides who sees a change of clothes; amount = seconds to look ahead along where walking people are heading), nearNpc (value = NPC id, amount = distance, default 1.3), role (value = role id worn, or "none").
    /// </summary>
    public string? Wait { get; init; }

    public float Seconds { get; init; }
    public float Timeout { get; init; } = 120;

    /// <summary>
    /// A wait that may legitimately not happen on some seeds (e.g. a hide that a chase can pre-empt). Timing out on it is
    /// logged as skipped and does not fail the run; any other timeout does.
    /// </summary>
    public bool Optional { get; init; }

    /// <summary>
    /// A wait condition (any of <see cref="Wait"/>'s, with this step's parameters): when it already holds, the step is
    /// skipped. Lets a script retry something that a chase may knock off course — e.g. the hand-over, repeated with
    /// <c>"unless": "missionComplete"</c> — without the extra attempts acting once it has worked.
    /// </summary>
    public string? Unless { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public float Dx { get; init; }
    public float Dy { get; init; }
    public bool Run { get; init; }
    public bool On { get; init; }
    public string? Mode { get; init; }
    public string? Value { get; init; }
    public float Amount { get; init; }
    public int Count { get; init; }
    public string? Text { get; init; }

    /// <summary>Short description for logs.</summary>
    public string Describe() => Do is not null
        ? $"do {Do}{(Text is null ? "" : $" \"{Text}\"")}"
        : $"wait {Wait}{(Value is null ? "" : $" {Value}")}{(Seconds > 0 ? $" {Seconds}s" : "")}{(Optional ? " (optional)" : "")}{(Unless is null ? "" : $" unless {Unless}")}";
}
