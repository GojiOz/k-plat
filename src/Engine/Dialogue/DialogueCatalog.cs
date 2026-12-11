using System.Collections.Frozen;

namespace KPlat.Engine;

public sealed record DialogueCatalog(IReadOnlyDictionary<string, Conversation> Conversations,
  IReadOnlyDictionary<string, DialogueNpc>? Npcs = null, IReadOnlyDictionary<string, string>? Portraits = null,
  IReadOnlyList<string>? Flags = null, IReadOnlyList<string>? Counters = null, bool Available = true, bool Enabled = true,
  IReadOnlyDictionary<string, ProgressionCondition>? Conditions = null) {
  public DialogueCatalog Freeze() => this with {
    Conditions = Conditions?.ToFrozenDictionary(c => c.Key, c => WorldCatalog.Condition(c.Value), StringComparer.Ordinal),
    Flags = WorldCatalog.List(Flags), Counters = WorldCatalog.List(Counters),
    Npcs = Npcs?.ToFrozenDictionary(StringComparer.Ordinal),
    Portraits = Portraits?.ToFrozenDictionary(StringComparer.Ordinal),
    Conversations = Conversations.ToFrozenDictionary(p => p.Key, p => p.Value with {
      Entry = FreezeRoutes(p.Value.Entry)!,
      Nodes = p.Value.Nodes.ToFrozenDictionary(n => n.Key, n => n.Value with {
        Next = FreezeRoutes(n.Value.Next), Grant = WorldCatalog.Grant(n.Value.Grant),
        Choices = n.Value.Choices is { } choices ? Array.AsReadOnly(choices.Select(c => c with {
          Condition = c.Condition is null ? null : WorldCatalog.Condition(c.Condition), Grant = WorldCatalog.Grant(c.Grant)
        }).ToArray()) : null
      }, StringComparer.Ordinal)
    }, StringComparer.Ordinal)
  };

  private static IReadOnlyList<DialogueRoute>? FreezeRoutes(IReadOnlyList<DialogueRoute>? routes) =>
    routes is null ? null : Array.AsReadOnly(routes.Select(route => route.Condition is { } condition
      ? route with { Condition = WorldCatalog.Condition(condition) } : route).ToArray());
}
