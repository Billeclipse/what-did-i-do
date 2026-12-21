using System.Globalization;
using Godot;
using Wdid.Core.MiniGames;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Draws the active calm-down mini-game (Breathe, Totem or Kick) from Core state. No rules here.
/// The game view is rebuilt only when the simulation's saved game state changes (once per tick), symbol polygons
/// and stat lines are cached, so drawing a frame allocates nothing.
/// </summary>
public partial class MiniGameOverlay : CanvasLayer
{
    private static readonly string[] SymbolKeys = { "1", "2", "3", "4", "5", "6", "7", "8" };
    private static readonly Color[] SymbolColors =
    {
        new(0.95f, 0.4f, 0.4f), new(0.4f, 0.8f, 0.95f), new(0.95f, 0.85f, 0.35f), new(0.7f, 0.5f, 0.95f),
    };

    private readonly Vector2[] _tri = new Vector2[3];
    private readonly Vector2[] _quad = new Vector2[4];
    private readonly CachedLine _statLine = new();
    private readonly CachedLine _turnLine = new();
    private World? _world;
    private DrawCanvas _canvas = null!;
    private Font? _font;
    private IMiniGame? _view;
    private string? _viewState;

    public void Bind(World world)
    {
        _world = world;
        _font = ThemeDB.FallbackFont;
        Layer = 3;
        _canvas = new DrawCanvas { OnDraw = DrawGame, MouseFilter = Control.MouseFilterEnum.Ignore };
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_canvas);
    }

    /// <summary>True while a game is on screen.</summary>
    public bool Showing => _world?.State.MiniGames.ActiveGameId is not null;

    public override void _Process(double delta) => _canvas.QueueRedraw();

    /// <summary>The active game as a read-only view, re-loaded only when its saved state changed.</summary>
    private IMiniGame? CurrentGame()
    {
        var session = _world!.State.MiniGames;
        if (session.ActiveGameId is not { } id || session.ActiveGameState is not { } json) return null;
        if (ReferenceEquals(json, _viewState)) return _view;
        if (_view?.Id != id) _view = _world.MiniGames.Registry.Create(id);
        _view.LoadState(json);
        _viewState = json;
        return _view;
    }

    private void DrawGame(Control c)
    {
        if (_world is null || CurrentGame() is not { } game) return;
        var size = c.Size;
        var panel = new Rect2((size.X / 2) - 230, (size.Y / 2) - 150, 460, 300);
        c.DrawStyleBox(UiSkin.Panel, panel);
        var title = game.Id switch { BreatheGame.GameId => "BREATHE", TotemGame.GameId => "TOTEM", KickGame.GameId => "KICK", _ => game.Id };
        c.DrawString(UiSkin.Pixel, panel.Position + new Vector2(0, 32), title, HorizontalAlignment.Center, panel.Size.X, 24, UiSkin.Text);
        c.DrawString(_font, panel.Position + new Vector2(0, 56), game.Instructions, HorizontalAlignment.Center, panel.Size.X, 13, new Color(0.8f, 0.85f, 1f));
        var center = panel.GetCenter() + new Vector2(0, 20);
        switch (game)
        {
            case BreatheGame b: DrawBreathe(c, b, center, panel); break;
            case TotemGame t: DrawTotem(c, t, center, panel); break;
            case KickGame k: DrawKick(c, k, center, panel); break;
        }
    }

    private void DrawBreathe(Control c, BreatheGame b, Vector2 center, Rect2 panel)
    {
        const float max = 90f;
        c.DrawArc(center, b.TargetMin * max, 0, Mathf.Tau, 48, new Color(0.4f, 1f, 0.6f, 0.7f), 2);
        c.DrawArc(center, b.TargetMax * max, 0, Mathf.Tau, 48, new Color(0.4f, 1f, 0.6f, 0.7f), 2);
        var inRing = b.Radius >= b.TargetMin && b.Radius <= b.TargetMax;
        c.DrawCircle(center, Math.Max(2, b.Radius * max), inRing ? new Color(0.5f, 1f, 0.7f, 0.8f) : new Color(0.6f, 0.75f, 1f, 0.6f));
        if (_statLine.Changed(HashCode.Combine(1, b.GoodBreaths, b.Mistakes, (int)MathF.Ceiling(b.TimeLeft))))
            _statLine.Text = string.Create(CultureInfo.InvariantCulture,
                $"BREATHS {b.GoodBreaths}/{b.BreathsToWin}   MISTAKES {b.Mistakes}/{b.MistakesToLose}   {MathF.Ceiling(b.TimeLeft):0}S");
        DrawStat(c, panel);
    }

    private void DrawSymbol(Control c, int symbol, Vector2 at, float r, float alpha)
    {
        var color = new Color(SymbolColors[symbol % SymbolColors.Length], alpha);
        switch (symbol % 4)
        {
            case 0:
                c.DrawCircle(at, r, color);
                break;
            case 1:
                _tri[0] = at + new Vector2(0, -r); _tri[1] = at + new Vector2(r, r * 0.8f); _tri[2] = at + new Vector2(-r, r * 0.8f);
                c.DrawColoredPolygon(_tri, color);
                break;
            case 2:
                c.DrawRect(new Rect2(at - new Vector2(r * 0.85f, r * 0.85f), new Vector2(r * 1.7f, r * 1.7f)), color);
                break;
            default:
                _quad[0] = at + new Vector2(0, -r); _quad[1] = at + new Vector2(r, 0); _quad[2] = at + new Vector2(0, r); _quad[3] = at + new Vector2(-r, 0);
                c.DrawColoredPolygon(_quad, color);
                break;
        }
    }

    private void DrawTotem(Control c, TotemGame t, Vector2 center, Rect2 panel)
    {
        if (t.Showing)
        {
            if (t.FlashingSymbol >= 0) DrawSymbol(c, t.FlashingSymbol, center - new Vector2(0, 10), 40, 1f);
            c.DrawString(_font, panel.Position + new Vector2(0, panel.Size.Y - 50), "Watch…", HorizontalAlignment.Center, panel.Size.X, 14, Colors.White);
        }
        else
        {
            for (var i = 0; i < t.Sequence.Count; i++)
            {
                var at = center + new Vector2((i - ((t.Sequence.Count - 1) / 2f)) * 46, -20);
                if (i < t.Entered) DrawSymbol(c, t.Sequence[i], at, 16, 1f);
                else c.DrawArc(at, 16, 0, Mathf.Tau, 24, new Color(1, 1, 1, 0.4f), 2);
            }

            var seconds = (int)MathF.Ceiling(t.TimeLeft);
            if (_turnLine.Changed(seconds)) _turnLine.Text = "Your turn — " + seconds.ToString(CultureInfo.InvariantCulture) + " s";
            c.DrawString(_font, panel.Position + new Vector2(0, panel.Size.Y - 50), _turnLine.Text, HorizontalAlignment.Center, panel.Size.X, 14, Colors.White);
        }

        for (var s = 0; s < t.SymbolCount; s++)
        {
            var at = new Vector2(panel.Position.X + 120 + (s * 70), panel.End.Y - 22);
            DrawSymbol(c, s, at, 9, 0.9f);
            c.DrawString(_font, at + new Vector2(14, 5), SymbolKeys[s % SymbolKeys.Length], HorizontalAlignment.Left, -1, 13, Colors.White);
        }
    }

    private void DrawKick(Control c, KickGame k, Vector2 center, Rect2 panel)
    {
        var bar = new Rect2(center.X - 180, center.Y - 14, 360, 28);
        c.DrawRect(bar, new Color(0.2f, 0.2f, 0.3f));
        c.DrawRect(new Rect2(bar.Position.X + ((k.ZoneCenter - (k.ZoneWidth / 2)) * bar.Size.X), bar.Position.Y, k.ZoneWidth * bar.Size.X, bar.Size.Y),
            new Color(0.4f, 1f, 0.6f, 0.75f));
        var x = bar.Position.X + (k.Marker * bar.Size.X);
        c.DrawLine(new Vector2(x, bar.Position.Y - 8), new Vector2(x, bar.End.Y + 8), Colors.White, 3);
        if (_statLine.Changed(HashCode.Combine(3, k.Streak, k.Misses, (int)MathF.Ceiling(k.TimeLeft))))
            _statLine.Text = string.Create(CultureInfo.InvariantCulture,
                $"STREAK {k.Streak}/{k.HitsToWin}   MISSES {k.Misses}/{k.MissesToLose}   {MathF.Ceiling(k.TimeLeft):0}S");
        DrawStat(c, panel);
    }

    /// <summary>The numbers line at the foot of the panel, in KenPixel on an inlay strip.</summary>
    private void DrawStat(Control c, Rect2 panel)
    {
        c.DrawStyleBox(UiSkin.Inlay, new Rect2(panel.Position.X + 10, panel.End.Y - 34, panel.Size.X - 20, 24));
        c.DrawString(UiSkin.Pixel, new Vector2(panel.Position.X, panel.End.Y - 16), _statLine.Text, HorizontalAlignment.Center, panel.Size.X, 16, UiSkin.Text);
    }

    /// <summary>A string that the caller rebuilds only when <see cref="Changed"/> reports a new key.</summary>
    private sealed class CachedLine
    {
        private int _key = int.MinValue;

        public string Text { get; set; } = "";

        public bool Changed(int key)
        {
            if (key == _key) return false;
            _key = key;
            return true;
        }
    }
}
