namespace KPlat.Engine;

public sealed record DialoguePlacement(string Id, Box Area, string? Npc = null, string? Conversation = null,
  EnvironmentPoint? Feet = null, float Range = 0, int Priority = 0, int? Facing = null, int RequireFacing = 0,
  string? Condition = null, string? Prompt = null, string Activation = "interact");
