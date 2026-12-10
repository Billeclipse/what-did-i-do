using System.Globalization;
using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// HUD badge for the role the player wears: the uniform (same shape as on the map), the role's name, and — while someone
/// waits to be served — the seconds left, red once it is urgent. Hidden while the player is only themselves. Reads
/// <see cref="RoleReadout"/> only; the countdown text is rebuilt only when the whole second changes, so an ordinary frame
/// allocates nothing.
/// </summary>
public partial class RoleBadge : Control
{
    private static readonly Color Panel = new(0.05f, 0.05f, 0.1f, 0.85f);
    private static readonly Color Text = new(0.95f, 0.95f, 1f);
    private static readonly Color Waiting = new(1f, 0.82f, 0.3f);
    private static readonly Color Late = new(1f, 0.35f, 0.3f);

    private readonly UniformPainter _uniforms = new();
    private RoleReadout? _roles;
    private Font? _font;
    private string _duty = "";
    private int _dutyKey = int.MinValue;
    private object? _keyRole;

    /// <summary>What the badge says right now, e.g. "Waiter" or "Waiter · serve in 5 s" ("" when hidden; read by tests).</summary>
    public string Caption { get; private set; } = "";

    public void Bind(RoleReadout roles)
    {
        _roles = roles;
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

        QueueRedraw();
    }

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
