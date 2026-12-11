namespace KPlat.Engine;

public sealed record WorldNode(string Name, string Region, string Stage, int X, int Y,
  IReadOnlyList<string>? Links = null, bool Unlocked = false, bool Hidden = false,
  string? Condition = null, string? Hint = null, string? Icon = null, int Order = 0, string Kind = "stage");
