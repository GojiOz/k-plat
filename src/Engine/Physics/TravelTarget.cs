using System.Numerics;

namespace KPlat.Engine;

public sealed record TravelTarget(SceneInstance Scene, Vector2 Size, TraversalSettings? Traversal, CombatSpawn? Spawn = null,
  PhysicalSettings? Physical = null, bool Rebuilt = false);
