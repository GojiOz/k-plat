namespace KPlat.Engine;

public sealed record DialogueNpc(string Name, string Sprite, string? Conversation = null, string? Portrait = null,
  int Facing = 1, int Height = 128);
