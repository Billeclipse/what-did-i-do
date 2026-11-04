using System.Globalization;
using Godot;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>End-of-level summary built from the action log (no verdict yet — see docs/decisions.md).</summary>
public partial class SummaryView : CanvasLayer
{
    private Label _text = null!;
    private Panel _panel = null!;

    /// <summary>The summary currently shown, if any.</summary>
    public LevelSummary? Summary { get; private set; }

    public bool Showing => _panel.Visible;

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
        _panel.Position = new Vector2(-300, -220);
        _panel.Size = new Vector2(600, 440);
        AddChild(_panel);
        _text = new Label { Position = new Vector2(28, 22), Size = new Vector2(548, 400), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _text.AddThemeFontSizeOverride("font_size", 16);
        _panel.AddChild(_text);
    }

    public void Show(string missionName, LevelSummary s)
    {
        Summary = s;
        var lines = new List<string>
        {
            $"{missionName} — the dream lets you go.",
            "",
            Invariant($"Time: {s.MissionSeconds:0} s"),
            $"Strange things you did: {s.Anomalies} ({s.NoticedAnomalies} noticed by someone)",
            $"Strangest thing: {s.Strangest?.Reason ?? "nothing at all"}" + (s.Strangest is { NoticedBy: > 0 } h ? $" — seen by {h.NoticedBy}" : ""),
            $"Times you turned the dream hostile: {s.HostileEpisodes}",
            $"Dream collapses: {s.DreamCollapses}",
            Invariant($"Time spent hiding: {s.SecondsHidden:0} s ({s.TimesHidden}×)"),
            $"Calm-down games: {s.MiniGamesWon} won, {s.MiniGamesFailed} failed (failing never hurts)",
        };
        if (s.TopAnomalies.Count > 1)
        {
            lines.Add("");
            lines.Add("The dream remembers:");
            lines.AddRange(s.TopAnomalies.Select(a => $"  • {a.Reason}"));
        }

        lines.Add("");
        lines.Add("Press R to dream again.");
        _text.Text = string.Join("\n", lines);
        _panel.Visible = true;
    }

    private static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
