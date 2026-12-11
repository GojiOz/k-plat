namespace KPlat.Engine;

public sealed record LoadoutPolicy(string[]? Weapons = null, string[]? Categories = null,
  string? Default = null, string? Intrinsic = null, bool? Switching = null,
  string[]? Equipment = null, bool? SwitchDuringAttack = null,
  bool? SwitchWhileCarrying = null, bool? SwitchDuringTraversal = null, string[]? EquipmentCategories = null);
