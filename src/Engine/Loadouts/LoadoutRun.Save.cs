namespace KPlat.Engine;

public sealed record LoadoutSave(string[] Weapons, string[] Equipment, Dictionary<string, string> Slots,
  Dictionary<string, string> Selected, EffectSave[] Effects, ResourceSave Reserves, LoadoutLedgerSave? Ledger);
public sealed record EffectSave(string Id, string Source, int Remaining, int Uses);

public sealed partial class LoadoutRun {
  public LoadoutSave CaptureSave(bool includeClaims) => new([.. weapons.Order()], [.. equipment.Order()],
    new(slots), new(selected), effects.OrderBy(e => e.Order).Select(e => new EffectSave(e.Id, e.Source, e.Remaining, e.Uses)).ToArray(),
    reserves.CaptureSave(), includeClaims ? ledger.CaptureSave() : null);

  public void RestoreSave(LoadoutSave save, bool includeClaims, string form,
    Func<PlacementClaim, bool> validLoot, Func<DropSave, Box?> dropAnchor) {
    SaveData.Set(weapons, save.Weapons, id => catalog.Weapons?.ContainsKey(id) == true);
    SaveData.Set(equipment, save.Equipment, id => catalog.Equipment?.ContainsKey(id) == true);
    SaveData.Map(slots, save.Slots, (id, gear) => gear is not null && catalog.Equipment?.GetValueOrDefault(gear)?.Slot == id &&
      (equipment.Contains(gear) || progression?.Catalog.Items?.Values.Any(item => item.Equipment == gear) == true));
    SaveData.Map(selected, save.Selected, (id, weapon) => forms.ContainsKey(id) && weapon is not null &&
      (weapon.Length == 0 || catalog.Weapons?.ContainsKey(weapon) == true));
    SaveData.Check(save.Effects is not null && save.Effects.Length <= SaveData.Limit &&
      (save.Ledger is not null) == includeClaims);
    effects.Clear();
    order = 0;
    foreach (var effect in save.Effects) {
      SaveData.Check(effect is not null && effect.Id is not null && catalog.Effects?.ContainsKey(effect.Id) == true &&
        SaveData.Provenance(effect.Source));
      var spec = catalog.Effects![effect.Id];
      SaveData.Check(effect.Remaining >= 0 && effect.Remaining <= spec.Duration + 1 &&
        effect.Uses >= 0 && effect.Uses <= spec.Uses &&
        (spec.Lifetime != "timed" || effect.Remaining > 0) && (spec.Lifetime != "attacks" || effect.Uses > 0));
      effects.Add(new(effect.Id, spec, effect.Source, effect.Remaining, order++, effect.Uses));
    }
    Configure(form);
    reserves.RestoreSave(save.Reserves);
    if (save.Ledger is { } ledgerSave) ledger.RestoreSave(ledgerSave, id => catalog.Pickups?.ContainsKey(id) == true, validLoot, dropAnchor);
  }
}
