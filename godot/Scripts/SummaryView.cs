using System.Globalization;
using Godot;
using Wdid.Core.Config;
using Wdid.Core.Layers;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// The screen after a layer, and the larger one after the whole dream. What a player remembers comes first and big: the
/// verdict as a stamp (<see cref="StampView"/>), then — once the dream is won — a title for how they played, a card per
/// layer and the next goal. The numbers behind it all wait behind the N key. Appears piece by piece in under two seconds
/// and never holds up a key.
/// </summary>
public partial class SummaryView : CanvasLayer
{
    private const float StampAt = 0.25f, RestAt = 0.6f, StepSeconds = 0.25f, FadeSeconds = 0.2f;
    private const float Width = 700f;

    /// <summary>The numbers of more stays than this do not fit on the screen.</summary>
    private const int MostStays = 5;
    private static readonly Color Gold = new(1f, 0.88f, 0.6f);
    private readonly List<Control> _steps = new();
    private PanelContainer _panel = null!;
    private VBoxContainer _stack = null!;
    private StampView? _stamp;
    private Control? _front;
    private Label? _numbers;
    private float _age;
    private bool _stamped;
    private bool _bestShown;
    private float _bestAt;

    /// <summary>Told when the stamp lands and when a "new best" appears.</summary>
    public Action<UiCue> Cue { get; set; } = _ => { };

    /// <summary>The summary currently shown, if any.</summary>
    public LevelSummary? Summary { get; private set; }

    public bool Showing => _panel.Visible;

    /// <summary>True while the numbers are shown in place of the cards.</summary>
    public bool ShowsNumbers => _numbers is { Visible: true };

    /// <summary>The word on the stamp.</summary>
    public string Stamp => _stamp?.Word ?? "";

    /// <summary>All text on the panel, the numbers included (read by the smoke test).</summary>
    public string Text { get; private set; } = "";

    /// <summary>How many layer cards are shown.</summary>
    public int Cards { get; private set; }

    public override void _Ready()
    {
        Layer = 4;
        _panel = new PanelContainer { Visible = false };
        var frame = (StyleBoxTexture)UiSkin.Panel.Duplicate();
        frame.ContentMarginLeft = frame.ContentMarginRight = 28;
        frame.ContentMarginTop = frame.ContentMarginBottom = 20;
        _panel.AddThemeStyleboxOverride("panel", frame);
        AddChild(_panel);
        _stack = new VBoxContainer();
        _stack.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(_stack);
        // Centred, sized to its content: pinned to the screen centre, growing both ways.
        _panel.AnchorLeft = _panel.AnchorRight = _panel.AnchorTop = _panel.AnchorBottom = 0.5f;
        _panel.GrowHorizontal = _panel.GrowVertical = Control.GrowDirection.Both;
    }

    public void Show(RunResult r)
    {
        Clear();
        Summary = r.Stay.Summary;
        var verdict = r.Won ? r.Overall : r.Stay.Verdict;
        var time = RunWords.Clock(r.Won ? r.TotalSeconds : r.Stay.Seconds);

        Add(_stack, Centred(14, UiSkin.Muted, pixel: true), r.Won ? $"{r.MissionName} — the dream is over" : $"{r.MissionName} — layer {r.Stay.Layer} of {r.LayerCount}");
        if (verdict is not null)
        {
            _stamp = new StampView { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            _stamp.Set(verdict.Tier.Id, InkOf(r, verdict.Tier.Id), r.Won ? 60 : 38);
            _stack.AddChild(_stamp);
            Step(Add(_stack, Centred(18, Gold), r.Won ? $"“{verdict.Tier.Title}.” It took you {time}." : $"“{verdict.Tier.Title}.” {verdict.Tier.Text}"));
        }

        if (r.Won && Best(r.NewOverall) is { } best)
        {
            Step(Add(_stack, Centred(14, r.NewOverall.Any ? Palette.PlayerMarker : UiSkin.Muted, pixel: true), best));
            if (r.NewOverall.Any) MarkBest();
        }

        var front = new VBoxContainer();
        front.AddThemeConstantOverride("separation", 10);
        _stack.AddChild(front);
        _front = front;
        if (r.Title is { } title)
        {
            Step(Add(front, Centred(24, UiSkin.Text, pixel: true), title.Title));
            Step(Add(front, Centred(15, UiSkin.Muted), title.Text));
        }

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        front.AddChild(row);
        foreach (var stay in r.Won ? Finished(r.Descent!) : new[] { r.Stay }) AddCard(row, r, stay);

        _numbers = Add(_stack, UiSkin.Label(13), Numbers(r));
        _numbers.Visible = false;

        if (r.Goal is { } goal) Step(Add(_stack, Centred(17, Palette.Goal), goal));
        if (r.NextLayerName is { } next)
        {
            Step(Add(_stack, Centred(15, UiSkin.Text), "Below: " + DescribeCarry(r.Carry)));
            Step(Add(_stack, Centred(15, UiSkin.Text), $"Enter: go deeper — {next}"));
        }

        Step(Add(_stack, Centred(13, UiSkin.Muted), r.Won ? "R: dream again · N: the numbers · Esc: title" : "N: the numbers · R: start over"));
        _panel.Visible = true;
        _panel.OffsetLeft = _panel.OffsetRight = _panel.OffsetTop = _panel.OffsetBottom = 0;
        Advance(0);
    }

    /// <summary>Swaps the cards for the numbers and back.</summary>
    public void ToggleNumbers()
    {
        if (!Showing || _numbers is null) return;
        _numbers.Visible = !_numbers.Visible;
        _front!.Visible = !_numbers.Visible;
        CallDeferred(MethodName.Recentre); // once the containers know their new size
    }

    private void Recentre()
    {
        _panel.ResetSize();
        _panel.OffsetLeft = _panel.OffsetRight = _panel.OffsetTop = _panel.OffsetBottom = 0;
    }

    /// <summary>Hides the panel (the run goes on in another layer).</summary>
    public void Dismiss()
    {
        _panel.Visible = false;
        Clear();
    }

    public override void _Process(double delta)
    {
        if (Showing && !Settled) Advance((float)delta);
    }

    /// <summary>True once everything has appeared; from then on a frame does nothing.</summary>
    public bool Settled => _age > RestAt + (_steps.Count * StepSeconds) + FadeSeconds;

    /// <summary>Moves the appearing on (tools call it to see the whole screen at once).</summary>
    public void Advance(float delta)
    {
        _age += delta;
        if (_stamp is not null && _stamp.Fall(_age - StampAt) && !_stamped)
        {
            _stamped = true;
            Cue(UiCue.Stamp);
        }

        for (var i = 0; i < _steps.Count; i++)
            _steps[i].Modulate = new Color(1, 1, 1, Math.Clamp((_age - RestAt - (i * StepSeconds)) / FadeSeconds, 0f, 1f));
        if (_bestShown || _bestAt <= 0 || _age < _bestAt) return;
        _bestShown = true;
        Cue(UiCue.NewBest);
    }

    private void Clear()
    {
        foreach (var child in _stack.GetChildren())
        {
            _stack.RemoveChild(child);
            child.QueueFree();
        }

        _steps.Clear();
        (_stamp, _front, _numbers, Summary, Text) = (null, null, null, null, "");
        (_age, _bestAt, _stamped, _bestShown, Cards) = (0f, 0f, false, false, 0);
    }

    /// <summary>The last finished stay of each layer, from the top down.</summary>
    private static IEnumerable<LayerStay> Finished(IReadOnlyList<LayerStay> descent) =>
        descent.Where(s => s.Outcome == LayerOutcome.Completed).GroupBy(s => s.Layer).OrderBy(g => g.Key).Select(g => g.Last());

    private void AddCard(Container row, RunResult r, LayerStay stay)
    {
        Cards++;
        var card = new PanelContainer { CustomMinimumSize = new Vector2(204, 0) };
        var style = (StyleBoxTexture)UiSkin.Inlay.Duplicate();
        style.ContentMarginLeft = style.ContentMarginRight = 10;
        style.ContentMarginTop = style.ContentMarginBottom = 8;
        card.AddThemeStyleboxOverride("panel", style);
        var stack = new VBoxContainer();
        stack.AddThemeConstantOverride("separation", 3);
        card.AddChild(stack);
        row.AddChild(card);
        Add(stack, Centred(12, UiSkin.Muted, pixel: true, width: 0), $"Layer {stay.Layer}");
        Add(stack, Centred(13, UiSkin.Muted, width: 0), stay.Name);
        if (r.Won && stay.Verdict is { } v) Add(stack, Centred(18, InkOf(r, v.Tier.Id), pixel: true, width: 0), v.Tier.Id);
        Add(stack, Centred(22, UiSkin.Text, pixel: true, width: 0), RunWords.Clock(stay.Seconds));
        var thrownOut = r.Descent?.Count(s => s.Layer == stay.Layer && s.Outcome == LayerOutcome.KickedOut) ?? 0;
        if (thrownOut > 0) Add(stack, Centred(12, UiSkin.Muted, width: 0), $"thrown out {thrownOut}×");
        Step(card);
        var isNew = r.NewBests.GetValueOrDefault(stay.Layer);
        if (Best(isNew) is not { } best) return;
        Add(stack, Centred(12, isNew.Any ? Palette.PlayerMarker : UiSkin.Muted, pixel: true, width: 0), best);
        if (isNew.Any) MarkBest();
    }

    private static string? Best(NewBest best) => best switch
    {
        { First: true } => "First time",
        { Time: true, Verdict: true } => "New best",
        { Time: true } => "New best time",
        { Verdict: true } => "New best verdict",
        _ => null,
    };

    private static Color InkOf(RunResult r, string tier) => StampView.Ink(r.Tiers.ToList().IndexOf(tier), r.Tiers.Count);

    private static Label Centred(int size, Color color, bool pixel = false, float width = Width)
    {
        var label = UiSkin.Label(size, pixel);
        label.AddThemeColorOverride("font_color", color);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        if (width <= 0) return label;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(width, 0);
        return label;
    }

    private Label Add(Container to, Label label, string text)
    {
        label.Text = label.GetThemeFont("font") == UiSkin.Pixel ? text.ToUpperInvariant() : text; // KenPixel has no lowercase
        Text += text + "\n";
        to.AddChild(label);
        return label;
    }

    /// <summary>Makes a part appear after the ones before it.</summary>
    private void Step(Control part) => _steps.Add(part);

    /// <summary>The first "new best" on the screen is the one that is heard.</summary>
    private void MarkBest()
    {
        if (_bestAt <= 0) _bestAt = RestAt + ((_steps.Count - 1) * StepSeconds);
    }

    private static string Numbers(RunResult r)
    {
        var stays = r.Descent ?? new[] { r.Stay };
        var lines = new List<string>();
        if (stays.Count > MostStays) lines.Add($"… and {stays.Count - MostStays} earlier");
        foreach (var stay in stays.TakeLast(MostStays))
        {
            var s = stay.Summary;
            if (r.Won) lines.Add($"LAYER {stay.Layer}{(stay.Outcome == LayerOutcome.KickedOut ? " (thrown out)" : "")}: {stay.Verdict?.Tier.Title ?? "—"}");
            lines.Add(Invariant($"{stay.Seconds:0.0} s · hostile {s.HostileEpisodes}× · collapses {s.DreamCollapses} · hidden {s.SecondsHidden:0} s in {s.TimesHidden} places · calm-down games {s.MiniGamesWon} won, {s.MiniGamesFailed} failed"));
            lines.Add($"Strange things: {s.Anomalies} ({s.NoticedAnomalies} noticed) · the strangest: {s.Strangest?.Reason ?? "nothing at all"}" + (s.Strangest is { NoticedBy: > 0 } h ? $", seen by {h.NoticedBy}" : ""));
            if (RoleLine(s, r.Roles) is { } roles) lines.Add(roles);
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// "Roles worn: Waiter · duties: 2 served, 1 missed (each one missed counts like any noticed act)", or null when the
    /// player stayed themselves and nobody asked for anything.
    /// </summary>
    public static string? RoleLine(LevelSummary s, RolesConfig? roles)
    {
        var worn = RoleNames(s, roles);
        if (worn is null && s.DutiesServed + s.DutiesMissed == 0) return null;
        var line = $"Roles worn: {worn ?? "none"} · duties: {Duties(s)}";
        return s.DutiesMissed > 0 ? line + " (a guest left waiting is noticed like any strange act)" : line;
    }

    /// <summary>The worn roles' names in the order first worn ("Waiter, Conductor"), or null for none.</summary>
    private static string? RoleNames(LevelSummary s, RolesConfig? roles) =>
        s.RolesWorn.Count == 0 ? null
            : string.Join(", ", s.RolesWorn.Select(id => roles?.Roles.FirstOrDefault(r => r.Id == id)?.Name ?? id));

    private static string Duties(LevelSummary s) => $"{s.DutiesServed} served, {s.DutiesMissed} missed";

    /// <summary>One line on how the layer below will start after this verdict.</summary>
    private static string DescribeCarry(VerdictCarryConfig? carry)
    {
        if (carry is null) return "nothing changes for the next layer.";
        var parts = new List<string>();
        if (carry.Watchers < 0) parts.Add(carry.Watchers == -1 ? "one watcher fewer" : $"{-carry.Watchers} watchers fewer");
        if (carry.Watchers > 0) parts.Add(carry.Watchers == 1 ? "one more watcher" : $"{carry.Watchers} more watchers");
        if (carry.SuspicionGainScale < 1) parts.Add(Invariant($"suspicion grows {(1 - carry.SuspicionGainScale) * 100:0} % slower"));
        if (carry.SuspicionGainScale > 1) parts.Add(Invariant($"suspicion grows {(carry.SuspicionGainScale - 1) * 100:0} % faster"));
        if (carry.StartSuspicion > 0) parts.Add("everyone starts on edge");
        return parts.Count == 0 ? "nothing changes for the next layer." : string.Join(", ", parts) + ".";
    }

    private static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
