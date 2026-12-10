namespace KPlat.Engine;

public sealed record ActorPlacement(string Id, string Actor, float X, float Y,
  ActorPolicy? Rules = null, TuningPatch? Movement = null, PhysicalPolicy? Physical = null, TraversalPatch? Traversal = null);
