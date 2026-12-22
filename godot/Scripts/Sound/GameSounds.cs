using Godot;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Decides which sound belongs to what happens in a run. The rule: sound never tells more than the picture. What the player
/// does or suffers is always heard; what somebody else does only while they are on the screen, so listening warns of nobody.
/// </summary>
public sealed class GameSounds
{
    private const float WalkStride = 1.25f, RunStride = 1.75f; // tiles between two steps
    private static readonly BedId[] Places = { BedId.Cafe, BedId.Night, BedId.Drone };
    private static readonly SongId[] Songs = { SongId.Cafe, SongId.Night, SongId.Deep };
    private readonly GameRoot _root;
    private readonly SoundBoard _board;
    private Vec2 _at;
    private float _walked;
    private bool _wasInTheAir;

    public GameSounds(GameRoot root, SoundBoard board)
    {
        (_root, _board) = (root, board);
        _at = root.World.State.Player.Position;
        root.Bus.Subscribe(OnEvent);
        root.Cue += OnCue;
        EnterLayer();
    }

    /// <summary>After every tick: the player's steps, from the way they really went.</summary>
    public void AfterTick()
    {
        var player = _root.World.State.Player;
        var way = Vec2.Distance(_at, player.Position);
        _at = player.Position;
        var landed = _wasInTheAir && !player.IsJumping;
        _wasInTheAir = player.IsJumping;
        if (player.Hidden || player.IsJumping || player.KnockbackRemaining > 0 || way > 1f) return; // way > 1: put somewhere, not walked
        _walked = way > 0f ? _walked + way : WalkStride * 0.6f; // the first step after standing comes soon
        if (!landed && _walked < (player.IsRunning ? RunStride : WalkStride)) return;
        _walked = 0f;
        _board.Play(Step(_root.World.Map.TileAt(player.Position).ZoneId, player.IsRunning || landed));
    }

    /// <summary>Every frame: what the beds and the music follow. Hostile is what the status panel shows.</summary>
    public void Update()
    {
        var dream = _root.World.State.Dream;
        var over = _root.World.DreamWon;
        _board.Tension = over ? 0f : dream.Tension / 100f;
        _board.Hostile = dream.IsHostile && !over;
        _board.Hushed = _root.Pause.IsOpen || dream.BlackoutRemaining > 0;
        if (!over) return;
        _board.Bed = _root.Ending.Playing && _root.Ending.Seconds < EndingView.RiseAt ? null : BedId.Title; // morning
        _board.Music.Current = _root.Ending.Playing || _board.Sounding(SoundId.WakingUp) > 0 ? null : SongId.Cafe; // waking up has its moment first
    }

    private void EnterLayer()
    {
        var layer = Math.Clamp(_root.World.State.Layer.Number, 1, Places.Length) - 1;
        (_board.Bed, _board.Music.Current) = (Places[layer], Songs[layer]);
    }

    private static SoundId Step(string? zone, bool running) => zone switch
    {
        "cafe" or "cafe_queue" or "train" => running ? SoundId.RunWood : SoundId.WalkWood,
        "park" => running ? SoundId.RunGrass : SoundId.WalkGrass,
        _ => running ? SoundId.RunStone : SoundId.WalkStone,
    };

    private void OnEvent(IWorldEvent e)
    {
        switch (e)
        {
            case AnomalyNoticed n when Sees(n.NpcId): _board.Play(SoundId.Noticed); break;
            case AlarmRaised a when Sees(a.NpcId) || Sees(a.WitnessId): _board.Play(SoundId.Alarm); break;
            case DutyRequested d when Sees(d.NpcId): _board.Play(SoundId.DutyBell); break;
            case DreamTurnedHostile: _board.Play(SoundId.TurnsHostile); break;
            case PlayerAttacked: _board.Play(SoundId.Hit); break;
            case DreamCollapsed: _board.Play(SoundId.Collapse); break;
            case PlayerHidden or PlayerLeftHiding: _board.Play(SoundId.Hide); break;
            case RoleChanged: _board.Play(SoundId.ChangeClothes); break;
            case HideRefused or UniformRefused or BendResisted: _board.Play(SoundId.Refused); break;
            case ItemTaken: _board.Play(SoundId.ItemTaken); break;
            case PropBent or PropUnlocked { Bent: true }: _board.Play(SoundId.Bend); break;
            case MissionStepCompleted: _board.Play(SoundId.StepDone); break;
            case MiniGameStarted: _board.Play(SoundId.GameStart); break;
            case MiniGameSucceeded: _board.Play(SoundId.GameWin); break;
            case MiniGameFailed: _board.Play(SoundId.GameFail); break;
            case TrainArriving when SeesTheRails(): _board.Play(SoundId.TrainArriving); break;
            case TrainDoorsMoved when SeesTheRails(): _board.Play(SoundId.TrainDoors); break;
            case TrainDeparted when SeesTheRails(): _board.Play(SoundId.TrainLeaving); break;
            case SetDown { ActorId: ActorIds.Player }: _board.Play(SoundId.SetDown); break;
            case LayerChanged:
                _board.Play(SoundId.LayerChange);
                _at = _root.World.State.Player.Position;
                EnterLayer();
                break;
        }
    }

    private void OnCue(UiCue cue)
    {
        if (cue == UiCue.LastTrainLeaves) _board.Play(SoundId.TrainDoors);
        _board.Play(cue switch
        {
            UiCue.LastTrainLeaves => SoundId.TrainLeaving,
            UiCue.WokeUp => SoundId.WakingUp,
            UiCue.Stamp => SoundId.Stamp,
            _ => SoundId.NewBest,
        });
    }

    /// <summary>Whether this Projection is on the screen, and the screen is not black.</summary>
    public bool Sees(string npcId)
    {
        var npc = _root.World.State.Npcs.Find(n => n.Id == npcId);
        return npc is not null && OnScreen(new Rect2(_root.Actors.PixelPosition(npcId, npc.Position), Vector2.Zero));
    }

    private bool SeesTheRails() => _root.Train.Exists && OnScreen(_root.Train.Zone);

    private bool OnScreen(Rect2 place) =>
        _root.World.State.Dream.BlackoutRemaining <= 0
        && _root.GetViewport().GetVisibleRect().Intersects(_root.GetViewport().GetCanvasTransform() * place, includeBorders: true);
}
