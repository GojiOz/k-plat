namespace KPlat.Engine;

public sealed record CombatCatalog(Dictionary<string, ActorSpec> Actors, Dictionary<string, MoveSpec> Moves,
  Dictionary<string, ProjectileSpec> Projectiles);
