using Godot;

namespace Wdid.Presentation.Tests.Spike;

/// <summary>
/// One Kenney sprite sheet of 16 × 16 tiles (G0 art spike): turns a tile index (row-major, as in docs/art-inventory.md)
/// into its source rectangle, so the spike can name sprites by the same numbers the inventory uses.
/// </summary>
/// <param name="Texture">The sheet.</param>
/// <param name="Step">Pixels from one tile to the next: 16 without spacing, 17 with Kenney's 1 px spacing.</param>
/// <param name="Columns">Tiles per row.</param>
public sealed record SpikeSheet(Texture2D Texture, int Step, int Columns)
{
    public static SpikeSheet Load(string path, int step, int columns) => new(GD.Load<Texture2D>(path), step, columns);

    public Rect2 Region(int index) => new((index % Columns) * Step, (index / Columns) * Step, 16, 16);

    /// <summary>Draws tile <paramref name="index"/> into <paramref name="dest"/> (screen size decides the zoom).</summary>
    public void Draw(CanvasItem canvas, int index, Rect2 dest, Color? modulate = null, bool flip = false)
    {
        var src = Region(index);
        if (flip) dest = new Rect2(dest.Position.X + dest.Size.X, dest.Position.Y, -dest.Size.X, dest.Size.Y);
        canvas.DrawTextureRectRegion(Texture, dest, src, modulate ?? Colors.White);
    }
}
