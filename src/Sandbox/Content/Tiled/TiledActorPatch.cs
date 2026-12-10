using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record TiledActorPatch(ActorPolicy? Rules, TuningPatch? Movement,
  PhysicalPolicy? Physical, TraversalPatch? Traversal);
