namespace KPlat.Engine;

public sealed record ShopDefinition(string Name, IReadOnlyDictionary<string, ShopOffer> Offers);
