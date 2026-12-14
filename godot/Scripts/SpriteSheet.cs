using Godot;

namespace Wdid.Presentation;

/// <summary>
/// One Kenney sheet of 16 × 16 tiles. Exists so the views name sprites by the same row-major index that
/// docs/art-inventory.md lists, instead of pixel rectangles.
/// </summary>
/// <param name="Texture">The sheet.</param>
/// <param name="Step">Pixels from one tile to the next: 16 without spacing, 17 with Kenney's 1 px spacing.</param>
/// <param name="Columns">Tiles per row.</param>
public sealed record SpriteSheet(Texture2D Texture, int Step, int Columns)
{
    public static SpriteSheet Load(string path, int step, int columns) => new(GD.Load<Texture2D>(path), step, columns);

    public Rect2 Region(int index) => new((index % Columns) * Step, (index / Columns) * Step, 16, 16);

    /// <summary>Draws tile <paramref name="index"/> into <paramref name="dest"/> (the destination size sets the zoom).</summary>
    public void Draw(CanvasItem canvas, int index, Rect2 dest, Color? modulate = null, bool flip = false)
    {
        if (flip) dest = new Rect2(dest.Position.X + dest.Size.X, dest.Position.Y, -dest.Size.X, dest.Size.Y);
        canvas.DrawTextureRectRegion(Texture, dest, Region(index), modulate ?? Colors.White);
    }
}
