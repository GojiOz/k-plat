namespace KPlat.Engine;

public sealed partial class RpgInventory(RpgCatalog catalog) {
  private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);
  public int UsedSlots => counts.Count;
  public int? Slots => catalog.Slots;
  public IEnumerable<KeyValuePair<string, int>> Counts => counts.OrderBy(p => p.Key, StringComparer.Ordinal);

  internal void Commit(IReadOnlyDictionary<string, int>? delta) {
    foreach (var (id, amount) in delta ?? new Dictionary<string, int>()) {
      int next = Count(id) + amount;
      if (next == 0) counts.Remove(id);
      else counts[id] = next;
    }
  }

  public int Count(string id) => counts.GetValueOrDefault(id);

  public string? Denial(IReadOnlyDictionary<string, int>? delta) {
    if (delta is null) return null;
    int slots = counts.Count;
    foreach (var (id, change) in delta.OrderBy(p => p.Key, StringComparer.Ordinal)) {
      if (catalog.Items?.TryGetValue(id, out var item) != true) return $"Unknown item '{id}'.";
      if (change < 0 && item!.Equipment is not null) return "Equipment cannot be removed from inventory.";
      int old = Count(id);
      long next = (long)old + change;
      if (next < 0) return $"Insufficient '{id}'.";
      if (next > item!.Stack) return $"Stack limit reached for {item.Name}.";
      if (old == 0 && next > 0) slots++;
      if (old > 0 && next == 0) slots--;
    }
    return catalog.Slots is int limit && slots > limit ? $"Inventory is full ({limit} slots)." : null;
  }
}
