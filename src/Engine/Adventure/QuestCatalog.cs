using System.Collections.Frozen;

namespace KPlat.Engine;

public sealed record QuestCatalog(IReadOnlyDictionary<string, QuestDefinition> Quests, bool Available = true,
  bool Journal = false, IReadOnlyList<string>? Flags = null, IReadOnlyList<string>? Counters = null) {
  public QuestCatalog Freeze() => this with {
    Flags = WorldCatalog.List(Flags), Counters = WorldCatalog.List(Counters),
    Quests = Quests.ToFrozenDictionary(p => p.Key, p => p.Value with {
      Scenes = WorldCatalog.List(p.Value.Scenes),
      Prerequisite = p.Value.Prerequisite is { } condition ? WorldCatalog.Condition(condition) : null,
      Reward = WorldCatalog.Grant(p.Value.Reward),
      Objectives = Array.AsReadOnly(p.Value.Objectives.Select(o => o with {
        Condition = WorldCatalog.Condition(o.Condition)
      }).ToArray())
    }, StringComparer.Ordinal)
  };
}
