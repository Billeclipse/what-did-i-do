namespace Wdid.Core.Simulation;

/// <summary>
/// Action type ids written to the action log. Norms in <c>norms.json</c> refer to these strings.
/// </summary>
public static class ActionTypes
{
    public const string Run = "run";
    public const string Jump = "jump";
    public const string OnFurniture = "on_furniture";
    public const string AgainstFlow = "against_flow";
    public const string EnterZone = "enter_zone";
    public const string InZone = "in_zone";
    public const string Linger = "linger";
    public const string TakeItem = "take_item";
    public const string GiveItem = "give_item";
    public const string Talk = "talk";
    public const string Bend = "bend";
    public const string Hide = "hide";
    public const string Unhide = "unhide";
    public const string Unlock = "unlock";
    public const string ShowTicket = "show_ticket";
    public const string DodgeFare = "dodge_fare";

    /// <summary>Used a prop with a queue without waiting (its <c>impatientAction</c> in the level file).</summary>
    public const string CutQueue = "cut_queue";

    /// <summary>Put a uniform on or took it off (recorded when the change completes; seen through the hiding spot).</summary>
    public const string ChangeClothes = "change_clothes";

    /// <summary>Entered a zone that is not a home zone of the role the player wears.</summary>
    public const string OutOfRoleZone = "out_of_role_zone";

    /// <summary>Left someone's request unserved until it ran out (property "target": who asked; they always notice).</summary>
    public const string IgnoreDuty = "ignore_duty";

    /// <summary>Served a request (never strange; recorded for the summary).</summary>
    public const string ServeDuty = "serve_duty";

    // World/system records (actor "world"), used by the level summary.
    public const string Anomaly = "anomaly";
    public const string AnomalyNoticed = "anomaly_noticed";
    public const string HostileEpisode = "hostile_episode";
    public const string DreamCollapse = "dream_collapse";

    /// <summary>The player ran until they could not run any more.</summary>
    public const string OutOfBreath = "out_of_breath";

    /// <summary>The dream gave a hint after a loss (property "cause"); the log is the memory of which were given.</summary>
    public const string Hint = "hint";
    public const string MiniGameWon = "minigame_won";
    public const string MiniGameLost = "minigame_lost";
    public const string MissionStep = "mission_step";
    public const string MissionComplete = "mission_complete";

    /// <summary>A stay in another layer began (property "layer"; "kickedOut" = thrown up by a collapse).</summary>
    public const string LayerStart = "layer_start";

    /// <summary>Someone the worn role serves asked for something (actor: the requester).</summary>
    public const string DutyRequest = "duty_request";
}
