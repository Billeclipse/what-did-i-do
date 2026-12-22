namespace Wdid.Core.Config;

/// <summary>Totem: a sequence of symbols flashes, repeat it.</summary>
public sealed record TotemConfig
{
    public required int SymbolCount { get; init; }
    public required int MinLength { get; init; }
    public required int MaxLength { get; init; }
    public required float FlashSeconds { get; init; }
    public required float GapSeconds { get; init; }
    public required float InputTimeLimitSeconds { get; init; }
}
