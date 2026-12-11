namespace KPlat.Engine;

public sealed record ResourceSave(string[] Owned, Dictionary<string, PoolSave> Pools,
  Dictionary<string, ChargeSave> Abilities);
public sealed record PoolSave(int Value, int Delay);
public sealed record ChargeSave(int Charges, int Cooldown, int Recharge);

public sealed partial class AbilityResources {
  public ResourceSave CaptureSave() => new([.. owned.Order()],
    pools.ToDictionary(p => p.Key, p => new PoolSave(p.Value.Value, p.Value.Delay)),
    abilities.ToDictionary(p => p.Key, p => new ChargeSave(p.Value.Charges, p.Value.Cooldown, p.Value.UntilCharge)));

  public void RestoreSave(ResourceSave save) {
    SaveData.Check(save is not null && save.Pools?.Count == pools.Count && save.Abilities?.Count == abilities.Count);
    SaveData.Set(owned, save.Owned, abilities.ContainsKey);
    foreach (var (id, pool) in pools) {
      SaveData.Check(save.Pools.TryGetValue(id, out var value) && value is not null &&
        value.Value >= 0 && value.Value <= pool.Capacity && value.Delay >= 0 && value.Delay <= pool.Spec.Delay);
      pool.Value = value!.Value;
      pool.Delay = value.Delay;
    }
    foreach (var (id, ability) in abilities) {
      SaveData.Check(save.Abilities.TryGetValue(id, out var value) && value is not null &&
        value.Charges >= 0 && value.Charges <= ability.Spec.Charges && value.Cooldown >= 0 &&
        value.Cooldown <= ability.Spec.Cooldown + 1 && value.Recharge >= 0 && value.Recharge <= ability.Spec.Recharge &&
        (value.Recharge == 0 || value.Charges < ability.Spec.Charges));
      ability.Charges = value!.Charges;
      ability.Cooldown = value.Cooldown;
      ability.UntilCharge = value.Recharge;
    }
  }
}
