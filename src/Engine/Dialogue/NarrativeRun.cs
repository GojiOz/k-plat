namespace KPlat.Engine;

public sealed class NarrativeRun(DialogueCatalog catalog, WorldCatalog? declarations = null, QuestRun? quests = null, ShopRun? shops = null, EventState? events = null) {
  private readonly Dictionary<string, int> visits = new(StringComparer.Ordinal);
  private readonly Dictionary<string, int> npcVisits = new(StringComparer.Ordinal);
  private readonly HashSet<string> seen = new(StringComparer.Ordinal);
  private readonly HashSet<string> choices = new(StringComparer.Ordinal);
  private readonly HashSet<string> claims = new(StringComparer.Ordinal);
  private readonly HashSet<string> flags = new(StringComparer.Ordinal);
  private readonly Dictionary<string, int> counters = new(StringComparer.Ordinal);
  public QuestRun? Quests { get; } = quests;
  public EventState? Events { get; } = events;
  public Func<string, string?>? EventDenial { get; set; }
  public ShopRun? Shops { get; } = shops;
  public int ClaimCount => claims.Count;
  public int SeenCount => seen.Count;
  public int ChoiceCount => choices.Count;
  public int VisitCount(string id) => visits.GetValueOrDefault(id);
  public int NpcVisitCount(string id) => npcVisits.GetValueOrDefault(id);

  internal string? ActionDenial(AdventureAction? action, WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    if (action is null) return null;
    if (action.Kind == "startEvent") return EventDenial is null ? "Events are unavailable." : EventDenial(action.Id);
    if (action.Kind == "openShop")
      return Shops?.Catalog is { Available: true } shops && shops.Shops.ContainsKey(action.Id) &&
        actor.Character is { Rpg: { Enabled: true, Catalog: { Available: true, Inventory: true } } } character &&
        (party is null || party.Active.Character == character && party.Eligible(scene, party.Active))
        ? null : "The shop is unavailable here.";
    if (Quests is null || !Quests.Catalog.Quests.ContainsKey(action.Id)) return "Quests are unavailable.";
    string status = Quests.Status(action.Id, this, world, scene, actor, party);
    return action.Kind switch {
      "acceptQuest" => status == "available" ? null : "This quest cannot be accepted.",
      "turnInQuest" => status == "ready" ? null : "This quest is not ready to turn in here.",
      _ => "Unknown dialogue action."
    };
  }

  public NarrativeSave CaptureSave() => new(
    visits.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
    npcVisits.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
    [.. seen.Order(StringComparer.Ordinal)], [.. choices.Order(StringComparer.Ordinal)],
    [.. flags.Order(StringComparer.Ordinal)], counters.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
    [.. claims.Order(StringComparer.Ordinal)]);

  public static DialoguePlacement? Candidate(IEnumerable<DialoguePlacement> placements, Motor actor, string activation) =>
    placements.Where(p => p.Activation == activation && InRange(p, actor))
      .OrderByDescending(p => p.Priority).ThenBy(p => Distance(p, actor)).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();

  public bool Claimed(string source) => claims.Contains(source);

  internal int Counter(string id) => counters.GetValueOrDefault(id);

  private static float Distance(DialoguePlacement placement, Motor actor) {
    var box = placement.Area;
    var center = actor.Center;
    return MathF.Pow(center.X - (box.X + box.Width / 2), 2) + MathF.Pow(center.Y - (box.Y + box.Height / 2), 2);
  }

  public bool Evaluate(WorldRun? world, ProgressionCondition? condition, SceneInstance scene, Motor actor, PartyRun? party) =>
    condition is null || WorldRun.Evaluate(world, condition, scene, actor, party, this);

  internal bool Flag(string id) => flags.Contains(id);

  internal bool History(string kind, string id) => kind switch {
    "talked" => visits.ContainsKey(id),
    "talkedNpc" => npcVisits.ContainsKey(id),
    "seen" => seen.Contains(id),
    "chosen" => choices.Contains(id),
    _ => false
  };

  public static bool InRange(DialoguePlacement placement, Motor actor, bool facing = true) {
    var area = placement.Area;
    float range = placement.Range;
    return (!facing || placement.RequireFacing == 0 || placement.RequireFacing == actor.Facing) &&
      new Box(area.X - range, area.Y - range, area.Width + 2 * range, area.Height + 2 * range).Overlaps(actor.Collider);
  }

  public void RestoreSave(NarrativeSave save, bool world) {
    SaveData.Map(visits, save.Visits, (id, count) => count > 0 && catalog.Conversations.ContainsKey(id));
    SaveData.Map(npcVisits, save.NpcVisits, (id, count) => count > 0 && catalog.Npcs?.ContainsKey(id) == true);
    SaveData.Set(seen, save.Seen, id => ValidHistory(catalog, "seen", id) && visits.ContainsKey(id.Split('/')[0]));
    SaveData.Set(choices, save.Choices, id => ValidHistory(catalog, "chosen", id) &&
      seen.Contains(id[..id.LastIndexOf('/')]));
    SaveData.Set(flags, save.Flags, id => !world && (declarations?.Flags ?? catalog.Flags)?.Contains(id) == true);
    SaveData.Map(counters, save.Counters, (id, count) => !world && count >= 0 && (declarations?.Counters ?? catalog.Counters)?.Contains(id) == true);
    SaveData.Set(claims, save.Claims, id => !world && HasCommitted(id));
  }

  public DialogueSession? Start(string conversation, WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party,
    string? npc = null) {
    var graph = catalog.Conversations[conversation];
    var entry = graph.Entry.FirstOrDefault(route => Evaluate(world, route.Condition, scene, actor, party));
    if (entry is null) return null;
    Increment(visits, conversation);
    if (npc is not null && catalog.Npcs?.ContainsKey(npc) == true) Increment(npcVisits, npc);
    return new(this, conversation, graph, entry.Target);
  }

  public string? TryGrant(string source, ProgressionGrant? grant, bool repeat, WorldRun? world,
    SceneInstance scene, Motor actor, PartyRun? party) {
    if (grant is null || !repeat && (world?.Claimed(source) ?? claims.Contains(source))) return null;
    if (world is null && (grant.Discover?.Count > 0 || grant.Unlock?.Count > 0)) return "World routes are unavailable.";
    if (WorldRun.GrantDenial(grant, actor, party, scene) is { } denial) return denial;
    if (world is not null) {
      world.Grant(source, grant, actor, repeat, party, scene);
    } else {
      if (!repeat) claims.Add(source);
      foreach (var (id, value) in grant.Flags ?? new Dictionary<string, bool>()) {
        if (value) flags.Add(id);
        else flags.Remove(id);
      }
      foreach (var (id, delta) in grant.Add ?? new Dictionary<string, int>())
        counters[id] = (int)Math.Clamp((long)Counter(id) + delta, 0, int.MaxValue);
      WorldRun.CommitCharacterGrant(grant, actor, party, scene, source, repeat);
    }
    return null;
  }

  public bool HasCommitted(string source) {
    if (source.StartsWith("event:", StringComparison.Ordinal)) return Events?.Claimed(source) == true;
    if (source.StartsWith("quest:", StringComparison.Ordinal)) return Quests?.Completed(source[6..]) == true;
    if (!ValidClaim(catalog, source)) return false;
    string path = source[9..];
    return path.Count(c => c == '/') == 1 ? seen.Contains(path) : choices.Contains(path);
  }

  private static void Increment(Dictionary<string, int> counts, string id) =>
    counts[id] = (int)Math.Min(int.MaxValue, (long)counts.GetValueOrDefault(id) + 1);

  public static bool ValidClaim(DialogueCatalog catalog, string source) {
    if (!source.StartsWith("dialogue:", StringComparison.Ordinal)) return false;
    var parts = source[9..].Split('/');
    if (parts.Length is < 2 or > 3 || !catalog.Conversations.TryGetValue(parts[0], out var graph) ||
        graph.Nodes is null || !graph.Nodes.TryGetValue(parts[1], out var node)) return false;
    return parts.Length == 2 ? node.Grant is not null :
      node.Choices?.Any(choice => choice.Id == parts[2] && choice.Grant is not null) == true;
  }

  public static bool ValidHistory(DialogueCatalog catalog, string kind, string id) {
    if (kind == "talkedNpc") return catalog.Npcs?.ContainsKey(id) == true;
    var parts = id.Split('/');
    if (!catalog.Conversations.TryGetValue(parts[0], out var graph) || graph.Nodes is null) return false;
    return kind switch {
      "talked" => parts.Length == 1,
      "seen" => parts.Length == 2 && graph.Nodes.ContainsKey(parts[1]),
      "chosen" => parts.Length == 3 && graph.Nodes.TryGetValue(parts[1], out var node) &&
        node.Choices?.Any(choice => choice.Id == parts[2]) == true,
      _ => false
    };
  }

  internal void VisitNode(string path) => seen.Add(path);

  internal void VisitChoice(string path) => choices.Add(path);
}
