namespace KPlat.Engine;

public sealed record CombatCourse(ActorPlacement[] Actors, CheckpointSpec[]? Checkpoints = null,
  PickupSpec[]? Pickups = null, Box? Goal = null);
