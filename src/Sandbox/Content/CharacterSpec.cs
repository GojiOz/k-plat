using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record CharacterSpec(string Name, string BaseForm, string[] Forms, string? StartingForm = null,
  string[]? UnlockedForms = null, string[]? UnlockedAbilities = null, Dictionary<string, PoolSpec>? Pools = null,
  string? Portrait = null, bool RetainOnDeath = false, LoadoutPolicy? Loadout = null,
  string[]? StartingWeapons = null, string[]? StartingEquipment = null);
