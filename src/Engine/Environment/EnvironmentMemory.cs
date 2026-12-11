namespace KPlat.Engine;

internal sealed record EnvironmentMemory(Dictionary<string, int> Keys, HashSet<string> SpentKeys,
  HashSet<string> Unlocked, HashSet<string> Rewards, HashSet<string> TypedPending);
