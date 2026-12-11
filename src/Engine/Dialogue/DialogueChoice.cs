namespace KPlat.Engine;

public sealed record DialogueChoice(string Id, string Label, string? Target = null,
  ProgressionCondition? Condition = null, string? Locked = null, ProgressionGrant? Grant = null, bool Repeat = false, AdventureAction? Action = null);
