namespace Wdid.Core.MiniGames;

/// <summary>
/// Device-independent mini-game input: press/release of the action button, or choosing a symbol.
/// Each mini-game interprets it its own way.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Symbol">Symbol index for <see cref="MiniGameInputKind.Symbol"/> (0-based).</param>
public sealed record MiniGameInput(MiniGameInputKind Kind, int Symbol = 0)
{
    public static MiniGameInput Press { get; } = new(MiniGameInputKind.Press);
    public static MiniGameInput Release { get; } = new(MiniGameInputKind.Release);
    public static MiniGameInput Choose(int symbol) => new(MiniGameInputKind.Symbol, symbol);
}
