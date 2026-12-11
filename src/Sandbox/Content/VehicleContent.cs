using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record VehicleContent(string Name, string Art, float Width, float Height,
  ActorPolicy? Health = null, VehiclePolicy? Policy = null, TuningPatch? Movement = null,
  TraversalPatch? Traversal = null, string Behavior = "stationary", float Roam = 130,
  string? Melee = null, string? Shot = null, int? Ammo = null, string? DropPickup = null, AbilityLoadout? Abilities = null);
