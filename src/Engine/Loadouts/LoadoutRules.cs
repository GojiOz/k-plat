namespace KPlat.Engine;

public sealed record LoadoutRules(bool? Available = null, bool? Enabled = null, bool? ShowHud = null,
  bool? ShowWeapon = null, bool? ShowEffects = null, bool? ShowEquipment = null, bool? ShowSelector = null,
  string[]? BlockedWeapons = null, string[]? BlockedEquipment = null, string[]? BlockedEffects = null);
