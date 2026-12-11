namespace KPlat.Engine;

public sealed record WeaponSpec(string Name, string Category, bool ReplaceMelee = false,
  bool ReplaceRanged = false, string? Melee = null, string? AirMelee = null, string? Shot = null,
  string? Charged = null, string? Special = null, int ChargeTicks = 30, string? Reserve = null,
  bool LegacyCost = false, float? MuzzleX = null, float? MuzzleY = null, string? Icon = null,
  Dictionary<AbilityAction, string>? Actions = null);
