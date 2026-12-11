namespace KPlat.Engine;

public sealed record WorldMarker(string Id, Box Area, string Kind, string Target, string Activation = "overlap",
  int Priority = 0, string? Condition = null, string? Hint = null, bool Goal = false, string? Boss = null);
