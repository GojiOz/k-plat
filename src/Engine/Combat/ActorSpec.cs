namespace KPlat.Engine;

public sealed record ActorSpec(string Team = "enemy", float Width = 48, float Height = 80,
  Box? Hurt = null, string Art = "", TuningPatch? Movement = null, ActorPolicy? Rules = null,
  string Behavior = "stationary", float Sight = 500, float Deaggro = 650, float Range = 120,
  float Roam = 130, bool TurnAtLedge = true, bool TurnAtWall = true,
  string? Attack = null, float Contact = 0, bool Stompable = true,
  Dictionary<string, float>? Resistance = null, BossPhase[]? Phases = null,
  string? Melee = null, string? AirMelee = null, string? Shot = null, string? Charged = null,
  int ChargeTicks = 36, int? Ammo = null, float Stomp = 0, float Bounce = 650,
  float MuzzleX = 30, float MuzzleY = -58, int Score = 0, string? MeleeArt = null, string? ShotArt = null, PhysicalPolicy? Physical = null,
  TraversalPatch? Traversal = null, AbilityLoadout? Abilities = null, string? DropPickup = null);
