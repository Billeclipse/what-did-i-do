namespace Wdid.Judgment;

/// <summary>
/// One step of a verdict scale: the words a judged score turns into ("The dream barely noticed you").
/// </summary>
/// <param name="Id">Stable id (games key consequences on it).</param>
/// <param name="Below">Scores below this value land in this tier; null on the last tier, which takes everything else.</param>
/// <param name="Title">The verdict in one line.</param>
/// <param name="Text">A sentence or two of explanation.</param>
public sealed record VerdictTier(string Id, double? Below, string Title, string Text);
