using System.Globalization;
using Godot;
using Wdid.Core.Config;
using Wdid.Core.Layers;
using Wdid.Core.Summary;
using Wdid.Judgment;

namespace Wdid.Presentation;

/// <summary>
/// End-of-layer screen built from that layer's part of the action log: the dream's verdict on the stay, what it means
/// for the layer below, the numbers behind it, and what comes next — one layer deeper, or, after the deepest, every
/// layer's verdict and the verdict on the whole descent.
/// </summary>
public partial class SummaryView : CanvasLayer
{
    private Label _text = null!;
    private Panel _panel = null!;

    /// <summary>The summary currently shown, if any.</summary>
    public LevelSummary? Summary { get; private set; }

    public bool Showing => _panel.Visible;

    /// <summary>The whole text on the panel (read by the smoke test).</summary>
    public string Text => _text.Text;

    public override void _Ready()
    {
        Layer = 4;
        _panel = new Panel { Visible = false };
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.06f, 0.12f, 0.95f), BorderColor = new Color(0.6f, 0.7f, 1f, 0.7f),
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        });
        _panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        _panel.Position = new Vector2(-330, -300);
        _panel.Size = new Vector2(660, 600);
        AddChild(_panel);
        _text = new Label { Position = new Vector2(28, 20), Size = new Vector2(604, 560), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _text.AddThemeFontSizeOverride("font_size", 16);
        _panel.AddChild(_text);
    }

    /// <summary>Shows the screen for the layer that was just finished.</summary>
    /// <param name="missionName">The mission's name.</param>
    /// <param name="stay">The finished stay (summary and verdict of this layer only).</param>
    /// <param name="layerCount">How many layers the dream has.</param>
    /// <param name="nextLayerName">Name of the layer below, or null when this was the deepest.</param>
    /// <param name="carry">What this verdict does to the layer below, or null (nothing, or no layer below).</param>
    /// <param name="descent">On the final screen: every stay of the run, oldest first (else null).</param>
    /// <param name="overall">On the final screen: the verdict on the whole descent (else null).</param>
    /// <param name="roles">The roles of the dream (names for the roles worn), or null when it has none.</param>
    public void Show(string missionName, LayerStay stay, int layerCount, string? nextLayerName, VerdictCarryConfig? carry,
        IReadOnlyList<LayerStay>? descent, Verdict? overall, RolesConfig? roles = null)
    {
        var s = stay.Summary;
        Summary = s;
        var layer = stay.Layer;
        var won = nextLayerName is null;
        var lines = new List<string>
        {
            layerCount == 1 ? $"{missionName} — the dream lets you go."
                : won ? $"{missionName} — layer {layer} of {layerCount}: the bottom of the dream. It is yours."
                : $"{missionName} — layer {layer} of {layerCount} lets you through.",
        };
        if (stay.Verdict is { } verdict)
        {
            lines.Add("");
            lines.Add($"“{verdict.Tier.Title}.” {verdict.Tier.Text}");
            if (!won) lines.Add("Below: " + DescribeCarry(carry));
        }

        lines.Add("");
        lines.Add(Invariant($"Time: {s.MissionSeconds:0} s"));
        lines.Add($"Strange things you did: {s.Anomalies} ({s.NoticedAnomalies} noticed by someone)");
        lines.Add($"Strangest thing: {s.Strangest?.Reason ?? "nothing at all"}" + (s.Strangest is { NoticedBy: > 0 } h ? $" — seen by {h.NoticedBy}" : ""));
        lines.Add($"Times you turned the dream hostile: {s.HostileEpisodes} · collapses: {s.DreamCollapses}");
        lines.Add(Invariant($"Time spent hiding: {s.SecondsHidden:0} s ({s.TimesHidden}×)"));
        lines.Add($"Calm-down games: {s.MiniGamesWon} won, {s.MiniGamesFailed} failed (failing never hurts)");
        if (RoleLine(s, roles) is { } roleLine) lines.Add(roleLine);
        if (descent is { Count: > 1 })
        {
            // The final screen: the whole way down, then what the dream makes of all of it.
            lines.Add("");
            lines.Add("The way down:");
            foreach (var d in descent)
                lines.Add($"  Layer {d.Layer} · {d.Name}: {d.Verdict?.Tier.Title ?? "—"}{(d.Outcome == LayerOutcome.KickedOut ? " (thrown out)" : "")}"
                    + (RoleNames(d.Summary, roles) is { } worn ? $" — as {worn}, {Duties(d.Summary)}" : ""));
            if (overall is not null)
            {
                lines.Add("");
                lines.Add($"All of it: “{overall.Tier.Title}.”");
            }
        }
        else if (s.TopAnomalies.Count > 1)
        {
            lines.Add("");
            lines.Add("The dream remembers:");
            lines.AddRange(s.TopAnomalies.Select(a => $"  • {a.Reason}"));
        }

        lines.Add("");
        lines.Add(won ? "Press R to dream again."
            : $"Press Enter to go deeper — {nextLayerName} (layer {layer + 1} of {layerCount}).  R: start over.");
        _text.Text = string.Join("\n", lines);
        _panel.Visible = true;
    }

    /// <summary>Hides the panel (the run goes on in another layer).</summary>
    public void Dismiss()
    {
        _panel.Visible = false;
        Summary = null;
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
