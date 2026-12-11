namespace KPlat.Engine;

public sealed record DialogueRoute(string Target, ProgressionCondition? Condition = null);
