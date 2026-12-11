namespace KPlat.Engine;

public sealed record RpgRank(string Name, string Description = "", string Kind = "attribute",
  int Min = 0, int Max = 10, int Initial = 0, int Automatic = 0, int Cost = 1, int Order = 0,
  IReadOnlyDictionary<string, int>? Requires = null, IReadOnlyList<int>? Costs = null);
