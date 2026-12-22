using Godot;

namespace Wdid.Presentation;

/// <summary>A verdict as a rubber stamp: one word in a double frame, a little askew, that comes down on the paper and stays.</summary>
public partial class StampView : Control
{
    private const float FallSeconds = 0.22f;
    private const float Tilt = -0.07f;
    private string _word = "";
    private Color _ink;
    private int _size;
    private float _shown = -1f;

    /// <summary>The stamped word (read by the smoke test).</summary>
    public string Word => _word;

    /// <summary>The ink for the <paramref name="tier"/>th of <paramref name="count"/> verdicts, mildest first.</summary>
    public static Color Ink(int tier, int count)
    {
        var bad = count > 1 && tier >= 0 ? tier / (float)(count - 1) : 0f;
        return bad < 0.5f
            ? new Color(0.45f, 0.9f, 0.75f).Lerp(new Color(1f, 0.82f, 0.4f), bad * 2f)
            : new Color(1f, 0.82f, 0.4f).Lerp(new Color(1f, 0.33f, 0.3f), (bad * 2f) - 1f);
    }

    public void Set(string word, Color ink, int size)
    {
        (_word, _ink, _size) = (word.ToUpperInvariant(), ink, size);
        var text = UiSkin.Pixel.GetStringSize(_word, fontSize: size);
        CustomMinimumSize = new Vector2(text.X + (size * 1.4f), (size * 1.9f) + (text.X * -Tilt));
        Fall(0);
    }

    /// <summary>Shows the stamp <paramref name="seconds"/> after it started to come down; true once it lies still.</summary>
    public bool Fall(float seconds)
    {
        var shown = Math.Clamp(seconds / FallSeconds, 0f, 1f);
        if (shown != _shown)
        {
            _shown = shown;
            QueueRedraw();
        }

        return shown >= 1f;
    }

    public override void _Draw()
    {
        if (_word.Length == 0 || _shown <= 0f) return;
        var scale = 1f + ((1f - _shown) * 1.6f);
        var ink = new Color(_ink, _shown);
        DrawSetTransform(Size / 2, Tilt, Vector2.One * scale);
        var text = UiSkin.Pixel.GetStringSize(_word, fontSize: _size);
        var frame = new Rect2(-text / 2, text).GrowIndividual(_size * 0.4f, _size * 0.12f, _size * 0.4f, _size * 0.12f);
        DrawRect(frame, ink, false, _size / 11f);
        DrawRect(frame.Grow(_size / 7f), ink, false, _size / 24f);
        var baseline = ((UiSkin.Pixel.GetAscent(_size) - UiSkin.Pixel.GetDescent(_size)) / 2f);
        DrawString(UiSkin.Pixel, new Vector2(-text.X / 2, baseline), _word, fontSize: _size, modulate: ink);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
