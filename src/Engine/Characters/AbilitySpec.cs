namespace KPlat.Engine;

public sealed record AbilitySpec(AbilityAction Action, Dictionary<string, int>? Cost = null,
  Dictionary<string, int>? Drain = null, int Cooldown = 0, int Charges = 0, int Recharge = 0,
  bool ChargeOnSupport = false, bool ChargeOnDeath = false, bool ChargeOnCheckpoint = false);
