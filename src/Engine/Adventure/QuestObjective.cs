namespace KPlat.Engine;

public sealed record QuestObjective(string Id, string Text, ProgressionCondition Condition, bool Latch = false);
