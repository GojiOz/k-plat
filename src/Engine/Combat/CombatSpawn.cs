using System.Numerics;

namespace KPlat.Engine;

public sealed record CombatSpawn(string Id, Vector2 Feet, ActorSpec Spec, ResolvedActorPolicy Policy, Tuning Movement, PhysicalSettings? Physical = null, TraversalSettings? Traversal = null);
