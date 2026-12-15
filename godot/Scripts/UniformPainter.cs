using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Draws a role's uniform in code on top of a body (top-down): the waiter's white apron with its neck strap, the
/// conductor's navy cap with a gold brim on the side the wearer faces. Any other role gets a coloured armband, so a role
/// added in data is still visible before it gets its own shape. The same shapes mark the player, the real staff, the
/// uniform spots and the HUD badge, so "who wears what" reads the same everywhere. Draws with primitives only: no
/// allocation.
/// </summary>
public sealed class UniformPainter
{
    public const string Waiter = "waiter";
    public const string Conductor = "conductor";

    private static readonly Color Apron = new(0.97f, 0.95f, 0.88f);
    private static readonly Color ApronEdge = new(0.25f, 0.2f, 0.15f);
    private static readonly Color Cap = new(0.12f, 0.16f, 0.38f);
    private static readonly Color Brim = new(0.98f, 0.8f, 0.25f);
    private static readonly Color Band = new(0.85f, 0.35f, 0.75f);

    /// <summary>The colour that stands for a role (rings, badge outline).</summary>
    public static Color Accent(string roleId) => roleId switch
    {
        Waiter => Apron,
        Conductor => Brim,
        _ => Band,
    };

    /// <summary>Draws the uniform of role <paramref name="roleId"/> on a body of <paramref name="radius"/> pixels at <paramref name="centre"/>.</summary>
    public void Draw(CanvasItem canvas, string roleId, Vector2 centre, Vector2 facing, float radius, float alpha = 1f)
    {
        var s = radius / 10f;
        switch (roleId)
        {
            case Waiter:
                DrawApron(canvas, centre, s, alpha);
                break;
            case Conductor:
                DrawCap(canvas, centre, facing, s, alpha);
                break;
            default:
                canvas.DrawArc(centre, radius * 0.75f, -0.6f, 0.6f, 8, new Color(Band, alpha), 3f * s);
                break;
        }
    }

    /// <summary>
    /// Draws a uniform fitted to an RPG Urban Pack walker whose body centre is at <paramref name="body"/> (2× art): the
    /// apron over the torso and legs, the cap on the head. Used on the player and on real staff.
    /// </summary>
    public void DrawWorn(CanvasItem canvas, string roleId, Vector2 body, Vector2 facing, float alpha = 1f)
    {
        switch (roleId)
        {
            case Waiter:
                DrawApron(canvas, body + new Vector2(0, 2f), 1.1f, alpha);
                break;
            case Conductor:
                DrawWornCap(canvas, body, facing, alpha);
                break;
            default:
                Draw(canvas, roleId, body, facing, 10f, alpha);
                break;
        }
    }

    /// <summary>
    /// The cap on a walker's head, seen at the map's three-quarter angle: a navy crown over the hair, a gold band, and
    /// the brim on the side the wearer faces (none seen from behind).
    /// </summary>
    private static void DrawWornCap(CanvasItem canvas, Vector2 body, Vector2 facing, float alpha)
    {
        var crown = new Rect2(body + new Vector2(-8f, -16f), new Vector2(16f, 7f));
        canvas.DrawRect(crown, new Color(Cap, alpha));
        canvas.DrawRect(new Rect2(crown.Position.X, crown.End.Y - 2f, crown.Size.X, 2f), new Color(Brim, alpha));
        canvas.DrawRect(crown, new Color(0, 0, 0, 0.6f * alpha), false, 1f);
        var up = Math.Abs(facing.Y) >= Math.Abs(facing.X) && facing.Y < 0;
        if (up) return;
        var side = Math.Abs(facing.X) > Math.Abs(facing.Y) ? Math.Sign(facing.X) : 0;
        var brim = side == 0 ? new Rect2(crown.Position.X - 1f, crown.End.Y, 18f, 2f)
            : new Rect2(side > 0 ? crown.GetCenter().X : crown.Position.X - 5f, crown.End.Y, 13f, 2f);
        canvas.DrawRect(brim, new Color(Cap.Darkened(0.3f), alpha));
        canvas.DrawRect(new Rect2(crown.GetCenter().X - 1.5f + (side * 4f), crown.Position.Y + 1.5f, 3f, 3f), new Color(Brim, alpha)); // badge
    }

    /// <summary>The apron: a bib and a wider skirt over the lower body, a strap round the neck.</summary>
    private static void DrawApron(CanvasItem canvas, Vector2 c, float s, float alpha)
    {
        var fill = new Color(Apron, alpha);
        var edge = new Color(ApronEdge, 0.8f * alpha);
        var bib = new Rect2(c + (new Vector2(-3.5f, -3f) * s), new Vector2(7f, 4f) * s);
        var skirt = new Rect2(c + (new Vector2(-5.5f, 0.5f) * s), new Vector2(11f, 7.5f) * s);
        canvas.DrawRect(skirt, fill);
        canvas.DrawRect(bib, fill);
        canvas.DrawRect(skirt, edge, false, 1f);
        canvas.DrawLine(c + (new Vector2(-3.5f, -3f) * s), c + (new Vector2(-1.5f, -7f) * s), fill, 1.5f * s);
        canvas.DrawLine(c + (new Vector2(3.5f, -3f) * s), c + (new Vector2(1.5f, -7f) * s), fill, 1.5f * s);
        canvas.DrawLine(c + (new Vector2(-5.5f, 1.5f) * s), c + (new Vector2(5.5f, 1.5f) * s), edge, 1f); // the tie at the waist
    }

    /// <summary>The cap: a navy crown on the head with a gold brim towards where the wearer looks.</summary>
    private static void DrawCap(CanvasItem canvas, Vector2 c, Vector2 facing, float s, float alpha)
    {
        var f = facing.LengthSquared() > 1e-6f ? facing.Normalized() : Vector2.Up;
        var side = new Vector2(-f.Y, f.X);
        // Small enough that the wearer's mood colour still shows all round it.
        var crown = c - (f * 1f * s);
        canvas.DrawCircle(crown, 4.6f * s, new Color(Cap, alpha));
        canvas.DrawArc(crown, 4.6f * s, 0, Mathf.Tau, 16, new Color(Brim, 0.9f * alpha), 1.1f * s);
        var brim = c + (f * 4.4f * s);
        canvas.DrawLine(brim - (side * 4.6f * s), brim + (side * 4.6f * s), new Color(Brim, alpha), 2.4f * s);
        canvas.DrawCircle(crown, 1.2f * s, new Color(Brim, alpha)); // the badge on top
    }
}
