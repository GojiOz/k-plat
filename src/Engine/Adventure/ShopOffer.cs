namespace KPlat.Engine;

public sealed record ShopOffer(string Item, int? Buy = null, int? Sell = null, int? Stock = null,
  ProgressionCondition? Condition = null);
