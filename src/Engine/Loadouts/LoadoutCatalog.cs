namespace KPlat.Engine;

public sealed record LoadoutCatalog(Dictionary<string, WeaponSpec>? Weapons = null,
  Dictionary<string, PoolSpec>? Reserves = null, Dictionary<string, EquipmentSpec>? Equipment = null,
  Dictionary<string, PowerEffectSpec>? Effects = null, Dictionary<string, LoadoutPickupSpec>? Pickups = null);
