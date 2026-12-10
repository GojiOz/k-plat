using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed class SandboxContent {
  public Manifest Manifest { get; }
  public SceneRules Rules { get; }
  public Profile[] Profiles { get; }
  public IReadOnlyDictionary<string, ScenePatch> Scenes { get; }
  public string InputPath { get; }
  public string ArtPath { get; }
  public CombatCatalog? Catalog { get; }
  public Dictionary<string, CombatSprite>? CombatSprites { get; }
  public bool HasExoticArt { get; }
  public string[] EnvironmentArt { get; }
  public string[] PhysicalArt { get; }
  public IReadOnlyDictionary<string, SceneDefinition> Definitions { get; }
  public IReadOnlyDictionary<string, CombatRules> CombatRules { get; }
  public IReadOnlyDictionary<string, CombatSpawn[]> Enemies { get; }

  public SandboxContent(string path) {
    Manifest = ContentJson.Read<Manifest>(path);
    if (Manifest.Id != "k-plat:sandbox" || Manifest.Scenes is null || Manifest.Profiles is not { Length: >= 2 } ||
        string.IsNullOrEmpty(Manifest.Entry) || !Manifest.Scenes.ContainsKey(Manifest.Entry))
      throw new InvalidDataException($"{path}: expected the sandbox ID, valid entry and at least two profiles.");
    if (!Manifest.Scenes.Keys.All(Course.Ids.Contains) ||
        !Manifest.Scenes.ContainsKey("course") || !Manifest.Scenes.ContainsKey("practice"))
      throw new InvalidDataException($"{path}: scenes must match the sandbox course IDs.");

    string rulesPath = Resolve(path, Manifest.Rules);
    Rules = ContentJson.Read<SceneRules>(rulesPath);
    InputPath = Resolve(path, Manifest.Input);
    ArtPath = Resolve(path, Manifest.Art);
    Profiles = Manifest.Profiles.Select(file => ContentJson.Read<Profile>(Resolve(path, file))).ToArray();
    if (Profiles.Any(p => string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Name) || p.Movement is null) ||
        Profiles.Select(p => p.Id).Distinct().Count() != Profiles.Length)
      throw new InvalidDataException($"{path}: profiles require unique IDs, names and movement objects.");
    Scenes = Manifest.Scenes.ToDictionary(pair => pair.Key,
      pair => ContentJson.Read<ScenePatch>(Resolve(path, pair.Value)));

    Catalog = Manifest.Combat is string file
      ? ContentJson.Read<CombatCatalog>(Resolve(path, file)) : null;
    if (Catalog is not null) {
      CombatValidation.Catalog(Catalog);
      CombatSprites = CombatArtwork.Read(ArtPath, Catalog);
    }
    var definitions = new Dictionary<string, SceneDefinition>();
    var rules = new Dictionary<string, CombatRules>();
    var enemies = new Dictionary<string, CombatSpawn[]>();
    Definitions = definitions;
    CombatRules = rules;
    Enemies = enemies;
    CombatValidation.Require(Profiles.Count(p => !p.CombatOnly) >= 2 &&
      (Rules.Combat?.Enabled != true || Profiles.Any(p => !p.CombatOnly && p.Actor is not null)),
      "At least two movement profiles are required. Enabled combat needs a player actor profile.");
    foreach (Profile profile in Profiles) {
      RuleResolver.ValidateMovementPatch(profile.Movement);
      if (profile.Actor is not string actorId) {
        CombatValidation.Require(!profile.CombatOnly, $"{profile.Id}: combat-only profile requires an actor.");
        continue;
      }
      CombatValidation.Require(Catalog?.Actors.ContainsKey(actorId) == true, $"{profile.Id}: unknown actor '{actorId}'.");
      ActorSpec player = Catalog!.Actors[actorId];
      CombatValidation.Require(player.Team == "player" && player.Phases is null,
        $"{profile.Id}: player actor needs player team and cannot have boss phases.");
      CombatRuleResolver.Actor(true, player.Rules, null);
    }

    var environmentCatalog = Manifest.Environment is string environmentFile
      ? ContentJson.Read<Dictionary<string, EnvironmentSpec>>(Resolve(path, environmentFile))
      : new Dictionary<string, EnvironmentSpec>();
    EnvironmentArt = environmentCatalog.Values.Select(s => s.Art).Distinct(StringComparer.Ordinal).ToArray();
    var propCatalog = Manifest.Physical is string propFile
      ? ContentJson.Read<Dictionary<string, PhysicalSpec>>(Resolve(path, propFile))
      : new Dictionary<string, PhysicalSpec>();
    PhysicalArt = propCatalog.Values.Select(s => s.Art).Distinct(StringComparer.Ordinal).ToArray();
    foreach (var (id, patch) in Scenes) {
      string scenePath = Resolve(path, Manifest.Scenes[id]);
      CombatRules combatRules = CombatRuleResolver.Scene(Rules.Combat, patch.Rules?.Combat);
      rules.Add(id, combatRules);
      CombatRuleResolver.Actor(true, patch.Player, null);
      CombatCourse? course = patch.CombatCourse is string coursePath
        ? ContentJson.Read<CombatCourse>(Resolve(scenePath, coursePath)) : null;
      SceneDefinition layout = Course.Build(id, course);
      EnvironmentLayoutData? data = patch.EnvironmentCourse is string environmentPath
        ? ContentJson.Read<EnvironmentLayoutData>(Resolve(scenePath, environmentPath)) : null;
      CombatValidation.Require(data is null || data.Objects is not null, $"{id}: environment course requires objects.");
      var environment = new EnvironmentDefinition(Rules.Environment, patch.Rules?.Environment,
        environmentCatalog, data?.Objects ?? [], layout.Bounds, data?.Goal);
      CombatValidation.Require(!environment.Enabled || data is not null, $"{id}: enabled environment requires course data.");
      CombatValidation.Require(!environment.Enabled || combatRules.Enabled || !environment.Objects.Any(o => o.Enabled &&
        (o.Damage && o.Spec.Kind is ("hazard" or "trap" or "crusher") && (o.Spec.Damage > 0 || o.Spec.Lethal) &&
          (o.Spec.Teams?.Contains("player") ?? true) ||
         o.Spec.RewardHp > 0 || o.Spec.RewardAmmo > 0 || o.Spec.RewardScore > 0 ||
         o.Spec.Hits?.Any(h => h is "melee" or "projectile" or "throw") == true)),
        $"{id}: enabled damage, combat rewards and attack hits require combat.");
      var props = patch.PhysicalCourse is string propPath
        ? ContentJson.Read<PhysicalPlacement[]>(Resolve(scenePath, propPath)) : [];
      var physical = new PhysicalDefinition(Rules.Physical, patch.Rules?.Physical, propCatalog, props,
        combatRules.Enabled, patch.PhysicalPlayer);
      var regions = patch.TraversalCourse is string traversalPath
        ? ContentJson.Read<TraversalRegion[]>(Resolve(scenePath, traversalPath)) : [];
      var exotic = patch.ExoticCourse is string exoticPath
        ? ContentJson.Read<ExoticCourseData>(Resolve(scenePath, exoticPath)) : null;
      var traversal = new TraversalDefinition(Rules.Traversal, patch.Rules?.Traversal, regions, layout.Bounds,
        exotic?.Points, exotic?.Zones);
      traversal.Resolve(false);
      traversal.Resolve(true, placement: patch.TraversalPlayer);
      HasExoticArt |= traversal.Enabled && (traversal.GrapplePoints.Count > 0 || traversal.GravityZones.Count > 0);
      foreach (var profile in Profiles.Where(p => p.Actor is null))
        HasExoticArt |= traversal.Resolve(true, profile: profile.Traversal, placement: patch.TraversalPlayer,
          height: 104)?.UsesExoticTraversal == true;
      SceneDefinition definition = new(layout.Id, layout.Bounds, layout.Geometry, layout.Entry, layout.Combat, environment, physical, traversal);
      var probe = new SceneInstance(definition);
      definitions.Add(id, definition);
      CombatValidation.Require(course is null || definition.Combat is not null && Catalog is not null,
        $"{id}: combat course requires a combat layout and catalog.");
      CombatValidation.Require(!combatRules.Enabled || course is not null, $"{id}: enabled combat requires course data.");
      if (course is null) {
        foreach (var size in new System.Numerics.Vector2[] { new(44, 104), new(52, 110) })
          ValidateRespawn(probe, definition.Entry, size, id);
        continue;
      }
      CombatValidation.Course(definition, Catalog!);
      enemies.Add(id, course.Actors.Select(placement => {
        ActorSpec actor = Catalog!.Actors[placement.Actor];
        var policy = CombatRuleResolver.Actor(false, Rules.Combat?.Enemies, patch.Rules?.Combat?.Enemies,
          actor.Rules, placement.Rules);
        CombatValidation.Require(actor.Phases is null || policy.Damage == "numericHp" && policy.Respawn == "never",
          $"{placement.Id}: bosses require numericHp and never renewal.");
        CombatValidation.Require(actor.Phases is null || actor.Team != "player", $"{placement.Id}: boss must oppose player.");
        CombatValidation.Require(probe.Safe(new(placement.X, placement.Y), new(actor.Width, actor.Height)),
          $"{placement.Id}: unsafe initial actor placement.");
        var actorTraversal = traversal.Resolve(false, actor.Traversal, placement: placement.Traversal, height: actor.Height);
        CombatValidation.ActorTraversal(placement.Id, actor, actorTraversal);
        return new CombatSpawn(placement.Id, new(placement.X, placement.Y), actor, policy,
          RuleResolver.Resolve(Rules, patch.Rules ?? new(), actor.Movement ?? new(), placement.Movement ?? new()).Movement,
          physical.Actor(false, actor.Physical, placement.Physical),
          actorTraversal);
      }).ToArray());
      HasExoticArt |= enemies[id].Any(e => e.Traversal?.UsesExoticTraversal == true);
      foreach (Profile profile in Profiles.Where(p => p.Actor is not null)) {
        CombatSpawn player = Player(id, profile);
        HasExoticArt |= player.Traversal?.UsesExoticTraversal == true &&
          (!profile.ExoticOnly || patch.ExoticCourse is not null);
        System.Numerics.Vector2 size = new(player.Spec.Width, player.Spec.Height);
        ValidateRespawn(probe, definition.Entry, size, id);
        foreach (CheckpointSpec point in course.Checkpoints ?? [])
          ValidateRespawn(probe, new(point.X, point.Y), size, $"{point.Id} ({profile.Id})");
      }
    }

    EnvironmentArtwork.Validate(ArtPath, EnvironmentArt.Concat(PhysicalArt));
    if (Definitions.Values.Any(scene => scene.Traversal?.Enabled == true)) {
      var sprite = ContentJson.Read<SpriteSpec>(Path.Combine(ArtPath, "traversal-sprite.json"));
      CombatValidation.Require(sprite.Width is >= 1 and <= 1024 && sprite.Height is >= 1 and <= 1024 &&
        sprite.FootX >= 0 && sprite.FootX <= sprite.Width && sprite.FootY >= 0 && sprite.FootY <= sprite.Height &&
        sprite.Scale is >= 0.1f and <= 8, "Invalid traversal pose frame, anchor or scale.");
      EnvironmentArtwork.Validate(ArtPath, ["traversal-poses"], sprite.Width * 6, sprite.Height);
      EnvironmentArtwork.Validate(ArtPath, ["traversal-regions"]);
    }
    if (HasExoticArt) {
      var pose = ContentJson.Read<SpriteSpec>(Path.Combine(ArtPath, "exotic-sprite.json"));
      CombatValidation.Require(pose.Width is >= 1 and <= 1024 && pose.Height is >= 1 and <= 1024 &&
        pose.FootX >= 0 && pose.FootX <= pose.Width && pose.FootY >= 0 && pose.FootY <= pose.Height &&
        pose.Scale is >= 0.1f and <= 8, "Invalid exotic pose frame, anchor or scale.");
      EnvironmentArtwork.Validate(ArtPath, ["exotic-poses"], pose.Width * 4, pose.Height);
      EnvironmentArtwork.Validate(ArtPath, ["exotic-markers"]);
    }
    foreach (var (id, definition) in Definitions)
      CombatValidation.Require(Profiles.Any(p => Eligible(id, p)),
        $"{definition.Id}: no compatible profile.");

    foreach (var scene in Scenes)
      foreach (var profile in Profiles)
        try {
          Effective(scene.Key, profile);
        } catch (InvalidDataException error) {
          throw new InvalidDataException($"{path} ({Manifest.Rules}, scene {Manifest.Scenes[scene.Key]}, profile {profile.Id}): {error.Message}", error);
        }
  }

  public ResolvedRules Effective(string scene, Profile profile, TuningPatch? session = null) {
    ScenePatch patch = Scenes[scene];
    TuningPatch movement = profile.Movement;
    if (CombatRules[scene].Enabled && profile.Actor is string actor)
      movement = TuningPatch.Merge(Catalog!.Actors[actor].Movement, movement);
    return RuleResolver.Resolve(Rules, patch.Rules ?? new(), movement, patch.Placement ?? new(), session);
  }

  public bool Eligible(string scene, Profile profile) =>
    (Definitions[scene].Traversal?.Enabled == true || !profile.TraversalOnly) &&
    (!profile.ExoticOnly || Scenes[scene].ExoticCourse is not null && Definitions[scene].Traversal?.Enabled == true) &&
    (CombatRules[scene].Enabled ? profile.Actor is not null : !profile.CombatOnly);

  public CombatSpawn Player(string scene, Profile profile) {
    var patch = Scenes[scene];
    ActorSpec actor = Catalog!.Actors[profile.Actor!];
    var policy = CombatRuleResolver.Actor(true, Rules.Combat?.Player, patch.Rules?.Combat?.Player,
      actor.Rules, patch.Player);
    return new("player", Definitions[scene].Entry, actor, policy, Effective(scene, profile).Movement,
      Definitions[scene].Physical?.Actor(true, actor.Physical, patch.PhysicalPlayer),
      Traversal(scene, profile, actor));
  }

  public TraversalSettings? Traversal(string scene, Profile profile, ActorSpec? actor = null) =>
    Definitions[scene].Traversal?.Resolve(true, actor?.Traversal, profile.Traversal,
      Scenes[scene].TraversalPlayer, actor?.Height ?? 104);

  private static string Resolve(string owner, string path) {
    if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path))
      throw new InvalidDataException($"{owner}: expected a relative content path.");
    string root = Path.GetDirectoryName(owner)!;
    string resolved = Path.GetFullPath(path, root);
    string relative = Path.GetRelativePath(root, resolved);
    if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
      throw new InvalidDataException($"{owner}: path leaves the content directory: {path}");
    return resolved;
  }
  private static void ValidateRespawn(SceneInstance scene, System.Numerics.Vector2 feet, System.Numerics.Vector2 size, string id) {
    CombatValidation.Require(scene.Safe(feet, size), $"{id}: unsafe entry or checkpoint.");
    scene.Definition.Environment?.ValidateRespawn(new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y));
  }

}
