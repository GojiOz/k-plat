namespace KPlat.Engine;

public sealed record EnvironmentSpec(string Kind, string Art, EnvironmentPolicy? Rules = null,
  string Surface = "solid", IReadOnlyList<string>? Teams = null, float Speed = 120, int Dwell = 0,
  string Travel = "pingPong", float Belt = 0, float Traction = 1, float Wind = 0,
  EnvironmentPoint Launch = default, int Cooldown = 30, string Activation = "support",
  int Delay = 30, int? Regenerate = null, float Hp = 1, IReadOnlyList<string>? Hits = null,
  bool SpentSolid = true, float RewardHp = 0, int RewardAmmo = 0, int RewardScore = 0,
  string Mode = "momentary", bool ConsumeKey = true, float Damage = 1, string DamageType = "hazard",
  bool Lethal = false, float KnockX = 180, float KnockY = 240,
  int Warning = 30, int Active = 30, int Recovery = 60, bool AcceptProps = false, float MinMass = 0, string? RewardPickup = null);
