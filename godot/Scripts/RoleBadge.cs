using System.Globalization;
using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// HUD badge for the role the player wears: the uniform (same shape as on the map), the role's name, and — while someone
/// waits to be served — the seconds left, red once it is urgent. Hidden while the player is only themselves. Reads
/// <see cref="RoleReadout"/> only; the countdown text is rebuilt only when the whole second changes, so an ordinary frame
/// allocates nothing. The badge never sits on top of anyone: it has three places on the right edge of the screen (under
/// the layer line, the middle, above the help line) and leaves its place as soon as an actor — or the marks above their
/// head — would be under it, for the first free one. It stays where it is while that place is free, so it doesn't jump.
/// </summary>
public partial class RoleBadge : Control
{
    private static readonly Color Panel = new(0.05f, 0.05f, 0.1f, 0.85f);
    private static readonly Color Text = new(0.95f, 0.95f, 1f);
    private static readonly Color Waiting = new(1f, 0.82f, 0.3f);
    private static readonly Color Late = new(1f, 0.35f, 0.3f);

    /// <summary>Gap between the badge and the right edge of the screen.</summary>
    private const float Margin = 16f;

    /// <summary>How far round a body its marks reach (suspicion arc, "?", duty bell and the eye sit above the head).</summary>
    private static readonly Rect2 ActorReach = new(-44, -96, 88, 116);

    private readonly UniformPainter _uniforms = new();
    private RoleReadout? _roles;
    private World? _world;
    private ActorsView? _actors;
    private Font? _font;
    private string _duty = "";
    private int _dutyKey = int.MinValue;
    private object? _keyRole;

    /// <summary>Which place the badge is in: 0 under the layer line, 1 the middle of the right edge, 2 above the help line.</summary>
    public int Slot { get; private set; }

    /// <summary>What the badge says right now, e.g. "Waiter" or "Waiter · serve in 5 s" ("" when hidden; read by tests).</summary>
    public string Caption { get; private set; } = "";

    public void Bind(RoleReadout roles, World world, ActorsView actors)
    {
        _roles = roles;
        _world = world;
        _actors = actors;
        _font = ThemeDB.FallbackFont;
        CustomMinimumSize = Size = new Vector2(260, 34);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        if (_roles is null) return;
        var role = _roles.Role;
        Visible = role is not null;
        var seconds = _roles.RequesterIndex >= 0 ? (int)MathF.Ceiling(_roles.DutyRemaining) : -1;
        var key = (seconds * 2) + (_roles.ServeProgress > 0 ? 1 : 0);
        if (key != _dutyKey || !ReferenceEquals(role, _keyRole))
        {
            _dutyKey = key;
            _keyRole = role;
            _duty = seconds < 0 ? "" : _roles.ServeProgress > 0 ? "serving…" : "serve in " + seconds.ToString(CultureInfo.InvariantCulture) + " s (E)";
            Caption = role is null ? "" : _duty.Length == 0 ? role.Name : role.Name + " · " + _duty;
        }

        if (Visible) Place();
        QueueRedraw();
    }

    /// <summary>Keeps the current place while nobody is under it; otherwise takes the first free one (the first if none is).</summary>
    private void Place()
    {
        var view = GetViewportRect().Size;
        if (!Free(SlotRect(Slot, view)))
        {
            for (var slot = 0; slot < 3; slot++)
            {
                if (slot == Slot || !Free(SlotRect(slot, view))) continue;
                Slot = slot;
                break;
            }
        }

        Position = SlotRect(Slot, view).Position;
    }

    private Rect2 SlotRect(int slot, Vector2 view)
    {
        var x = view.X - Size.X - Margin;
        var y = slot switch
        {
            0 => 88f,
            1 => (view.Y - Size.Y) / 2f,
            _ => view.Y - Size.Y - 56f,
        };
        return new Rect2(x, y, Size);
    }

    /// <summary>True when no actor (with the marks drawn round it) would be under <paramref name="rect"/> on screen.</summary>
    private bool Free(Rect2 rect)
    {
        var toScreen = GetViewport().GetCanvasTransform();
        var state = _world!.State;
        if (Covers(rect, toScreen * _actors!.PixelPosition(ActorIds.Player, state.Player.Position))) return false;
        var npcs = state.Npcs;
        for (var i = 0; i < npcs.Count; i++)
            if (Covers(rect, toScreen * _actors.PixelPosition(npcs[i].Id, npcs[i].Position))) return false;
        return true;
    }

    private static bool Covers(Rect2 rect, Vector2 actor) =>
        rect.Intersects(new Rect2(actor + ActorReach.Position, ActorReach.Size));

    public override void _Draw()
    {
        if (_roles?.Role is not { } role || _font is null) return;
        var accent = UniformPainter.Accent(role.Id);
        var box = new Rect2(Vector2.Zero, Size);
        DrawRect(box, Panel);
        DrawRect(box, new Color(accent, 0.8f), false, 2f);
        DrawCircle(new Vector2(18, 17), 11f, new Color(0.3f, 0.3f, 0.36f));
        _uniforms.Draw(this, role.Id, new Vector2(18, 17), Vector2.Up, 11f);
        DrawString(_font, new Vector2(36, 23), role.Name, HorizontalAlignment.Left, -1, 16, Text);
        if (_duty.Length == 0) return;
        var color = _roles.ServeProgress > 0 ? new Color(0.4f, 0.95f, 0.5f) : _roles.DutyLeft < RoleView.Urgent ? Late : Waiting;
        DrawString(_font, new Vector2(124, 23), _duty, HorizontalAlignment.Left, 130, 14, color);
    }
}
