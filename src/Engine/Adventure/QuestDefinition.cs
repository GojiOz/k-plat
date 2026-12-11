namespace KPlat.Engine;

public sealed record QuestDefinition(string Name, string Description, IReadOnlyList<QuestObjective> Objectives,
  ProgressionCondition? Prerequisite = null, IReadOnlyList<string>? Scenes = null, ProgressionGrant? Reward = null);
