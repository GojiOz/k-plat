namespace KPlat.Engine;

public sealed record LoadoutPickupSpec(string? Weapon = null, string? Equipment = null,
  string? Effect = null, string? Reserve = null, string? AbilityPool = null, int Amount = 0,
  float Health = 0, int Lives = 0, int Score = 0, string? Form = null, string? Ability = null,
  bool ConsumeOnFailure = false, bool RefillDuplicate = false, int RenewTicks = 0, bool ActivateForm = false, string? Renew = null, RpgReward? Rpg = null);
