using System.Globalization;
using Godot;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// End-of-layer summary built from that layer's part of the action log, with what comes next: one layer deeper, or —
/// after the deepest — the dream is won.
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
        _panel.Position = new Vector2(-330, -290);
        _panel.Size = new Vector2(660, 580);
        AddChild(_panel);
        _text = new Label { Position = new Vector2(28, 22), Size = new Vector2(604, 540), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _text.AddThemeFontSizeOverride("font_size", 16);
        _panel.AddChild(_text);
    }

    /// <summary>Shows the summary of the layer that was just finished.</summary>
    /// <param name="missionName">The mission's name.</param>
    /// <param name="s">Summary of this layer's stay only.</param>
    /// <param name="layer">1-based number of the finished layer.</param>
    /// <param name="layerCount">How many layers the dream has.</param>
    /// <param name="nextLayerName">Name of the layer below, or null when this was the deepest.</param>
    public void Show(string missionName, LevelSummary s, int layer, int layerCount, string? nextLayerName)
    {
        Summary = s;
        var won = nextLayerName is null;
        var lines = new List<string>
        {
            layerCount == 1 ? $"{missionName} — the dream lets you go."
                : won ? $"{missionName} — layer {layer} of {layerCount}: the bottom of the dream. It is yours."
                : $"{missionName} — layer {layer} of {layerCount} lets you through.",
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

    private static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
