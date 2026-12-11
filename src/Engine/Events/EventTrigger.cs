namespace KPlat.Engine;

public sealed record EventTrigger(string Id, Box Area, string Sequence, string Activation = "interact",
  int Priority = 0, string? Condition = null, string Repeat = "placement", string? Event = null);
