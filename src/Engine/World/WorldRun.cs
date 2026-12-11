namespace KPlat.Engine;

public sealed partial class WorldRun(WorldCatalog catalog, LoadoutClaims? sharedClaims = null, NarrativeRun? narrative = null) {
  public WorldCatalog Catalog { get; } = catalog;
  public string Node { get; private set; } = catalog.Start;
  public string StageId => Catalog.Nodes[Node].Stage;
  public StageDefinition Stage => Catalog.Stages[StageId];
  public long Ticks { get; private set; }
  public long TotalTicks { get; private set; }
  public long StartTick { get; private set; }
  public long ScoreBaseline { get; private set; }
  public int DeathBaseline { get; private set; }
  public bool InAttempt { get; private set; }
  public (string Stage, string Id, StageOutcome Definition, long Ticks, long Score, int Deaths)? Result { get; private set; }
  public IEnumerable<string> Claims => claims.Order(StringComparer.Ordinal);
  public IEnumerable<string> Flags => flags.Order(StringComparer.Ordinal);
  public IEnumerable<string> Counters => counters.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}");
  public IEnumerable<string> Earned => earned.Select(e => $"{e.Stage}/{e.Outcome}").Order(StringComparer.Ordinal);
  private readonly HashSet<string> discovered = catalog.Nodes.Where(n => !n.Value.Hidden || n.Value.Unlocked)
    .Select(n => n.Key).ToHashSet(StringComparer.Ordinal);
  private readonly HashSet<string> unlocked = catalog.Nodes.Where(n => n.Value.Unlocked).Select(n => n.Key).ToHashSet(StringComparer.Ordinal);
  private readonly HashSet<string> clearedNodes = new(StringComparer.Ordinal);
  private readonly HashSet<string> clearedStages = new(StringComparer.Ordinal);
  private readonly HashSet<string> flags = new(StringComparer.Ordinal);
  private readonly HashSet<string> claims = (sharedClaims ?? new()).Progression;
  private readonly HashSet<(string Stage, string Outcome)> earned = [];
  private readonly Dictionary<string, int> counters = new(StringComparer.Ordinal);
  private readonly Dictionary<string, int> attempts = new(StringComparer.Ordinal);
  private readonly Dictionary<string, long> firstClears = new(StringComparer.Ordinal);
  private readonly Dictionary<(string Node, string Room, string Entry), int> visits = [];
  private readonly Dictionary<string, StageRecord> records = new(StringComparer.Ordinal);

  public void Advance() {
    if (!InAttempt) return;
    Ticks++;
    TotalTicks++;
  }

  public int Attempts(string node) => attempts.GetValueOrDefault(node);

  public void Begin(string node, long score, int deaths) {
    Node = node;
    StartTick = TotalTicks;
    Ticks = 0;
    ScoreBaseline = score;
    DeathBaseline = deaths;
    attempts[node] = Attempts(node) + 1;
    InAttempt = true;
  }

  public bool CanGrant(ProgressionGrant? grant, Motor actor, PartyRun? party = null, SceneInstance? scene = null) {
    return GrantDenial(grant, actor, party, scene) is null;
  }

  public bool Check(string? condition, SceneInstance scene, Motor actor, PartyRun? party) =>
    condition is null || Evaluate(Catalog.Conditions![condition], scene, actor, party);

  public bool Claimed(string provenance) => claims.Contains(provenance);

  public bool Cleared(string node) => clearedNodes.Contains(node);

  public void Complete(string id, StageOutcome outcome, long score, int deaths, Motor actor, PartyRun? party = null, SceneInstance? scene = null) {
    string stage = StageId;
    long delta = Math.Max(0, score - ScoreBaseline);
    int losses = Math.Max(0, deaths - DeathBaseline);
    earned.Add((stage, id));
    if (outcome.Clear) {
      clearedNodes.Add(Node);
      clearedStages.Add(stage);
      firstClears.TryAdd(stage, TotalTicks);
      if (Stage.Records) {
        var first = Record(stage) ?? new(firstClears[stage], Ticks, delta, losses);
        records[stage] = first with { BestTicks = Math.Min(first.BestTicks, Ticks),
          BestScore = Math.Max(first.BestScore, delta), FewestDeaths = Math.Min(first.FewestDeaths, losses) };
      }
    }
    Grant($"outcome:{stage}/{id}", outcome.Grant, actor, outcome.RepeatReward, party, scene);
    Result = (stage, id, outcome, Ticks, delta, losses);
    InAttempt = outcome.Destination == "stay";
  }

  public string? Denial(string node, SceneInstance scene, Motor actor, PartyRun? party) {
    var spec = Catalog.Nodes[node];
    if (!discovered.Contains(node)) return "Undiscovered route.";
    if (!unlocked.Contains(node) || !Check(spec.Condition, scene, actor, party))
      return spec.Hint ?? "Route locked.";
    if (!Catalog.Stages[spec.Stage].Replay && Attempts(node) > 0)
      return "This stage does not allow replay.";
    return null;
  }

  public bool Discovered(string node) => discovered.Contains(node);

  public bool Evaluate(ProgressionCondition condition, SceneInstance scene, Motor actor, PartyRun? party) {
    return Evaluate(this, condition, scene, actor, party, narrative);
  }

  internal static bool Evaluate(WorldRun? world, ProgressionCondition condition, SceneInstance scene,
    Motor actor, PartyRun? party, NarrativeRun? narrative = null) {
    string id = condition.Id ?? "";
    return condition.Kind switch {
      "all" => condition.Terms!.All(term => Evaluate(world, term, scene, actor, party, narrative)),
      "any" => condition.Terms!.Any(term => Evaluate(world, term, scene, actor, party, narrative)),
      "not" => !Evaluate(world, condition.Terms![0], scene, actor, party, narrative),
      "stageCleared" => world?.clearedStages.Contains(id) == true,
      "nodeCleared" => world?.Cleared(id) == true,
      "outcome" => world?.earned.Contains((id, condition.Outcome!)) == true,
      "discovered" => world?.Discovered(id) == true,
      "unlocked" => world?.unlocked.Contains(id) == true,
      "flag" => world?.flags.Contains(id) ?? narrative?.Flag(id) == true,
      "counter" => (world?.counters.GetValueOrDefault(id) ?? narrative?.Counter(id)) >= condition.Minimum,
      "talked" or "talkedNpc" or "seen" or "chosen" => narrative?.History(condition.Kind, id) == true,
      "eventCompleted" => narrative?.Events?.Completed(id) == true,
      "questStatus" => narrative?.Quests is { } quests && quests.Catalog.Quests.ContainsKey(id) &&
        (condition.Status == "completed" ? quests.Completed(id) : quests.Status(id, narrative, world, scene, actor, party) == condition.Status),
      "questObjective" => narrative?.Quests is { } objectives &&
        objectives.Catalog.Quests.GetValueOrDefault(id)?.Objectives.FirstOrDefault(o => o.Id == condition.Objective) is { } objective &&
        objectives.Objective(id, objective, narrative, world, scene, actor, party),
      "visit" => scene.Definition.Id == id,
      "defeated" => id.StartsWith(scene.Definition.Id + "/", StringComparison.Ordinal) &&
        scene.Combat?.Spawns.Any(s => s.Definition.Policy.Respawn == "never" && s.Defeated &&
          id == $"{scene.Definition.Id}/{s.Definition.Id}") == true,
      "goal" => scene.Environment?.Won == true || scene.Combat?.Won == true,
      "signal" => scene.Environment?.Signals.Contains(id) == true,
      "key" => scene.Environment?.CountKey(id) > 0,
      "member" => Eligible().Any(m => m.Id == id),
      _ => Candidates().Any(run => condition.Kind switch {
        "form" => run.IsUnlocked(id),
        "activeForm" => run.Available && !run.PendingReturn && run.Form == id,
        "ability" => run.Resources.Owned(id),
        "effectiveAbility" => run.EffectiveAbility(id),
        "weapon" => run.Loadout?.OwnsWeapon(id) == true,
        "level" => run.Rpg is { Enabled: true, Catalog.Experience: true } level && level.Level >= condition.Minimum,
        "experience" => run.Rpg is { Enabled: true, Catalog.Experience: true } xp && xp.Experience >= condition.Minimum,
        "currency" => run.Rpg is { Enabled: true, Catalog.Inventory: true } purse && purse.Run.Currency >= condition.Minimum,
        "rank" => run.Rpg is { Enabled: true, Catalog.Attributes: true } stats && stats.Rank(id) >= condition.Minimum,
        "item" => run.Rpg is { Enabled: true, Catalog.Inventory: true } inventory && inventory.Inventory.Count(id) >= condition.Minimum,
        "learned" => run.Rpg is { Enabled: true } learned && learned.Learned(id),
        "equipment" => run.Loadout?.OwnsEquipment(id) == true,
        _ => false
      })
    };

    IEnumerable<PartyMember> Eligible() => party?.Members.Where(m => party.Eligible(scene, m) && (condition.Scope == "any" || m == party.Active)) ?? [];
    IEnumerable<CharacterRun> Candidates() => party is not null ? Eligible().Select(m => m.Character) :
      actor.Character is { } run ? [run] : [];
  }

  public long? FirstClear(string stage) => firstClears.TryGetValue(stage, out long tick) ? tick : null;

  public void Grant(string provenance, ProgressionGrant? grant, Motor actor, bool repeat = false, PartyRun? party = null, SceneInstance? scene = null) {
    if (!claims.Add(provenance) && !repeat || grant is null) return;
    discovered.UnionWith(grant.Discover ?? []);
    discovered.UnionWith(grant.Unlock ?? []);
    unlocked.UnionWith(grant.Unlock ?? []);
    foreach (var (id, value) in grant.Flags ?? new Dictionary<string, bool>()) {
      if (value) flags.Add(id);
      else flags.Remove(id);
    }
    foreach (var (id, value) in grant.Add ?? new Dictionary<string, int>())
      counters[id] = (int)Math.Clamp((long)counters.GetValueOrDefault(id) + value, 0, int.MaxValue);
    CommitCharacterGrant(grant, actor, party, scene, provenance, repeat);
  }

  internal static string? GrantDenial(ProgressionGrant? grant, Motor actor, PartyRun? party, SceneInstance? scene) {
    if (grant is null) return null;
    var run = actor.Character;
    if (grant.Form is { } form && (run is null || !run.IsUnlocked(form) && !run.CanGrantForm(form)))
      return "This member cannot receive the form.";
    if (grant.Ability is { } ability && (run is not { Available: true } ||
        !run.Resources.Owned(ability) && !run.CanGrantAbility(ability)))
      return "This member cannot receive the ability.";
    if (grant.Weapon is { } weapon && run?.Loadout?.CanOwnWeapon(weapon) != true)
      return "This member cannot receive the weapon.";
    if (grant.Rpg is { } reward)
      return run?.Rpg is { } rpg ? rpg.Run.Denial(run, reward, party, scene) : "RPG progression is unavailable.";
    return null;
  }

  internal static void CommitCharacterGrant(ProgressionGrant grant, Motor actor, PartyRun? party,
    SceneInstance? scene, string provenance, bool repeat) {
    var run = actor.Character;
    if (grant.Rpg is { } reward) run!.Rpg!.Run.Commit(run, reward, party, provenance, repeat, scene);
    if (grant.Form is { } form && !run!.IsUnlocked(form)) run.CommitWorldUnlock(new(UnlockKind.Form, form));
    if (grant.Ability is { } ability) run!.CommitWorldUnlock(new(UnlockKind.Ability, ability));
    if (grant.Weapon is { } weapon) run!.Loadout!.GrantWeapon(weapon);
  }

  public StageRecord? Record(string stage) => records.GetValueOrDefault(stage);

  public IEnumerable<string> Visible(string region) => Catalog.Nodes
    .Where(n => n.Value.Region == region && Discovered(n.Key))
    .OrderBy(n => n.Value.Order).ThenBy(n => n.Key, StringComparer.Ordinal).Select(n => n.Key);

  public void Visit(string room, string entry) {
    var key = (Node, room, entry);
    visits[key] = visits.GetValueOrDefault(key) + 1;
  }

  public int Visits(string room, string entry) => visits.GetValueOrDefault((Node, room, entry));
}
