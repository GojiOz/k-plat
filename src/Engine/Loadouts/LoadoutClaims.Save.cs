namespace KPlat.Engine;

public sealed record LoadoutLedgerSave(PlacementClaim[] Claims, DropSave[] Drops);
public sealed record DropSave(string Scene, string Id, string Pickup);

public sealed partial class LoadoutClaims {
  internal LoadoutLedgerSave CaptureSave() => new(
    Claims.Where(p => p.Value == long.MaxValue && !Renewals.ContainsKey(p.Key)).Select(p => p.Key).Select(k => new PlacementClaim(k.Scene, k.Marker)).ToArray(),
    Drops.Where(p => Claims.GetValueOrDefault((p.Key.Scene, $"drop/{p.Key.Actor}")) != long.MaxValue ||
      Renewals.ContainsKey((p.Key.Scene, $"drop/{p.Key.Actor}"))).Select(p => new DropSave(p.Key.Scene, p.Key.Actor, p.Value.Pickup)).ToArray());

  internal void RestoreSave(LoadoutLedgerSave save, Func<string, bool> pickup, Func<PlacementClaim, bool> validClaim, Func<DropSave, Box?> dropAnchor) {
    SaveData.Check(save.Claims is not null && save.Claims.Length <= SaveData.Limit &&
      save.Drops is not null && save.Drops.Length <= SaveData.Limit);
    Claims.Clear();
    Renewals.Clear();
    Drops.Clear();
    foreach (var claim in save.Claims)
      SaveData.Check(claim is not null && SaveData.Provenance(claim.Scene) && SaveData.Provenance(claim.Id) && validClaim(claim) &&
        Claims.TryAdd((claim.Scene, claim.Id), long.MaxValue));
    foreach (var drop in save.Drops)
      SaveData.Check(drop is not null && SaveData.Provenance(drop.Scene) && SaveData.Provenance(drop.Id) &&
        drop.Pickup is not null && pickup(drop.Pickup) && dropAnchor(drop) is { } area &&
        !Claims.ContainsKey((drop.Scene, $"drop/{drop.Id}")) &&
        Drops.TryAdd((drop.Scene, drop.Id), new(drop.Id, area, drop.Pickup, Origin: "drop")));
  }
}
