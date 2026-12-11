namespace KPlat.Engine;

public sealed record NarrativeSave(Dictionary<string, int> Visits, Dictionary<string, int> NpcVisits, string[] Seen, string[] Choices,
  string[] Flags, Dictionary<string, int> Counters, string[] Claims);
