using System.Globalization;
using System.Text;
using Godot;
using Wdid.Core.Events;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Presentation;

/// <summary>
/// Heads-up display in the Pixel UI skin (<see cref="UiSkin"/>): top left the mission step with inventory, train timer
/// and queue; bottom right the Dream Tension meter, the breath left for sprinting and the dream's layer (kept off the top edge, where the train runs);
/// the worn role's badge (<see cref="RoleBadge"/>), hidden/hostile status, and up to three toasts for events ("Someone
/// saw you run") in a framed panel at the bottom left — older ones dimmer — that moves up under the mission panel while
/// the player is under it. Every text is rebuilt only when the values behind it change and toasts use a fixed pool of
/// labels, so an ordinary frame allocates nothing.
/// </summary>
public partial class Hud : CanvasLayer
{
    private const double ToastSeconds = 3.5;

    /// <summary>The cabinet's refusal is news worth reading: newer toasts neither replace nor dim it for this long.</summary>
    private const double KeptSeconds = 3;
    private const string NothingFinishes = "\nThe dream lets nothing finish while it hunts you.";
    private const int ToastPoolSize = 3;
    private const float Margin = 16f;
    private const float HelpHeight = 34f;
    private const float ToastWidth = 440f;
    private readonly Toast[] _toasts = new Toast[ToastPoolSize];
    private readonly Dictionary<string, double> _lastToast = new();
    private readonly StringBuilder _builder = new();
    private World? _world;
    private Label _mission = null!;
    private Label _details = null!;
    private Label _status = null!;
    private Label _tensionLabel = null!;
    private Label _layer = null!;
    private ProgressBar _tension = null!;
    private StyleBoxTexture _tensionFill = null!;
    private Label _breathLabel = null!;
    private ProgressBar _breath = null!;
    private StyleBoxTexture _breathFill = null!;
    private PanelContainer _missionPanel = null!;
    private PanelContainer _dreamPanel = null!;
    private PanelContainer _statusPanel = null!;
    private PanelContainer _toastPanel = null!;
    private VBoxContainer _toastBox = null!;
    private RoleBadge _badge = null!;
    private ActorsView? _actors;
    private AwarenessView _awareness = null!;
    private int _statusPlace;
    private bool _toastsUp;
    private double _clock;
    private long _toastSerial;

    // Change detection keys for the cached texts.
    private int _missionKey = int.MinValue;
    private int _detailsKey = int.MinValue;
    private int _statusKey = int.MinValue;
    private int _tensionKey = int.MinValue;
    private int _layerKey = int.MinValue;
    private int _breathKey = int.MinValue;

    /// <summary>Current mission line (read by the smoke test).</summary>
    public string MissionText => _mission.Text;

    /// <summary>Current layer line, e.g. "Layer 2/3 · The Dream Beneath" (read by the smoke test).</summary>
    public string LayerText => _layer.Text;

    /// <summary>The status line: hidden, or hostile and what that means (read by the smoke test).</summary>
    public string StatusText => _status.Text;

    /// <summary>The arrow at the screen edge towards the goal.</summary>
    public EdgeMarker Marker { get; private set; } = null!;

    /// <summary>Whether the status panel lies on a marked hiding place right now (read by the smoke test: never).</summary>
    public bool StatusCoversASpot => _statusPanel.Visible && CoversASpot(_statusPanel.GetRect());

    /// <summary>What the breath bar shows, 0..100 (read by the smoke test).</summary>
    public double BreathShown => _breath.Value;

    /// <summary>The role badge (hidden while no role is worn).</summary>
    public RoleBadge Badge => _badge;

    /// <summary>True while the toasts sit under the mission panel because the player is under their usual corner.</summary>
    public bool ToastsMovedUp => _toastsUp;

    /// <summary>How many toasts are on screen.</summary>
    public int ToastsShown
    {
        get
        {
            var n = 0;
            foreach (var toast in _toasts) if (toast.Label.Visible) n++;
            return n;
        }
    }

    /// <summary>Whether a toast with this text is on screen (read by the smoke test).</summary>
    public bool ShowsToast(string text)
    {
        foreach (var toast in _toasts) if (toast.Label.Visible && toast.Label.Text == text) return true;
        return false;
    }

    public void Bind(World world, RoleReadout roles, ActorsView actors, AwarenessView awareness)
    {
        _world = world;
        _actors = actors;
        _awareness = awareness;
        Layer = 2;
        (_missionPanel, var missionStack) = UiSkin.Framed();
        AddChild(_missionPanel);
        _mission = UiSkin.Label(17);
        _details = UiSkin.Label(14);
        _details.AddThemeColorOverride("font_color", UiSkin.Muted);
        missionStack.AddChild(_mission);
        missionStack.AddChild(_details);

        (_dreamPanel, var dreamStack) = UiSkin.Framed(4);
        AddChild(_dreamPanel);
        PinDream();
        _tensionLabel = UiSkin.Label(16, pixel: true);
        (_tension, _tensionFill) = Bar(14);
        _breathLabel = UiSkin.Label(12, pixel: true);
        (_breath, _breathFill) = Bar(8);
        _layer = UiSkin.Label(14);
        _layer.AddThemeColorOverride("font_color", UiSkin.Muted);
        dreamStack.AddChild(_tensionLabel);
        dreamStack.AddChild(_tension);
        dreamStack.AddChild(_breathLabel);
        dreamStack.AddChild(_breath);
        _breathLabel.Visible = _breath.Visible = world.Config.Balance.Pressure.SprintSeconds > 0;
        dreamStack.AddChild(_layer);

        _badge = new RoleBadge();
        AddChild(_badge);
        _badge.Bind(roles, world, actors);

        (_statusPanel, var statusStack) = UiSkin.Framed();
        _statusPanel.Visible = false; // pinned when it first shows
        AddChild(_statusPanel);
        _status = UiSkin.Label(17);
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        statusStack.AddChild(_status);

        (_toastPanel, _toastBox) = UiSkin.Framed();
        _toastPanel.Visible = false;
        AddChild(_toastPanel);
        for (var i = 0; i < ToastPoolSize; i++)
        {
            var label = UiSkin.Label(14);
            label.Visible = false;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(ToastWidth - 20, 0);
            _toastBox.AddChild(label);
            _toasts[i] = new Toast(label);
        }

        var help = UiSkin.Label(12);
        help.Text = "WASD move · Shift run · E interact · Q bend · H hide · Esc pause";
        help.Modulate = new Color(1, 1, 1, 0.6f);
        AddChild(help);
        Pin(help, 1, 1, -Margin, -8);
        Marker = new EdgeMarker();
        AddChild(Marker);
        Marker.Bind(world, awareness, _missionPanel, _dreamPanel, _badge, _toastPanel, _statusPanel);
    }

    private static (ProgressBar Bar, StyleBoxTexture Fill) Bar(float height)
    {
        var fill = (StyleBoxTexture)UiSkin.Fill.Duplicate();
        var bar = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(240, height) };
        bar.AddThemeStyleboxOverride("background", UiSkin.Inlay);
        bar.AddThemeStyleboxOverride("fill", fill);
        return (bar, fill);
    }

    /// <summary>
    /// Pins a control at an anchor point (0, 0.5 or 1 per axis) so it grows away from it — both ways when centred — to fit
    /// its content. Called again after the content changed, so it also shrinks back.
    /// </summary>
    private static void Pin(Control control, float ax, float ay, float x, float y)
    {
        control.AnchorLeft = control.AnchorRight = ax;
        control.AnchorTop = control.AnchorBottom = ay;
        control.GrowHorizontal = Grow(ax);
        control.GrowVertical = Grow(ay);
        control.OffsetLeft = control.OffsetRight = x;
        control.OffsetTop = control.OffsetBottom = y;
    }

    private static Control.GrowDirection Grow(float anchor) =>
        anchor >= 1 ? Control.GrowDirection.Begin : anchor > 0 ? Control.GrowDirection.Both : Control.GrowDirection.End;

    private void PinDream() => Pin(_dreamPanel, 1, 1, -Margin, -HelpHeight);

    /// <summary>
    /// The status line sits centred just above the higher of the dream panel and the toasts, never on either. When a marked
    /// hiding place is under it, it moves to the first free of the other places and stays there while that one is free.
    /// </summary>
    private void PinStatus()
    {
        for (var i = 0; i < StatusPlaces && CoversASpot(StatusRect(_statusPlace)); i++) _statusPlace = (_statusPlace + 1) % StatusPlaces;
        var at = StatusRect(_statusPlace).Position;
        Pin(_statusPanel, 0, 0, at.X, at.Y);
    }

    private const int StatusPlaces = 4;

    /// <summary>Bottom centre, top right, right, left: far enough apart that one hiding place never blocks two of them.</summary>
    private Rect2 StatusRect(int place)
    {
        var view = GetViewport().GetVisibleRect().Size;
        var size = _statusPanel.GetCombinedMinimumSize();
        var top = _dreamPanel.Position.Y;
        if (_toastPanel.Visible && !_toastsUp) top = MathF.Min(top, _toastPanel.Position.Y);
        var at = place switch
        {
            0 => new Vector2((view.X - size.X) / 2, top - size.Y - 6),
            1 => new Vector2(view.X - size.X - Margin, Margin),
            2 => new Vector2(view.X - size.X - Margin, view.Y * 0.36f),
            _ => new Vector2(Margin, view.Y * 0.36f),
        };
        return new Rect2(at.Round(), size);
    }

    private bool CoversASpot(Rect2 rect)
    {
        var toScreen = GetViewport().GetCanvasTransform();
        for (var i = 0; i < _awareness.SpotsMarked; i++)
            if (rect.Intersects(toScreen * SpotMark(_awareness.MarkedSpot(i)))) return true;
        return false;
    }

    /// <summary>The ring and the arrow above it that mark a hiding place, in world pixels.</summary>
    private static Rect2 SpotMark(Vector2 at) => new(at - new Vector2(28f, 46f), new Vector2(56f, 74f));

    /// <summary>Shows a toast for an event (deduplicated while the same text is still on screen).</summary>
    public void OnEvent(IWorldEvent e)
    {
        var text = e switch
        {
            AnomalyNoticed n => n.Heard ? "Someone heard something strange…" : n.Anomaly.NoticeText,
            MissionStepStarted s => "New goal: " + s.Text,
            MissionCompleted => "Mission complete!",
            DreamWon => "You reached the bottom of the dream.",
            LayerChanged { KickedOut: true, ToLayer: 1, FromLayer: 1 } => "The dream collapses again — the whole layer starts over.",
            LayerChanged { KickedOut: true } l => string.Create(CultureInfo.InvariantCulture, $"The dream throws you out — you wake one layer up, in layer {l.ToLayer}. The mission starts again."),
            LayerChanged l => string.Create(CultureInfo.InvariantCulture, $"Deeper: layer {l.ToLayer}. Everything is a little stranger — and it has heard about you."),
            HideRefused r => r.Reason,
            PlayerHidden => "You hide. Breathe… calm the dream down.",
            PlayerLeftHiding { Forced: true } => "You've been found!",
            PlayerAttacked => "A projection shoves you!",
            DreamTurnedHostile => "The dream turns hostile!",
            DreamCalmed => "The dream settles down.",
            DreamCollapsed => "The dream collapses… everyone is back where this goal began.",
            MiniGameSucceeded => "Calmer. The town forgets a little.",
            MiniGameFailed => "Not quite — no harm done. Try again.",
            TrainDeparted => "The train left without you. Another one will come.",
            TrainArriving or TrainArrived => "A train pulls in.",
            SetDown { ActorId: ActorIds.Player } => TrainTraffic.Of(_world!.Config.Mission.Train, _world.State.Mission).Phase == TrainPhase.Leaving
                ? "The doors close — you step back onto the platform."
                : "A train is coming — you step back from the rails.",
            HintShown h => h.Text,
            UniformRefused u => u.Reason,
            BendResisted => "It shudders, groans… and holds. It will not bend.",
            RoleChanged { Witnesses.Count: 1 } => "Someone saw you change — they know (the eye).",
            RoleChanged { Witnesses.Count: > 1 } => "People saw you change — they know (the eyes).",
            DutyClosed { Served: false } d => "You left " + _world!.Context.Lookup.NameOf(d.NpcId) + " waiting.",
            PropUnlocked { Bent: true } => "The lock twists open like soft wax.",
            PropUnlocked => "Click. The cabinet opens.",
            _ => null,
        };
        if (text is not null) ShowToast(text, e is BendResisted ? KeptSeconds : 0);
    }

    /// <summary>Shows a message as a toast (deduplicated while the same text is still on screen).</summary>
    public void ShowToast(string text, double keptSeconds = 0)
    {
        if (_lastToast.TryGetValue(text, out var at) && _clock - at < ToastSeconds) return;
        _lastToast[text] = _clock;

        // Reuse the oldest (or a free) label from the pool and move it to the bottom of the stack.
        var slot = _toasts[0];
        foreach (var toast in _toasts)
        {
            if (!toast.Label.Visible) { slot = toast; break; }
            var (kept, slotKept) = (toast.KeptUntil > _clock, slot.KeptUntil > _clock);
            if (kept == slotKept ? toast.Serial < slot.Serial : slotKept) slot = toast;
        }

        slot.Label.Text = text;
        slot.Label.Visible = true;
        slot.Born = _clock;
        slot.KeptUntil = _clock + keptSeconds;
        slot.Serial = ++_toastSerial;
        _toastBox.MoveChild(slot.Label, -1);
        _toastPanel.Visible = true;
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        UpdateToasts();
        if (_world is null) return;
        UpdateMission();
        UpdateLayer();
        UpdateDetails();
        UpdateTension();
        UpdateBreath();
        UpdateStatus();
    }

    /// <summary>Ages the toasts (the newest brightest, each older one dimmer) and keeps their panel off the player.</summary>
    private void UpdateToasts()
    {
        var shown = 0;
        foreach (var toast in _toasts)
        {
            if (!toast.Label.Visible) continue;
            var age = _clock - toast.Born;
            if (age >= ToastSeconds)
            {
                toast.Label.Visible = false;
                continue;
            }

            var newer = 0;
            foreach (var other in _toasts)
                if (other.Label.Visible && other.Serial > toast.Serial && toast.KeptUntil <= _clock) newer++;
            var fade = (float)Math.Clamp((ToastSeconds - age) / 0.8, 0, 1) * (1f - (0.28f * newer));
            toast.Label.Modulate = new Color(1, 1, 1, fade);
            shown++;
        }

        _toastPanel.Visible = shown > 0;
        if (shown == 0) return;
        var view = GetViewport().GetVisibleRect().Size;
        var corner = new Rect2(new Vector2(Margin, view.Y - HelpHeight - _toastPanel.Size.Y), _toastPanel.Size);
        if (_actors is not null && _world is not null)
        {
            var player = GetViewport().GetCanvasTransform() * _actors.PixelPosition(ActorIds.Player, _world.State.Player.Position);
            _toastsUp = corner.Intersects(new Rect2(player + RoleBadge.ActorReach.Position, RoleBadge.ActorReach.Size));
        }

        // Re-pinned every frame, so the panel also shrinks when a toast goes.
        if (_toastsUp) Pin(_toastPanel, 0, 0, Margin, _missionPanel.Position.Y + _missionPanel.Size.Y + 8);
        else Pin(_toastPanel, 0, 1, Margin, -HelpHeight);
    }

    private void UpdateMission()
    {
        var m = _world!.State.Mission;
        var key = m.Completed ? -1 - _world.State.Layer.Number : m.StepIndex + (_world.State.Layer.Number * 1000);
        if (key == _missionKey) return;
        _missionKey = key;
        var mission = _world.Config.Mission;
        _mission.Text = m.Completed
            ? mission.Name + " — complete"
            : string.Create(CultureInfo.InvariantCulture, $"{mission.Name} · {m.StepIndex + 1}/{mission.Steps.Count}: {_world.Context.CurrentStep.Text}");
        Pin(_missionPanel, 0, 0, Margin, Margin);
    }

    private void UpdateLayer()
    {
        var key = _world!.State.Layer.Number;
        if (key == _layerKey) return;
        _layerKey = key;
        var count = _world.LayerCount;
        _layer.Text = count == 1 ? ""
            : string.Create(CultureInfo.InvariantCulture, $"Layer {key}/{count} · {_world.Context.Layer?.Name}");
        _layer.Visible = count > 1;
        PinDream();
    }

    private void UpdateDetails()
    {
        var state = _world!.State;
        var inventory = state.Player.Inventory;
        var showTrain = _world.Context.CurrentStep.Objective.Type == Wdid.Core.Missions.CatchTrainObjective.TypeId && !state.Mission.Completed && state.Mission.TrainTimer >= 0;
        var seconds = showTrain ? (int)MathF.Round(state.Mission.TrainTimer) : -1;
        var queueLeft = QueueSecondsLeft(state);
        var key = HashCode.Combine(inventory.Count, inventory.Count > 0 ? inventory[^1] : null, showTrain, state.Mission.TrainPresent, seconds, queueLeft);
        if (key == _detailsKey) return;
        _detailsKey = key;
        _builder.Clear();
        for (var i = 0; i < inventory.Count; i++)
            _builder.Append(i == 0 ? "Carrying: " : ", ").Append(_world.Context.Lookup.NameOf(inventory[i]));
        if (showTrain)
        {
            if (_builder.Length > 0) _builder.Append('\n');
            _builder.Append(state.Mission.TrainPresent ? "Train departs in " : "Next train in ")
                .Append(seconds.ToString(CultureInfo.InvariantCulture)).Append(" s");
        }

        if (queueLeft >= 0)
        {
            if (_builder.Length > 0) _builder.Append('\n');
            _builder.Append(queueLeft > 0 ? "Waiting your turn… " + queueLeft.ToString(CultureInfo.InvariantCulture) + " s" : "Your turn — order now (E)");
        }

        _details.Text = _builder.ToString();
        _details.Visible = _builder.Length > 0;
        Pin(_missionPanel, 0, 0, Margin, Margin);
    }

    /// <summary>Whole seconds the player still has to wait in a queue zone they are standing in (0 = their turn), or -1.</summary>
    private int QueueSecondsLeft(Wdid.Core.State.WorldState state)
    {
        var props = _world!.Config.Level.Props;
        for (var i = 0; i < props.Count; i++)
        {
            var prop = props[i];
            if (prop.QueueZone is null || prop.QueueZone != state.Player.ZoneId) continue;
            return (int)MathF.Ceiling(MathF.Max(0, prop.QueueSeconds - state.Player.ZoneSeconds));
        }

        return -1;
    }

    private void UpdateTension()
    {
        var tension = _world!.State.Dream.Tension;
        var key = (int)MathF.Round(tension);
        if (key == _tensionKey) return;
        _tensionKey = key;
        _tension.Value = tension;
        var t = tension / 100f;
        _tensionFill.ModulateColor = new Color(0.4f + (0.6f * t), 1f - (0.7f * t), 0.5f - (0.3f * t));
        _tensionLabel.Text = "DREAM TENSION " + key.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The bar drains while sprinting and turns orange while winded (no sprint, no jump until it is full).</summary>
    private void UpdateBreath()
    {
        var player = _world!.State.Player;
        var left = (int)MathF.Round((1f - player.SprintSpent) * 100f);
        var key = player.Winded ? -1 - left : left;
        if (key == _breathKey) return;
        _breathKey = key;
        _breath.Value = left;
        _breathFill.ModulateColor = player.Winded ? new Color(1f, 0.5f, 0.25f) : new Color(0.45f, 0.8f, 1f);
        _breathLabel.Text = player.Winded ? "OUT OF BREATH" : "BREATH";
    }

    private void UpdateStatus()
    {
        var state = _world!.State;
        var hostile = 0;
        foreach (var npc in state.Npcs)
            if (npc.Mood == NpcMood.Hostile) hostile++;
        var key = HashCode.Combine(state.Player.Hidden, state.Player.HidingSpotId, state.Dream.IsHostile, hostile);
        _badge.Bottom = _dreamPanel.Position.Y - 8f;
        if (_statusPanel.Visible) PinStatus(); // follows the toasts as they come and go
        if (key == _statusKey) return;
        _statusKey = key;
        if (!_statusPanel.Visible) _statusPlace = 0;
        _statusPanel.Visible = state.Player.Hidden || state.Dream.IsHostile;
        if (state.Player.Hidden)
        {
            _status.Text = "HIDDEN (" + _world.Context.Lookup.NameOf(state.Player.HidingSpotId ?? "") + ") — H to leave" + (MissionSystem.IsBlocked(_world.Context) ? NothingFinishes : "");
            _status.Modulate = new Color(0.6f, 0.85f, 1f);
            PinStatus();
            return;
        }

        _status.Text = !state.Dream.IsHostile ? "" : (hostile > 0
            ? string.Create(CultureInfo.InvariantCulture, $"THE DREAM IS HOSTILE  ({hostile} chasing)")
            : "THE DREAM IS HOSTILE") + (MissionSystem.IsBlocked(_world.Context) ? NothingFinishes : "");
        _status.Modulate = new Color(1f, 0.35f, 0.3f);
        PinStatus();
    }

    /// <summary>One pooled toast label.</summary>
    private sealed class Toast
    {
        public Toast(Label label) => Label = label;
        public Label Label { get; }
        public double Born { get; set; }
        public double KeptUntil { get; set; }
        public long Serial { get; set; }
    }
}
