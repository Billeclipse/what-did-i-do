namespace Wdid.Judgment;

/// <summary>
/// Everything a rule may look at: the action being judged, the history before it, and a game-defined context.
/// Bundled so the rule signature never has to change when new inputs are added.
/// </summary>
/// <typeparam name="TContext">Game-specific context (e.g. "what is normal right now").</typeparam>
/// <param name="Action">The action being judged.</param>
/// <param name="History">The log (may already contain <paramref name="Action"/>); window rules query it.</param>
/// <param name="Context">Game-specific context.</param>
public sealed record JudgmentInput<TContext>(ActionRecord Action, ActionLog History, TContext Context);
