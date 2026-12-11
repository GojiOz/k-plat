namespace KPlat.Engine;

public sealed class ShopRun(ShopCatalog catalog) {
  private readonly Dictionary<string, int> purchased = new(StringComparer.Ordinal);
  public ShopCatalog Catalog { get; } = catalog;

  public Dictionary<string, int> CaptureSave() => purchased.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary();

  public string? Denial(string shop, string offer, bool sell, int quantity, NarrativeRun narrative, WorldRun? world,
    SceneInstance scene, Motor actor, PartyRun? party) {
    if (!Catalog.Available || actor.Character is not { } character || character.Rpg is not { Enabled: true, Catalog.Inventory: true } member ||
        party is not null && (party.Active.Character != character || !party.Eligible(scene, party.Active)))
      return "Inventory and currency are unavailable.";
    if (Catalog.Shops.GetValueOrDefault(shop)?.Offers.GetValueOrDefault(offer) is not { } row)
      return "Unknown shop offer.";
    if (!narrative.Evaluate(world, row.Condition, scene, actor, party)) return "Offer requirements are unmet.";
    var item = member.Catalog.Items![row.Item];
    int? price = sell ? row.Sell : row.Buy;
    if (price is null || sell && item.Category is ("key" or "equipment")) return "This trade is unavailable.";
    if (quantity < 1 || quantity > item.Stack) return "Invalid quantity.";
    if (!sell && Remaining(shop, offer) < quantity) return "Not enough stock.";
    if (!sell && item.Equipment is { } gear) {
      if (member.Inventory.Count(row.Item) > 0 || character.Loadout?.OwnsEquipment(gear) == true ||
          party?.Members.Any(m => m.Character.Rpg?.Inventory.Count(row.Item) > 0 ||
            m.Character.Loadout?.OwnsEquipment(gear) == true) == true)
        return "This equipment is already owned.";
      if (character.Loadout?.CanEquip(character.Form, gear) != true) return "This member cannot use that equipment.";
    }
    long total = (long)price.Value * quantity;
    if (total > member.Catalog.CurrencyCap) return "Total exceeds the currency limit.";
    return member.Run.Denial(character, Reward(row, sell, quantity, (int)total), party, scene);
  }

  public int? Remaining(string shop, string offer) =>
    Catalog.Shops[shop].Offers[offer].Stock - purchased.GetValueOrDefault($"{shop}/{offer}");

  public void RestoreSave(Dictionary<string, int> save) => SaveData.Map(purchased, save, (path, count) => {
    var parts = path.Split('/');
    return parts.Length == 2 && Catalog.Shops.GetValueOrDefault(parts[0])?.Offers.GetValueOrDefault(parts[1])?.Stock is int stock &&
      count > 0 && count <= stock;
  });

  private static RpgReward Reward(ShopOffer offer, bool sell, int quantity, int total) =>
    new(Currency: sell ? total : -total, Items: new Dictionary<string, int> { [offer.Item] = sell ? -quantity : quantity });

  public string? Trade(string shop, string offer, bool sell, int quantity, NarrativeRun narrative, WorldRun? world,
    SceneInstance scene, Motor actor, PartyRun? party) {
    if (Denial(shop, offer, sell, quantity, narrative, world, scene, actor, party) is { } denial) return denial;
    var row = Catalog.Shops[shop].Offers[offer];
    string key = $"{shop}/{offer}";
    int total = (sell ? row.Sell : row.Buy)!.Value * quantity;
    var character = actor.Character!;
    character.Rpg!.Run.Commit(character, Reward(row, sell, quantity, total), party, $"shop:{key}", true, scene);
    if (!sell && row.Stock.HasValue) purchased[key] = purchased.GetValueOrDefault(key) + quantity;
    return null;
  }
}
