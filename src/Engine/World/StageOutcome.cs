namespace KPlat.Engine;

public sealed record StageOutcome(string Name, string Destination = "stay", string? Node = null,
  string? Entry = null, bool Clear = true, bool Results = true, ProgressionGrant? Grant = null,
  bool RepeatReward = false, string Kind = "normal", string? Region = null);
