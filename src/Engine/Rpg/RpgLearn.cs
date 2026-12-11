namespace KPlat.Engine;

public sealed record RpgLearn(string Name, string Kind, string Target, int Level = 1, int Cost = 0,
  IReadOnlyDictionary<string, int>? Requires = null, string? Prior = null);
