using Godot;
using Wdid.Core.Events;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Heads-up display: mission step, inventory, train timer, Dream Tension meter, hidden/hostile indicators and
/// short toasts for events ("Someone saw you run").
/// </summary>
public partial class Hud : CanvasLayer
{
    private const double ToastSeconds = 3.5;
    private readonly List<(Label Label, double Born)> _toasts = new();
    private readonly Dictionary<string, double> _lastToast = new();
    private World? _world;
    private Label _mission = null!;
    private Label _details = null!;
    private Label _status = null!;
    private Label _tensionLabel = null!;
    private ProgressBar _tension = null!;
    private VBoxContainer _toastBox = null!;
    private double _clock;

    /// <summary>Current mission line (read by the smoke test).</summary>
    public string MissionText => _mission.Text;

    public void Bind(World world)
    {
        _world = world;
        Layer = 2;
        var font = 16;
        _mission = MakeLabel(new Vector2(16, 12), font + 2);
        _details = MakeLabel(new Vector2(16, 40), font - 2);
        _tensionLabel = MakeLabel(new Vector2(-276, 12), font - 2, rightAnchor: true);
        _tensionLabel.Text = "Dream Tension";
        _tension = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(260, 18) };
        _tension.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _tension.Position = new Vector2(-276, 36);
        _tension.Size = new Vector2(260, 18);
        AddChild(_tension);
        _status = MakeLabel(new Vector2(-200, -70), font + 2, bottomCenter: true);
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.Size = new Vector2(400, 30);
        _toastBox = new VBoxContainer();
        _toastBox.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _toastBox.Position = new Vector2(16, -200);
        _toastBox.Size = new Vector2(520, 180);
        _toastBox.Alignment = BoxContainer.AlignmentMode.End;
        AddChild(_toastBox);
        var help = MakeLabel(new Vector2(-470, -28), 12, bottomRight: true);
        help.Text = "WASD move · Shift run · Space jump · E interact · Q bend · H hide";
        help.Modulate = new Color(1, 1, 1, 0.6f);
    }

    /// <summary>Shows a toast for an event (deduplicated for a moment).</summary>
    public void OnEvent(IWorldEvent e)
    {
        var text = e switch
        {
            AnomalyNoticed n => n.Heard ? "Someone heard something strange…" : n.Anomaly.NoticeText,
            MissionStepStarted s => $"New goal: {s.Text}",
            MissionCompleted => "Mission complete!",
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
            _ => null,
        };
        if (text is null) return;
        if (_lastToast.TryGetValue(text, out var at) && _clock - at < ToastSeconds) return;
        _lastToast[text] = _clock;
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", 15);
        label.AddThemeColorOverride("font_shadow_color", Colors.Black);
        _toastBox.AddChild(label);
        _toasts.Add((label, _clock));
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        foreach (var (label, born) in _toasts.ToArray())
        {
            var age = _clock - born;
            label.Modulate = new Color(1, 1, 1, (float)Math.Clamp((ToastSeconds - age) / 0.8, 0, 1));
            if (age < ToastSeconds) continue;
            label.QueueFree();
            _toasts.Remove((label, born));
        }

        if (_world is null) return;
        var state = _world.State;
        var steps = _world.Config.Mission.Steps;
        _mission.Text = state.Mission.Completed
            ? $"{_world.Config.Mission.Name} — complete"
            : $"{_world.Config.Mission.Name} · {state.Mission.StepIndex + 1}/{steps.Count}: {_world.Context.CurrentStep.Text}";
        var details = state.Player.Inventory.Count > 0 ? $"Carrying: {string.Join(", ", state.Player.Inventory.Select(_world.Context.Lookup.NameOf))}" : "";
        if (_world.Context.CurrentStep.Objective.Type == "catch_train" && !state.Mission.Completed && state.Mission.TrainTimer >= 0)
            details += (details.Length > 0 ? "\n" : "") + (state.Mission.TrainPresent
                ? $"Train departs in {state.Mission.TrainTimer:0} s"
                : $"Next train in {state.Mission.TrainTimer:0} s");
        _details.Text = details;

        _tension.Value = state.Dream.Tension;
        var tension = state.Dream.Tension / 100f;
        _tension.Modulate = new Color(0.4f + (0.6f * tension), 1f - (0.7f * tension), 0.5f - (0.3f * tension));
        _tensionLabel.Text = $"Dream Tension {state.Dream.Tension:0}";

        _status.Text = state.Player.Hidden
            ? $"HIDDEN ({_world.Context.Lookup.NameOf(state.Player.HidingSpotId ?? "")}) — H to leave"
            : state.Dream.IsHostile ? "THE DREAM IS HOSTILE — break line of sight and hide (H)" : "";
        _status.Modulate = state.Player.Hidden ? new Color(0.6f, 0.85f, 1f) : new Color(1f, 0.35f, 0.3f);
        var hostile = state.Npcs.Count(n => n.Mood == NpcMood.Hostile);
        if (!state.Player.Hidden && hostile > 0) _status.Text += $"  ({hostile} chasing)";
    }

    private Label MakeLabel(Vector2 position, int size, bool rightAnchor = false, bool bottomCenter = false, bool bottomRight = false)
    {
        var label = new Label();
        if (rightAnchor) label.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        if (bottomCenter) label.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        if (bottomRight) label.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        label.Position = position;
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_shadow_color", Colors.Black);
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        AddChild(label);
        return label;
    }
}
