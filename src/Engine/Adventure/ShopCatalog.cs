using System.Collections.Frozen;

namespace KPlat.Engine;

public sealed record ShopCatalog(IReadOnlyDictionary<string, ShopDefinition> Shops, bool Available = true) {
  public ShopCatalog Freeze() => this with {
    Shops = Shops.ToFrozenDictionary(p => p.Key, p => p.Value with {
      Offers = p.Value.Offers.ToFrozenDictionary(o => o.Key, o => o.Value with {
        Condition = o.Value.Condition is { } condition ? WorldCatalog.Condition(condition) : null
      }, StringComparer.Ordinal)
    }, StringComparer.Ordinal)
  };
}
