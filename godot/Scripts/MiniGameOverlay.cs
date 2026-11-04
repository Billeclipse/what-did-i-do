using Godot;
using Wdid.Core.MiniGames;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>Draws the active calm-down mini-game (Breathe, Totem or Kick) from Core state. No rules here.</summary>
public partial class MiniGameOverlay : CanvasLayer
{
    private World? _world;
    private DrawCanvas _canvas = null!;

    public void Bind(World world)
    {
        _world = world;
        Layer = 3;
        _canvas = new DrawCanvas { OnDraw = DrawGame, MouseFilter = Control.MouseFilterEnum.Ignore };
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_canvas);
    }

    /// <summary>True while a game is on screen.</summary>
    public bool Showing => _world?.State.MiniGames.ActiveGameId is not null;

    public override void _Process(double delta) => _canvas.QueueRedraw();

    private void DrawGame(Control c)
    {
        if (_world?.ActiveMiniGame is not { } game) return;
        var size = c.Size;
        var panel = new Rect2((size.X / 2) - 230, (size.Y / 2) - 150, 460, 300);
        c.DrawRect(panel, new Color(0.05f, 0.05f, 0.12f, 0.85f));
        c.DrawRect(panel, new Color(0.6f, 0.7f, 1f, 0.6f), false, 2);
        var font = ThemeDB.FallbackFont;
        var title = game.Id switch { BreatheGame.GameId => "BREATHE", TotemGame.GameId => "TOTEM", KickGame.GameId => "KICK", _ => game.Id.ToUpperInvariant() };
        c.DrawString(font, panel.Position + new Vector2(0, 30), title, HorizontalAlignment.Center, panel.Size.X, 22, Colors.White);
        c.DrawString(font, panel.Position + new Vector2(0, 56), game.Instructions, HorizontalAlignment.Center, panel.Size.X, 13, new Color(0.8f, 0.85f, 1f));
        var center = panel.GetCenter() + new Vector2(0, 20);
        switch (game)
        {
            case BreatheGame b: DrawBreathe(c, b, center, font, panel); break;
            case TotemGame t: DrawTotem(c, t, center, font, panel); break;
            case KickGame k: DrawKick(c, k, center, font, panel); break;
        }
    }

    private static void DrawBreathe(Control c, BreatheGame b, Vector2 center, Font font, Rect2 panel)
    {
        const float max = 90f;
        c.DrawArc(center, b.TargetMin * max, 0, Mathf.Tau, 48, new Color(0.4f, 1f, 0.6f, 0.7f), 2);
        c.DrawArc(center, b.TargetMax * max, 0, Mathf.Tau, 48, new Color(0.4f, 1f, 0.6f, 0.7f), 2);
        var inRing = b.Radius >= b.TargetMin && b.Radius <= b.TargetMax;
        c.DrawCircle(center, Math.Max(2, b.Radius * max), inRing ? new Color(0.5f, 1f, 0.7f, 0.8f) : new Color(0.6f, 0.75f, 1f, 0.6f));
        c.DrawString(font, panel.Position + new Vector2(16, panel.Size.Y - 16),
            $"Breaths {b.GoodBreaths}/{b.BreathsToWin}   Mistakes {b.Mistakes}/{b.MistakesToLose}   {b.TimeLeft:0}s",
            HorizontalAlignment.Left, -1, 13, Colors.White);
    }

    private static readonly Color[] SymbolColors =
    {
        new(0.95f, 0.4f, 0.4f), new(0.4f, 0.8f, 0.95f), new(0.95f, 0.85f, 0.35f), new(0.7f, 0.5f, 0.95f),
    };

    private static void DrawSymbol(Control c, int symbol, Vector2 at, float r, float alpha)
    {
        var color = new Color(SymbolColors[symbol % SymbolColors.Length], alpha);
        switch (symbol % 4)
        {
            case 0: c.DrawCircle(at, r, color); break;
            case 1: c.DrawColoredPolygon(new[] { at + new Vector2(0, -r), at + new Vector2(r, r * 0.8f), at + new Vector2(-r, r * 0.8f) }, color); break;
            case 2: c.DrawRect(new Rect2(at - new Vector2(r * 0.85f, r * 0.85f), new Vector2(r * 1.7f, r * 1.7f)), color); break;
            default: c.DrawColoredPolygon(new[] { at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0) }, color); break;
        }
    }

    private static void DrawTotem(Control c, TotemGame t, Vector2 center, Font font, Rect2 panel)
    {
        if (t.Showing)
        {
            if (t.FlashingSymbol >= 0) DrawSymbol(c, t.FlashingSymbol, center - new Vector2(0, 10), 40, 1f);
            c.DrawString(font, panel.Position + new Vector2(0, panel.Size.Y - 50), "Watch…", HorizontalAlignment.Center, panel.Size.X, 14, Colors.White);
        }
        else
        {
            for (var i = 0; i < t.Sequence.Count; i++)
            {
                var at = center + new Vector2((i - ((t.Sequence.Count - 1) / 2f)) * 46, -20);
                if (i < t.Entered) DrawSymbol(c, t.Sequence[i], at, 16, 1f);
                else c.DrawArc(at, 16, 0, Mathf.Tau, 24, new Color(1, 1, 1, 0.4f), 2);
            }

            c.DrawString(font, panel.Position + new Vector2(0, panel.Size.Y - 50), $"Your turn — {t.TimeLeft:0}s", HorizontalAlignment.Center, panel.Size.X, 14, Colors.White);
        }

        for (var s = 0; s < t.SymbolCount; s++)
        {
            var at = new Vector2(panel.Position.X + 120 + (s * 70), panel.End.Y - 22);
            DrawSymbol(c, s, at, 9, 0.9f);
            c.DrawString(font, at + new Vector2(14, 5), (s + 1).ToString(), HorizontalAlignment.Left, -1, 13, Colors.White);
        }
    }

    private static void DrawKick(Control c, KickGame k, Vector2 center, Font font, Rect2 panel)
    {
        var bar = new Rect2(center.X - 180, center.Y - 14, 360, 28);
        c.DrawRect(bar, new Color(0.2f, 0.2f, 0.3f));
        c.DrawRect(new Rect2(bar.Position.X + ((k.ZoneCenter - (k.ZoneWidth / 2)) * bar.Size.X), bar.Position.Y, k.ZoneWidth * bar.Size.X, bar.Size.Y),
            new Color(0.4f, 1f, 0.6f, 0.75f));
        var x = bar.Position.X + (k.Marker * bar.Size.X);
        c.DrawLine(new Vector2(x, bar.Position.Y - 8), new Vector2(x, bar.End.Y + 8), Colors.White, 3);
        c.DrawString(font, panel.Position + new Vector2(16, panel.Size.Y - 16),
            $"Streak {k.Streak}/{k.HitsToWin}   Misses {k.Misses}/{k.MissesToLose}   {k.TimeLeft:0}s", HorizontalAlignment.Left, -1, 13, Colors.White);
    }
}
