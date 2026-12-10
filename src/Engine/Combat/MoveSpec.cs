namespace KPlat.Engine;

public sealed record MoveSpec(int Startup = 0, int Active = 1, int Recovery = 12, int Cooldown = 0,
  string Restriction = "any", float Damage = 1, string DamageType = "impact",
  Box? Volume = null, string? Projectile = null, string? Chain = null, string Targets = "opponents",
  int AmmoCost = 0, float KnockX = 220, float KnockY = 180, int HitStop = 0,
  bool Repeat = false);
