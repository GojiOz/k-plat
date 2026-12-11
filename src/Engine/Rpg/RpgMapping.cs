namespace KPlat.Engine;

public sealed record RpgMapping(string Rank, string Target, string Operation = "add", float Coefficient = 1,
  float Offset = 0, int Threshold = 0);
