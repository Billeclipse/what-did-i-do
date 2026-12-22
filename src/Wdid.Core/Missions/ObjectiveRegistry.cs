namespace Wdid.Core.Missions;

/// <summary>Maps objective type names to their implementation (the mission counterpart of <c>MiniGameRegistry</c>).</summary>
public sealed class ObjectiveRegistry
{
    private readonly Dictionary<string, IMissionObjective> _objectives = new();

    public IReadOnlyCollection<string> Types => _objectives.Keys;

    public void Register(IMissionObjective objective)
    {
        if (!_objectives.TryAdd(objective.Type, objective))
            throw new ArgumentException($"Objective type '{objective.Type}' is already registered.", nameof(objective));
    }

    public bool TryGet(string type, out IMissionObjective objective) => _objectives.TryGetValue(type, out objective!);

    public IMissionObjective Get(string type) =>
        _objectives.TryGetValue(type, out var o) ? o : throw new KeyNotFoundException($"Unknown objective type '{type}'.");

    /// <summary>The objective types used by the prototype mission.</summary>
    public static ObjectiveRegistry CreateDefault()
    {
        var registry = new ObjectiveRegistry();
        registry.Register(new InteractObjective());
        registry.Register(new HoldItemObjective());
        registry.Register(new ReachZoneObjective());
        registry.Register(new CatchTrainObjective());
        registry.Register(new GiveItemObjective());
        return registry;
    }
}
