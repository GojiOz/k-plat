namespace KPlat.Engine;

public sealed record CombatRulesPatch(bool? Enabled = null, ActorPolicy? Player = null, ActorPolicy? Enemies = null,
  string? Death = null, int? Lives = null, bool? Checkpoints = null, int? SpawnIframes = null,
  bool? HealthHud = null, bool? LivesHud = null, bool? ChargeHud = null, bool? AmmoHud = null,
  bool? ScoreHud = null, bool? BossHud = null);
