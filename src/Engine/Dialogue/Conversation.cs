namespace KPlat.Engine;

public sealed record Conversation(IReadOnlyList<DialogueRoute> Entry, IReadOnlyDictionary<string, DialogueNode> Nodes,
  bool Cancel = true);
