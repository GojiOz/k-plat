namespace KPlat.Engine;

public sealed record RpgReward(int Experience = 0, IReadOnlyDictionary<string, int>? Items = null, int Currency = 0,
  string? Recruit = null, string Recipient = "controlled");
