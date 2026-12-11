using System.Collections.Frozen;

namespace KPlat.Engine;

public sealed record EventCatalog(IReadOnlyDictionary<string, EventSequence> Sequences, bool Available = true,
  bool Enabled = true, IReadOnlyList<string>? Flags = null, IReadOnlyList<string>? Counters = null) {
  public EventCatalog Freeze() => this with {
    Sequences = Sequences.ToFrozenDictionary(p => p.Key, p => p.Value with {
      Steps = Array.AsReadOnly(p.Value.Steps.Select(step => step with {
        Condition = step.Condition is { } condition ? WorldCatalog.Condition(condition) : null,
        Grant = WorldCatalog.Grant(step.Grant)
      }).ToArray())
    }, StringComparer.Ordinal),
    Flags = WorldCatalog.List(Flags),
    Counters = WorldCatalog.List(Counters)
  };
}
