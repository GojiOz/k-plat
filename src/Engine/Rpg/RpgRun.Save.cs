namespace KPlat.Engine;

public sealed record RpgRunSave(int Currency, string[] Claims, Dictionary<string, int> Items,
  Dictionary<string, string> Equipment);

public sealed partial class RpgRun {
  public RpgRunSave CaptureSave(Func<CharacterRun, string> identify) =>
    new(Currency, [.. claims.Order()], shared.Counts.ToDictionary(), equipment.Where(p => EquipmentOwner(p.Key) == p.Value).ToDictionary(p => p.Key, p => identify(p.Value)));

  public void RestoreSave(RpgRunSave save, IReadOnlyDictionary<string, CharacterRun> members, Func<string, bool> validClaim) {
    SaveData.Check(save.Currency >= 0 && save.Currency <= Catalog.CurrencyCap);
    Currency = save.Currency;
    SaveData.Set(claims, save.Claims, validClaim);
    SaveData.Check(Catalog.SharedInventory || save.Items?.Count == 0);
    shared.RestoreSave(save.Items);
    SaveData.Check(save.Equipment is not null && save.Equipment.Count <= SaveData.Limit);
    SaveData.Check(Catalog.SharedInventory || save.Equipment.Count == 0);
    equipment.Clear();
    foreach (var (id, owner) in save.Equipment) {
      SaveData.Check(owner is not null && members.TryGetValue(owner, out _) &&
        Catalog.Items?.GetValueOrDefault(id)?.Equipment is { } gear &&
        members[owner].Rpg!.Inventory.Count(id) > 0 && members[owner].Loadout?.IsEquipped(gear) == true);
      equipment.Add(id, members[owner]);
    }
    foreach (var (id, item) in Catalog.Items ?? new Dictionary<string, RpgItem>()) {
      if (item.Equipment is not { } gear) continue;
      foreach (var member in members.Values.Where(m => m.Loadout?.IsEquipped(gear) == true && !m.Loadout.OwnsEquipment(gear)))
        SaveData.Check(member.Rpg!.Inventory.Count(id) > 0 && (!Catalog.SharedInventory || EquipmentOwner(id) == member));
    }
  }
}
