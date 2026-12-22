namespace Wdid.Core.Events;

/// <summary>
/// A shocked witness (<paramref name="WitnessId"/>) alerted a nearby Projection, which gained <paramref name="Amount"/>
/// suspicion without having perceived the act itself. Published so presentation and tuning tools can show why someone
/// who saw nothing is suddenly wary.
/// </summary>
public sealed record AlarmRaised(long Tick, string NpcId, string WitnessId, float Amount, float SuspicionAfter) : IWorldEvent;
