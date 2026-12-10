using System.Numerics;

namespace KPlat.Engine;

public sealed record FormTarget(Vector2 Size, TraversalSettings? Traversal, CombatSpawn? Combat = null,
  PhysicalSettings? Physical = null, float? MaxHp = null);
