using System.Collections.Frozen;

namespace KPlat.Engine;

public sealed record WorldCatalog(string Start, IReadOnlyDictionary<string, WorldRegion> Regions,
  IReadOnlyDictionary<string, WorldNode> Nodes, IReadOnlyDictionary<string, StageDefinition> Stages,
  IReadOnlyDictionary<string, ProgressionCondition>? Conditions = null,
  IReadOnlyDictionary<string, ProgressionGrant>? Discoveries = null,
  IReadOnlyList<string>? Flags = null, IReadOnlyList<string>? Counters = null,
  bool OpenAtStart = false, bool Available = true, bool Enabled = true) {
  internal static ProgressionCondition Condition(ProgressionCondition condition) => condition with {
    Terms = condition.Terms is null ? null : Array.AsReadOnly(condition.Terms.Select(Condition).ToArray())
  };

  public WorldCatalog Freeze() => this with {
    Regions = Regions.ToFrozenDictionary(StringComparer.Ordinal),
    Nodes = Nodes.ToFrozenDictionary(n => n.Key, n => n.Value with { Links = List(n.Value.Links) }, StringComparer.Ordinal),
    Stages = Stages.ToFrozenDictionary(s => s.Key, s => s.Value with {
      Rooms = List(s.Value.Rooms)!,
      Outcomes = s.Value.Outcomes.ToFrozenDictionary(o => o.Key, o => o.Value with { Grant = Grant(o.Value.Grant) },
        StringComparer.Ordinal)
    }, StringComparer.Ordinal),
    Conditions = Conditions?.ToFrozenDictionary(c => c.Key, c => Condition(c.Value), StringComparer.Ordinal),
    Discoveries = Discoveries?.ToFrozenDictionary(g => g.Key, g => Grant(g.Value)!, StringComparer.Ordinal),
    Flags = List(Flags), Counters = List(Counters)
  };

  internal static ProgressionGrant? Grant(ProgressionGrant? grant) => grant is null ? null : grant with {
    Discover = List(grant.Discover), Unlock = List(grant.Unlock),
    Flags = grant.Flags?.ToFrozenDictionary(StringComparer.Ordinal),
    Add = grant.Add?.ToFrozenDictionary(StringComparer.Ordinal),
    Rpg = grant.Rpg is { } rpg ? rpg with { Items = rpg.Items?.ToFrozenDictionary(StringComparer.Ordinal) } : null
  };

  internal static IReadOnlyList<string>? List(IReadOnlyList<string>? values) =>
    values is null ? null : Array.AsReadOnly(values.ToArray());
}
