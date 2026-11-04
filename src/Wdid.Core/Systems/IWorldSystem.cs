namespace Wdid.Core.Systems;

/// <summary>
/// One step of the per-tick pipeline (ECS-lite): systems are stateless logic over plain data in
/// <see cref="WorldContext.State"/>, run in a fixed order by <c>World</c>.
/// </summary>
public interface IWorldSystem
{
    void Update(WorldContext ctx);
}
