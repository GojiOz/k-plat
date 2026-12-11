namespace KPlat.Engine;

public sealed record RpgDefeat(int Experience = 0, bool Renewable = false, string Recipient = "credited",
  IReadOnlyDictionary<string, int>? Items = null, int Currency = 0);
