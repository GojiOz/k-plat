namespace KPlat.Engine;

public sealed record DialogueNode(string Text, string Speaker = "narrator", string? Name = null, string? Portrait = null,
  string? Side = null, IReadOnlyList<DialogueRoute>? Next = null, IReadOnlyList<DialogueChoice>? Choices = null,
  ProgressionGrant? Grant = null, bool Repeat = false, AdventureAction? Action = null);
