namespace KPlat.Engine;



public sealed partial class RpgInventory {
  internal void RestoreSave(Dictionary<string, int> items) {
    counts.Clear();
    SaveData.Check(items is not null && items.Count <= SaveData.Limit && items.Values.All(n => n > 0) &&
      Denial(items) is null);
    Commit(items);
  }
}
