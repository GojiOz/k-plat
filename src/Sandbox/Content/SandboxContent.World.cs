using KPlat.Engine;
using static KPlat.Engine.CombatValidation;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public WorldCatalog? World { get; private set; }
  public string? WorldPath { get; private set; }

  private static bool HasGoal(SceneDefinition scene) => scene.Combat?.Goal is not null || scene.Environment?.Goal is not null;

  private static bool HasLocal(SceneDefinition scene, ProgressionCondition c) => c.Kind switch {
    "goal" => HasGoal(scene),
    "signal" => scene.Environment?.Objects.Any(o => o.Enabled && o.Placement.Signal == c.Id &&
      o.Spec.Kind is "plate" or "switch") == true,
    "key" => scene.Environment?.Objects.Any(o => o.Enabled && o.Placement.Key == c.Id && o.Spec.Kind == "key") == true,
    _ => true
  };

  private void LoadWorld(string manifest) {
    if (Manifest.World is not { } file) {
      Require(Rules.World is null && Scenes.Values.All(s => s.Rules?.World is null) &&
        Definitions.Values.All(s => s.Markers?.Progression?.Count is not > 0),
        "World rules and progression markers require a world catalog.");
      foreach (var scene in Definitions.Values)
        foreach (var exit in scene.Markers?.Exits ?? []) ValidateExitCondition(exit, scene);
      return;
    }

    WorldPath = Resolve(manifest, file);
    var world = World = ContentJson.Read<WorldCatalog>(WorldPath);
    Require(world.Nodes is { Count: > 0 } && world.Regions is { Count: > 0 } &&
      world.Stages is { Count: > 0 } && world.Start is not null &&
      world.Nodes.TryGetValue(world.Start, out var start) && start.Unlocked &&
      start.Condition is null && start.Stage is not null && world.Stages.TryGetValue(start.Stage, out var boot) &&
      boot.Scene == Manifest.Entry && SceneTravel.TryEntry(Definitions[Manifest.Entry], boot.Entry, out _),
      "World start must be unlocked and name an entry in the manifest's starting room.");
    Require(world.Available || !world.Enabled, "An unavailable world cannot be enabled.");
    var travel = new SceneTravel(Rules.Travel);
    Unique(world.Flags);
    Unique(world.Counters);
    foreach (var (id, region) in world.Regions) {
      Id(id);
      Require(!string.IsNullOrWhiteSpace(region.Name) && region.Presentation is "direct" or "hub" or "list" or "grid" or "map",
        $"World region '{id}' has an invalid name or presentation.");
      Art(region.Background);
    }

    foreach (var (id, node) in world.Nodes) {
      Id(id);
      Unique(node.Links);
      Require(!string.IsNullOrWhiteSpace(node.Name) && node.Stage is not null && world.Stages.ContainsKey(node.Stage) &&
        node.Region is not null && world.Regions.ContainsKey(node.Region) && node.X is >= 120 and <= 1800 &&
        node.Y is >= 165 and <= 820 && node.Kind is "stage" or "hub" && (node.Links ?? []).All(world.Nodes.ContainsKey),
        $"World node '{id}' has invalid coordinates or references.");
      Reference(node.Condition);
      Art(node.Icon);
    }
    Require(!world.OpenAtStart || world.Regions[world.Nodes[world.Start!].Region].Presentation is "list" or "grid" or "map",
      "Open-at-start requires a selector region.");

    foreach (var (id, stage) in world.Stages) {
      Id(id);
      Unique(stage.Rooms);
      Require(stage.Rpg != true || Rpg is { Available: true }, "Stage cannot enable unavailable RPG.");
      Require(stage.Scene is not null && StageEntry(stage, stage.Entry) && stage.Rooms?.Contains(stage.Scene) == true &&
        stage.Rooms.All(room => Definitions.ContainsKey(room) && travel.Enabled(Definitions[room])) &&
        stage.Outcomes is not null && stage.Attempt is "retain" or "fresh" &&
        stage.RefillHp is null or > 0 and <= 100000 && stage.RefillAmmo is null or >= 0 and <= 9999 &&
        stage.RefillLives is null or >= 0 and <= 9999 &&
        stage.Held is "reject" or "drop" or "transfer" && stage.Mounted is "reject" or "leave" or "transfer" &&
        stage.Party is null or "follow" or "park" or "reject", $"Stage '{id}' has invalid rooms, entry or policies.");
      Require(stage.Failure is null || stage.Outcomes!.TryGetValue(stage.Failure, out var failure) && failure.Kind == "failure",
        $"Stage '{id}' has an invalid failure outcome.");
      var stageNodes = world.Nodes.Values.Where(n => n.Stage == id).ToArray();
      Require(stageNodes.Length > 0, $"Stage '{id}' is unused by any node.");
      foreach (var (name, outcome) in stage.Outcomes!) {
        Id(name);
        bool moves = outcome.Destination is "stage" or "hub";
        Require(!string.IsNullOrWhiteSpace(outcome.Name) && outcome.Kind is "normal" or "secret" or "bonus" or "failure" &&
          outcome.Destination is "stay" or "stage" or "hub" or "map" or "end" or "retry" &&
          (moves ? outcome.Node is not null && world.Nodes.TryGetValue(outcome.Node, out var next) &&
            StageEntry(world.Stages[next.Stage], outcome.Entry ?? world.Stages[next.Stage].Entry) &&
            (outcome.Destination != "hub" || next.Kind == "hub") :
            outcome.Node is null && outcome.Entry is null) &&
          (outcome.Destination == "map"
            ? (outcome.Region is { } region ? Selector(region) : stageNodes.All(n => Selector(n.Region)))
            : outcome.Region is null) &&
          (outcome.Kind != "failure" || !outcome.Clear && outcome.Destination != "stay") &&
          (outcome.Destination != "retry" || outcome.Kind == "failure"),
          $"Stage '{id}/{name}' has an invalid outcome or destination.");
        Require(outcome.Grant?.Rpg?.Recruit is null || outcome.Destination == "stay",
          "Recruitment outcomes must stay in the current room.");
        ValidateGrant(world, outcome.Grant);
      }
      var markers = stage.Rooms!.SelectMany(room => Definitions[room].Markers?.Progression ?? []).ToArray();
      Require(stage.Outcomes.Keys.All(outcome => outcome == stage.Failure ||
        markers.Any(m => m.Kind == "StageOutcome" && m.Target == outcome)),
        $"Stage '{id}' has an outcome without an authored trigger.");
      if (stage.Attempt == "fresh")
        Require(!world.Stages.Any(other => other.Key != id && other.Value.Rooms?.Intersect(stage.Rooms!).Any() == true),
          $"Stage '{id}' cannot rebuild rooms shared with another stage.");
    }

    foreach (var (id, condition) in world.Conditions ?? new Dictionary<string, ProgressionCondition>()) {
      Id(id);
      ValidateCondition(world, condition);
    }
    foreach (var (id, grant) in world.Discoveries ?? new Dictionary<string, ProgressionGrant>()) {
      Id(id);
      ValidateGrant(world, grant);
    }

    foreach (var scene in Definitions.Values) {
      var owners = world.Stages.Where(s => s.Value.Rooms.Contains(scene.Id)).ToArray();
      var ids = (scene.Markers?.Exits ?? []).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
      foreach (var exit in scene.Markers?.Exits ?? []) {
        ValidateExitCondition(exit, scene);
        Require(owners.All(s => s.Value.Rooms.Contains(exit.Scene)), $"'{scene.Id}/{exit.Id}' leaves its stage. Use StagePortal.");
      }
      foreach (var marker in scene.Markers?.Progression ?? []) {
        Id(marker.Id);
        Id(marker.Target);
        Reference(marker.Condition);
        Local(world.Conditions?.GetValueOrDefault(marker.Condition ?? ""), scene);
        Require(ids.Add(marker.Id) && owners.Length > 0 && marker.Activation is "overlap" or "interact" &&
          marker.Area is { Width: > 0, Height: > 0 } && marker.Area.X >= scene.Bounds.X && marker.Area.Y >= scene.Bounds.Y &&
          marker.Area.Right <= scene.Bounds.Right && marker.Area.Bottom <= scene.Bounds.Bottom &&
          (!marker.Goal || HasGoal(scene)) &&
          (marker.Boss is null || Enemies.GetValueOrDefault(scene.Id)?.Any(e => e.Id == marker.Boss && e.Spec.Phases is not null) == true),
          $"'{scene.Id}/{marker.Id}' has invalid area, activation, goal or boss.");
        Require(marker.Kind switch {
          "StageOutcome" => owners.All(o => o.Value.Outcomes.TryGetValue(marker.Target, out var outcome) && outcome.Kind != "failure"),
          "Progression" => world.Discoveries?.ContainsKey(marker.Target) == true,
          "StagePortal" => world.Nodes.ContainsKey(marker.Target),
          "WorldMenu" => world.Regions.TryGetValue(marker.Target, out var region) && region.Presentation is "list" or "grid" or "map",
          _ => false
        }, $"'{scene.Id}/{marker.Id}' references an invalid {marker.Kind} target '{marker.Target}'.");
      }
    }

    if (!world.Available)
      Require(Rules.World?.Enabled != true && Scenes.Values.All(s => s.Rules?.World?.Enabled != true) &&
        world.Stages.Values.All(s => s.Enabled != true), "An unavailable world cannot be enabled by overrides.");

    ValidateReachability(world);
    World = world.Freeze();

    void Art(string? art) {
      if (art is null) return;
      Require(Path.GetExtension(art).Equals(".png", StringComparison.OrdinalIgnoreCase), $"Expected PNG world art '{art}'.");
      var path = WorldArt(art);
      TiledJson.Png(path);
    }

    void Reference(string? id) => Require(id is null || world.Conditions?.ContainsKey(id) == true,
      $"Unknown progression condition '{id}'.");

    bool Selector(string id) => world.Regions.TryGetValue(id, out var region) &&
      region.Presentation is "list" or "grid" or "map";

    bool StageEntry(StageDefinition stage, string entry) => Definitions.TryGetValue(stage.Scene, out var scene) &&
      SceneTravel.TryEntry(scene, entry, out _);
  }

  private void ValidateCondition(WorldCatalog? world, ProgressionCondition c, int depth = 0) {
    Require(depth < 12, "Progression condition exceeds 12 levels.");
    if (c.Kind is "all" or "any" or "not") {
      Require(c.Id is null && c.Outcome is null && c.Minimum is null && c.Scope is null && c.Status is null && c.Objective is null &&
        c.Terms is { Count: > 0 and <= 32 } && (c.Kind != "not" || c.Terms.Count == 1), "Invalid logical condition.");
      foreach (var child in c.Terms!) ValidateCondition(world, child, depth + 1);
      return;
    }
    bool partyScope = c.Kind is "form" or "activeForm" or "ability" or "effectiveAbility" or "weapon" or "equipment" or "member" or "experience" or "currency" or "level" or "rank" or "item" or "learned";
    Require(c.Terms is null && (c.Scope is null || partyScope && c.Scope is "any" or "controlled") &&
      (c.Kind is "counter" or "level" or "experience" or "currency" or "rank" or "item" ? c.Minimum is >= 0 : c.Minimum is null) &&
      (c.Kind == "outcome" ? c.Outcome is not null : c.Outcome is null) &&
      (c.Kind == "questStatus" ? c.Status is "locked" or "available" or "active" or "ready" or "completed" : c.Status is null) &&
      (c.Kind == "questObjective" ? c.Objective is not null : c.Objective is null), "Invalid condition fields.");
    var id = c.Id ?? "";
    if (c.Kind is not ("goal" or "level" or "experience" or "currency" or "talked" or "talkedNpc" or "seen" or "chosen" or "defeated")) Id(id);
    Require(c.Kind switch {
      "stageCleared" => world?.Stages.ContainsKey(id) == true,
      "outcome" => world?.Stages.TryGetValue(id, out var stage) == true && stage.Outcomes.ContainsKey(c.Outcome!),
      "nodeCleared" or "discovered" or "unlocked" => world?.Nodes.ContainsKey(id) == true,
      "flag" => (world?.Flags ?? Dialogue?.Flags ?? Quests?.Flags ?? Events?.Flags)?.Contains(id) == true,
      "counter" => (world?.Counters ?? Dialogue?.Counters ?? Quests?.Counters ?? Events?.Counters)?.Contains(id) == true,
      "form" or "activeForm" => Characters?.Forms.ContainsKey(id) == true,
      "ability" or "effectiveAbility" => Characters?.Abilities?.ContainsKey(id) == true,
      "weapon" => Loadout?.Weapons?.ContainsKey(id) == true,
      "equipment" => Loadout?.Equipment?.ContainsKey(id) == true,
      "level" => c.Id is null && Rpg is { } levels && c.Minimum >= 1 && c.Minimum <= levels.Thresholds.Count,
      "experience" => c.Id is null && Rpg is { } xp && c.Minimum <= xp.Thresholds[^1],
      "currency" => c.Id is null && Rpg is { } purse && c.Minimum <= purse.CurrencyCap,
      "rank" => Rpg?.Ranks?.GetValueOrDefault(id) is { } rank && c.Minimum >= rank.Min && c.Minimum <= rank.Max,
      "item" => Rpg?.Items?.GetValueOrDefault(id) is { } item && c.Minimum >= 1 && c.Minimum <= item.Stack,
      "learned" => Rpg?.Learn?.ContainsKey(id) == true,
      "member" => Party?.Members.Any(m => m.Id == id) == true,
      "talked" or "talkedNpc" or "seen" or "chosen" => Dialogue is { } dialogue && NarrativeRun.ValidHistory(dialogue, c.Kind, id),
      "eventCompleted" => Events?.Sequences.ContainsKey(id) == true,
      "questStatus" => Quests?.Quests.ContainsKey(id) == true,
      "questObjective" => Quests?.Quests.GetValueOrDefault(id)?.Objectives?.Any(o => o.Id == c.Objective) == true,
      "visit" => Definitions.ContainsKey(id),
      "defeated" => Enemies.Any(room => room.Value.Any(enemy => enemy.Policy.Respawn == "never" &&
        id == $"{room.Key}/{enemy.Id}" && CombatRules[room.Key].Enabled)),
      "goal" => c.Id is null,
      "signal" or "key" => Definitions.Values.Any(s => HasLocal(s, c)),
      _ => false
    }, $"Invalid progression condition '{c.Kind}/{id}'.");
  }

  private void ValidateExitCondition(SceneExit exit, SceneDefinition scene) {
    var condition = DialogueCondition(exit.Condition);
    Require(exit.Condition is null || condition is not null, $"Unknown exit condition '{exit.Condition}'.");
    Local(condition, scene);
  }

  private void ValidateGrant(WorldCatalog? world, ProgressionGrant? grant) {
    if (grant is null) return;
    if (grant.Rpg is { } reward) ValidateRpgReward(Rpg, reward);
    Unique(grant.Discover);
    Unique(grant.Unlock);
    Require((grant.Discover ?? []).Concat(grant.Unlock ?? []).All(id => world?.Nodes.ContainsKey(id) == true) &&
      (grant.Flags?.Keys.All(id => (world?.Flags ?? Dialogue?.Flags ?? Quests?.Flags ?? Events?.Flags)?.Contains(id) == true) ?? true) &&
      (grant.Add?.Keys.All(id => (world?.Counters ?? Dialogue?.Counters ?? Quests?.Counters ?? Events?.Counters)?.Contains(id) == true) ?? true) &&
      (grant.Form is null || Characters?.Forms.ContainsKey(grant.Form) == true) &&
      (grant.Ability is null || Characters?.Abilities?.ContainsKey(grant.Ability) == true) &&
      (grant.Weapon is null || Loadout?.Weapons?.ContainsKey(grant.Weapon) == true), "Invalid progression grant reference.");
  }

  private static void Local(ProgressionCondition? condition, SceneDefinition scene) {
    if (condition is null) return;
    Require(HasLocal(scene, condition), $"'{scene.Id}' is missing the local {condition.Kind} '{condition.Id}'.");
    foreach (var child in condition.Terms ?? []) Local(child, scene);
  }

  private static void Unique(IReadOnlyList<string>? ids) {
    if (ids is null) return;
    foreach (string id in ids) Id(id);
    Require(ids.Distinct(StringComparer.Ordinal).Count() == ids.Count, "Duplicate world reference.");
  }

  private void ValidateReachability(WorldCatalog world) {
    HashSet<string> reachable = new(StringComparer.Ordinal) { world.Start };
    bool changed;
    do {
      changed = false;
      foreach (var id in reachable.ToArray()) {
        var node = world.Nodes[id];
        var stage = world.Stages[node.Stage];
        var markers = stage.Rooms!.SelectMany(room => Definitions[room].Markers?.Progression ?? []).ToArray();
        var regions = markers.Where(m => m.Kind == "WorldMenu").Select(m => m.Target).ToHashSet(StringComparer.Ordinal);
        if (world.OpenAtStart && id == world.Start) regions.Add(node.Region);
        regions.UnionWith(stage.Outcomes.Values.Where(o => o.Destination == "map").Select(o => o.Region ?? node.Region));
        var targets = (node.Links ?? []).Concat(stage.Outcomes.Values.Select(o => o.Node).OfType<string>())
          .Concat(markers.Where(m => m.Kind == "StagePortal").Select(m => m.Target))
          .Concat(world.Nodes.Where(n => regions.Contains(n.Value.Region)).Select(n => n.Key));
        foreach (var target in targets) changed |= reachable.Add(target);
      }
    } while (changed);
    Require(reachable.Count == world.Nodes.Count,
      $"Structurally unreachable world nodes: {string.Join(", ", world.Nodes.Keys.Except(reachable))}.");
    var allGrants = world.Stages.Values.SelectMany(s => s.Outcomes.Values.Select(o => o.Grant))
      .Concat(world.Discoveries?.Values ?? []).Concat(DialogueGrants()).Concat(Events?.Sequences.Values.SelectMany(s => s.Steps.Select(p => p.Grant)) ?? []).Concat(Quests?.Quests.Values.Select(q => q.Reward) ?? [])
      .OfType<ProgressionGrant>().ToArray();
    foreach (var (id, node) in world.Nodes) {
      Require(node.Unlocked || allGrants.Any(g => g.Unlock?.Contains(id) == true),
        $"Locked node '{id}' has no authored unlock grant.");
      Require(node.Condition is null || !Impossible(world.Conditions![node.Condition]),
        $"Node '{id}' has a condition with no possible authored grant.");
    }

    bool Impossible(ProgressionCondition c) => c.Kind switch {
      "all" => c.Terms!.Any(Impossible),
      "any" => c.Terms!.All(Impossible),
      "flag" => !allGrants.Any(g => g.Flags?.GetValueOrDefault(c.Id!) == true),
      "counter" => c.Minimum > 0 && !allGrants.Any(g => g.Add?.GetValueOrDefault(c.Id!) > 0),
      _ => false
    };
  }

  public string WorldArt(string file) => Resolve(WorldPath!, file);

  public bool WorldEnabled(string scene, StageDefinition stage) => World is { Available: true } world &&
    (Scenes[scene].Rules?.World?.Enabled ?? stage.Enabled ?? Rules.World?.Enabled ?? world.Enabled);

  public bool WorldHud(string scene, StageDefinition stage) =>
    Scenes[scene].Rules?.World?.ShowHud ?? stage.ShowHud ?? Rules.World?.ShowHud ?? true;
}
