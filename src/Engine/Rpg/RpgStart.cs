namespace KPlat.Engine;

public sealed record RpgStart(int Level = 1, IReadOnlyDictionary<string, int>? Ranks = null);
