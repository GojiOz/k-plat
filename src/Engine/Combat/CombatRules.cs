namespace KPlat.Engine;

public sealed record CombatRules(bool Enabled, string Death, int Lives, bool Checkpoints, int SpawnIframes,
  bool HealthHud, bool LivesHud, bool ChargeHud, bool AmmoHud, bool ScoreHud, bool BossHud,
  IReadOnlyDictionary<string, string> Sources);
