using System.Numerics;

namespace KPlat.Engine;

public sealed record FormTarget(Vector2 Size, TraversalSettings? Traversal, CombatSpawn? Combat = null,
  PhysicalSettings? Physical = null, float? MaxHp = null, bool OneHit = false) {
  public float? EffectiveHp(CharacterRun? run) => MaxHp is float max && !OneHit && run?.Rpg is { } rpg
    ? rpg.Resolve("hp", max, 1, 100000) : MaxHp;
}
