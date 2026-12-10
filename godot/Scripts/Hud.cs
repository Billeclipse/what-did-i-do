using System.Globalization;
using System.Text;
using Godot;
using Wdid.Core.Events;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Heads-up display: mission step, the dream's layer, inventory, train timer, Dream Tension meter, the worn role's badge
/// (<see cref="RoleBadge"/>), hidden/hostile indicators and short toasts for events ("Someone saw you run"). Every text is
/// rebuilt only when the values behind it change and toasts use a fixed pool of labels, so an ordinary frame allocates
/// nothing.
/// </summary>
public partial class Hud : CanvasLayer
{
    private const double ToastSeconds = 3.5;
    private const int ToastPoolSize = 6;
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
    private VBoxContainer _toastBox = null!;
    private RoleBadge _badge = null!;
    private double _clock;
    private long _toastSerial;

    // Change detection keys for the cached texts.
    private int _missionKey = int.MinValue;
    private int _detailsKey = int.MinValue;
    private int _statusKey = int.MinValue;
    private int _tensionKey = int.MinValue;
    private int _layerKey = int.MinValue;

    /// <summary>Current mission line (read by the smoke test).</summary>
    public string MissionText => _mission.Text;

    /// <summary>Current layer line, e.g. "Layer 2/3 · The Dream Beneath" (read by the smoke test).</summary>
    public string LayerText => _layer.Text;

    /// <summary>The role badge (hidden while no role is worn).</summary>
    public RoleBadge Badge => _badge;

    public void Bind(World world, RoleReadout roles)
    {
        _world = world;
        Layer = 2;
        const int font = 16;
        _mission = MakeLabel(new Vector2(16, 12), font + 2);
        _details = MakeLabel(new Vector2(16, 40), font - 2);
        _tensionLabel = MakeLabel(new Vector2(-276, 12), font - 2, Control.LayoutPreset.TopRight);
        _tension = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(260, 18) };
        _tension.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _tension.Position = new Vector2(-276, 36);
        _tension.Size = new Vector2(260, 18);
        AddChild(_tension);
        _layer = MakeLabel(new Vector2(-276, 60), font - 2, Control.LayoutPreset.TopRight);
        _layer.Modulate = new Color(0.8f, 0.85f, 1f);
        _badge = new RoleBadge();
        _badge.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _badge.Position = new Vector2(-276, 88);
        AddChild(_badge);
        _badge.Bind(roles);
        _status = MakeLabel(new Vector2(-200, -70), font + 2, Control.LayoutPreset.CenterBottom);
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.Size = new Vector2(400, 30);
        _toastBox = new VBoxContainer();
        _toastBox.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _toastBox.Position = new Vector2(16, -200);
        _toastBox.Size = new Vector2(520, 180);
        _toastBox.Alignment = BoxContainer.AlignmentMode.End;
        AddChild(_toastBox);
        for (var i = 0; i < ToastPoolSize; i++)
        {
            var label = new Label { Visible = false };
            label.AddThemeFontSizeOverride("font_size", 15);
            label.AddThemeColorOverride("font_shadow_color", Colors.Black);
            _toastBox.AddChild(label);
            _toasts[i] = new Toast(label);
        }

        var help = MakeLabel(new Vector2(-740, -28), 12, Control.LayoutPreset.BottomRight);
        help.Text = "WASD move · Shift run · Space jump · E interact / serve / change (hidden at a uniform) · Q bend · H hide";
        help.Modulate = new Color(1, 1, 1, 0.6f);
    }

    /// <summary>Shows a toast for an event (deduplicated while the same text is still on screen).</summary>
    public void OnEvent(IWorldEvent e)
    {
        var text = e switch
        {
            AnomalyNoticed n => n.Heard ? "Someone heard something strange…" : n.Anomaly.NoticeText,
            MissionStepStarted s => "New goal: " + s.Text,
            MissionCompleted => "Mission complete!",
            DreamWon => "You reached the bottom of the dream.",
            LayerChanged { KickedOut: true } l => string.Create(CultureInfo.InvariantCulture, $"The dream throws you out — you wake one layer up, in layer {l.ToLayer}. The mission starts again."),
            LayerChanged l => string.Create(CultureInfo.InvariantCulture, $"Deeper: layer {l.ToLayer}. Everything is a little stranger — and it has heard about you."),
            HideRefused r => r.Reason,
            PlayerHidden => "You hide. Breathe… calm the dream down.",
            PlayerLeftHiding { Forced: true } => "You've been found!",
            PlayerAttacked => "A projection shoves you!",
            DreamTurnedHostile => "The dream turns hostile!",
            DreamCalmed => "The dream settles down.",
            DreamCollapsed => "The dream collapses… you wake at the last checkpoint.",
            MiniGameSucceeded => "Calmer. The town forgets a little.",
            MiniGameFailed => "Not quite — no harm done. Try again.",
            TrainDeparted => "The train left without you. Another one will come.",
            TrainArrived => "A train pulls in.",
            HintShown h => h.Text,
            RoleChanged { Witnesses.Count: 1 } => "Someone saw you change — they know (the eye).",
            RoleChanged { Witnesses.Count: > 1 } => "People saw you change — they know (the eyes).",
            DutyClosed { Served: false } d => "You left " + _world!.Context.Lookup.NameOf(d.NpcId) + " waiting.",
            PropUnlocked { Bent: true } => "The lock twists open like soft wax.",
            PropUnlocked => "Click. The cabinet opens.",
            _ => null,
        };
        if (text is not null) ShowToast(text);
    }

    /// <summary>Shows a message as a toast (deduplicated while the same text is still on screen).</summary>
    public void ShowToast(string text)
    {
        if (_lastToast.TryGetValue(text, out var at) && _clock - at < ToastSeconds) return;
        _lastToast[text] = _clock;

        // Reuse the oldest (or a free) label from the pool and move it to the bottom of the stack.
        var slot = _toasts[0];
        foreach (var toast in _toasts)
        {
            if (!toast.Label.Visible) { slot = toast; break; }
            if (toast.Serial < slot.Serial) slot = toast;
        }

        slot.Label.Text = text;
        slot.Label.Visible = true;
        slot.Born = _clock;
        slot.Serial = ++_toastSerial;
        _toastBox.MoveChild(slot.Label, -1);
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        foreach (var toast in _toasts)
        {
            if (!toast.Label.Visible) continue;
            var age = _clock - toast.Born;
            if (age >= ToastSeconds) toast.Label.Visible = false;
            else toast.Label.Modulate = new Color(1, 1, 1, (float)Math.Clamp((ToastSeconds - age) / 0.8, 0, 1));
        }

        if (_world is null) return;
        UpdateMission();
        UpdateLayer();
        UpdateDetails();
        UpdateTension();
        UpdateStatus();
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
    }

    private void UpdateLayer()
    {
        var key = _world!.State.Layer.Number;
        if (key == _layerKey) return;
        _layerKey = key;
        var count = _world.LayerCount;
        _layer.Text = count == 1 ? ""
            : string.Create(CultureInfo.InvariantCulture, $"Layer {key}/{count} · {_world.Context.Layer?.Name}");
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
        _tension.Modulate = new Color(0.4f + (0.6f * t), 1f - (0.7f * t), 0.5f - (0.3f * t));
        _tensionLabel.Text = "Dream Tension " + key.ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateStatus()
    {
        var state = _world!.State;
        var hostile = 0;
        foreach (var npc in state.Npcs)
            if (npc.Mood == NpcMood.Hostile) hostile++;
        var key = HashCode.Combine(state.Player.Hidden, state.Player.HidingSpotId, state.Dream.IsHostile, hostile);
        if (key == _statusKey) return;
        _statusKey = key;
        if (state.Player.Hidden)
        {
            _status.Text = "HIDDEN (" + _world.Context.Lookup.NameOf(state.Player.HidingSpotId ?? "") + ") — H to leave";
            _status.Modulate = new Color(0.6f, 0.85f, 1f);
            return;
        }

        _status.Text = !state.Dream.IsHostile ? "" : hostile > 0
            ? string.Create(CultureInfo.InvariantCulture, $"THE DREAM IS HOSTILE — break line of sight and hide (H)  ({hostile} chasing)")
            : "THE DREAM IS HOSTILE — break line of sight and hide (H)";
        _status.Modulate = new Color(1f, 0.35f, 0.3f);
    }

    private Label MakeLabel(Vector2 position, int size, Control.LayoutPreset? anchor = null)
    {
        var label = new Label();
        if (anchor is { } a) label.SetAnchorsPreset(a);
        label.Position = position;
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_shadow_color", Colors.Black);
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        AddChild(label);
        return label;
    }

    /// <summary>One pooled toast label.</summary>
    private sealed class Toast
    {
        public Toast(Label label) => Label = label;
        public Label Label { get; }
        public double Born { get; set; }
        public long Serial { get; set; }
    }
}
