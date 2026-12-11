using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public Manifest Manifest { get; }
  public SceneRules Rules { get; }
  public Profile[] Profiles { get; }
  public IReadOnlyDictionary<string, ScenePatch> Scenes { get; }
  public string InputPath { get; }
  public string ArtPath { get; }
  public CombatCatalog? Catalog { get; }
  public Dictionary<string, CombatSprite>? CombatSprites { get; private set; }
  public bool HasExoticArt { get; private set; }
  public IReadOnlyDictionary<string, EnvironmentSpec> EnvironmentCatalog { get; }
  public IReadOnlyDictionary<string, PhysicalSpec> PropCatalog { get; }
  public IReadOnlyDictionary<string, VehicleContent> VehicleDefinitions { get; }
  public string[] EnvironmentArt { get; }
  public string[] PhysicalArt { get; }
  public IReadOnlyDictionary<string, MapVisuals> MapVisuals { get; }
  public IReadOnlyDictionary<string, SceneDefinition> Definitions { get; }
  public IReadOnlyDictionary<string, CombatRules> CombatRules { get; }
  public IReadOnlyDictionary<string, CombatSpawn[]> Enemies { get; }

  private readonly string contentRoot;
  private readonly Dictionary<(string Owner, string File), string>? imageReferences;

  public SandboxContent(string path, string? root = null, bool keepImagePaths = false) {
    if (keepImagePaths) imageReferences = [];
    path = Path.GetFullPath(path);
    contentRoot = Path.GetFullPath(root ?? Path.GetDirectoryName(path)!);
    path = ContentPath.Resolve(contentRoot, Path.Combine(contentRoot, "index"), Path.GetRelativePath(contentRoot, path));
    Manifest = ContentJson.Read<Manifest>(path);
    if ((Manifest.Id != "k-plat:sandbox" && !GameLibrary.ValidId(Manifest.Id)) || Manifest.Scenes is null || (Manifest.Profiles is null || Manifest.Profiles.Length < (Manifest.Characters is null ? 2 : 1)) ||
        string.IsNullOrEmpty(Manifest.Entry) || !Manifest.Scenes.ContainsKey(Manifest.Entry))
      throw new InvalidDataException($"{path}: expected a valid manifest ID, valid entry and required profile list.");
    string rulesPath = Resolve(path, Manifest.Rules);
    Rules = ContentJson.Read<SceneRules>(rulesPath);
    InputPath = Resolve(path, Manifest.Input);
    ArtPath = Resolve(path, Manifest.Art);
    Profiles = Manifest.Profiles.Select(file => ContentJson.Read<Profile>(Resolve(path, file))).ToArray();
    if (Profiles.Any(p => string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Name) || p.Movement is null) ||
        Profiles.Select(p => p.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Profiles.Length)
      throw new InvalidDataException($"{path}: profiles require unique IDs, names and movement objects.");
    if (Manifest.Scenes.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Manifest.Scenes.Count)
      throw new InvalidDataException($"{path}: scene IDs collide by case.");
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
    var visuals = new Dictionary<string, MapVisuals>(StringComparer.Ordinal);
    MapVisuals = visuals;
    CombatRules = rules;
    Enemies = enemies;
    CombatValidation.Require(Manifest.Characters is not null || Profiles.Count(p => !p.CombatOnly) >= 2 &&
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
    var vehicleCatalog = ReadVehicles(path);
    EnvironmentCatalog = environmentCatalog;
    PropCatalog = propCatalog;
    VehicleDefinitions = vehicleCatalog;
    foreach (var (id, patch) in Scenes) {
      try {
        CombatValidation.Id(id);
        string scenePath = Resolve(path, Manifest.Scenes[id]);
        TiledMap? map = patch.Map is string fileName
          ? TiledImporter.Read(contentRoot, ContentPath.Resolve(contentRoot, scenePath, fileName), id) : null;
        CombatRules combatRules = CombatRuleResolver.Scene(Rules.Combat, patch.Rules?.Combat);
        rules.Add(id, combatRules);
        CombatRuleResolver.Actor(true, patch.Player, null);
        CombatCourse? course = patch.CombatCourse is string coursePath
          ? ContentJson.Read<CombatCourse>(Resolve(scenePath, coursePath)) : null;
        Exclusive(course, map?.Combat, id, "combat");
        course ??= map?.Combat;
        CombatValidation.Require(course is null || course.Actors is not null, $"{id}: combat course requires actors.");
        if (map is not null && combatRules.Enabled) course ??= new([]);
        SceneDefinition layout = map?.Scene ?? Course.Build(id, course);
        CombatValidation.Require(map is not null || course is null || layout.Combat is not null,
          $"{id}: combat course requires a combat layout.");
        if (map is not null) visuals.Add(id, map.Visuals);
        EnvironmentLayoutData? data = patch.EnvironmentCourse is string environmentPath
          ? ContentJson.Read<EnvironmentLayoutData>(Resolve(scenePath, environmentPath)) : null;
        Exclusive(data, map?.Environment, id, "environment");
        data ??= map?.Environment;
        if (map?.Combat is not null && !combatRules.Enabled && course is { Actors.Length: 0 } &&
            course.Checkpoints?.Length == 0 && course.Pickups?.Length == 0 && course.Goal is Box movementGoal) {
          CombatValidation.Require(data?.Goal is null, $"{id}: map goal conflicts with environment sidecar goal.");
          data = new(data?.Objects ?? [], movementGoal);
          course = null;
        }
        CombatValidation.Require(data is null || data.Objects is not null, $"{id}: environment course requires objects.");
        var environment = new EnvironmentDefinition(Rules.Environment, patch.Rules?.Environment,
          environmentCatalog, data?.Objects ?? [], layout.Bounds, data?.Goal);
        CombatValidation.Require(map is not null || !environment.Enabled || data is not null, $"{id}: enabled environment requires course data.");
        CombatValidation.Require(!environment.Enabled || combatRules.Enabled || !environment.Objects.Any(o => o.Enabled &&
          (o.Damage && o.Spec.Kind is ("hazard" or "trap" or "crusher") && (o.Spec.Damage > 0 || o.Spec.Lethal) &&
            (o.Spec.Teams?.Contains("player") ?? true) ||
           o.Spec.RewardHp > 0 || o.Spec.RewardAmmo > 0 || o.Spec.RewardScore > 0 ||
           o.Spec.Hits?.Any(h => h is "melee" or "projectile" or "throw") == true)),
          $"{id}: enabled damage, combat rewards and attack hits require combat.");
        var props = patch.PhysicalCourse is string propPath
          ? ContentJson.Read<PhysicalPlacement[]>(Resolve(scenePath, propPath)) : map?.Props ?? [];
        Exclusive(patch.PhysicalCourse, map is { Props.Length: > 0 } ? map.Props : null, id, "physical");
        var physical = new PhysicalDefinition(Rules.Physical, patch.Rules?.Physical, propCatalog, props,
          combatRules.Enabled, patch.PhysicalPlayer);
        var regions = patch.TraversalCourse is string traversalPath
          ? ContentJson.Read<TraversalRegion[]>(Resolve(scenePath, traversalPath)) : map?.Regions ?? [];
        Exclusive(patch.TraversalCourse, map is { Regions.Length: > 0 } ? map.Regions : null, id, "traversal region");
        var exotic = patch.ExoticCourse is string exoticPath
          ? ContentJson.Read<ExoticCourseData>(Resolve(scenePath, exoticPath)) : null;
        bool importedExotic = map is not null && (map.Exotic.Points!.Length > 0 || map.Exotic.Zones!.Length > 0);
        Exclusive(exotic, importedExotic ? map!.Exotic : null, id, "exotic");
        if (importedExotic) exotic = map!.Exotic;
        var traversal = new TraversalDefinition(Rules.Traversal, patch.Rules?.Traversal, regions, layout.Bounds,
          exotic?.Points, exotic?.Zones);
        traversal.Resolve(false);
        traversal.Resolve(true, placement: patch.TraversalPlayer);
        HasExoticArt |= traversal.Enabled && (traversal.GrapplePoints.Count > 0 || traversal.GravityZones.Count > 0);
        foreach (var profile in Profiles.Where(p => p.Actor is null))
          HasExoticArt |= traversal.Resolve(true, profile: profile.Traversal, placement: patch.TraversalPlayer,
            height: 104)?.UsesExoticTraversal == true;
        var vehicleSpawns = ResolveVehicles(id, scenePath, patch, map, layout, combatRules, traversal, vehicleCatalog);
        var markers = layout.Markers;
        if (patch.SavePoints is not null || patch.SaveEntries is not null) {
          CombatValidation.Require(map is null, $"{id}: place save points in the Tiled map.");
          markers ??= new("default", new Dictionary<string, System.Numerics.Vector2> { ["default"] = layout.Entry },
            [], new Dictionary<string, Box>());
          var entries = new Dictionary<string, System.Numerics.Vector2>(markers.Entries, StringComparer.Ordinal);
          foreach (var (name, entry) in patch.SaveEntries ?? [])
            CombatValidation.Require(name != "default" && entries.TryAdd(name, entry.Vector), $"{id}/{name}: duplicate or reserved entry.");
          markers = markers with { Entries = entries, SavePoints = patch.SavePoints ?? markers.SavePoints };
        }
        if (patch.Dialogue is { } dialogue) {
          CombatValidation.Require(map is null, $"{id}: place dialogue markers in the Tiled map.");
          markers ??= new("default", new Dictionary<string, System.Numerics.Vector2> { ["default"] = layout.Entry },
            [], new Dictionary<string, Box>());
          markers = markers with { Dialogue = dialogue };
        }
        if (patch.Events is { } events) {
          CombatValidation.Require(map is null, $"Place {id} event triggers in the Tiled map.");
          markers ??= new("default", new Dictionary<string, System.Numerics.Vector2> { ["default"] = layout.Entry },
            [], new Dictionary<string, Box>());
          markers = markers with { Events = Array.AsReadOnly(events) };
        }
        SceneDefinition definition = new(layout.Id, layout.Bounds, layout.Geometry, layout.Entry, course, environment, physical, traversal, markers, patch.Rules?.Travel, vehicleSpawns,
          patch.Rules?.Vehicles?.ShowHud ?? Rules.Vehicles?.ShowHud ?? true, vehicleCatalog.Keys.ToHashSet(StringComparer.Ordinal));
        if (map is not null) {
          ValidateMapIds(definition, map);
          environment.ValidatePaths(definition.Geometry);
          CombatValidation.Require(environment.Enabled || data?.Goal is null, $"{id}: a noncombat goal requires environment.");
        }
        var probe = new SceneInstance(definition);
        definitions.Add(id, definition);
        CombatValidation.Require(course is null || definition.Combat is not null && Catalog is not null,
          $"{id}: combat course requires a combat layout and catalog.");
        CombatValidation.Require(!combatRules.Enabled || course is not null, $"{id}: enabled combat requires course data.");
        if (course is null) {
          if (Manifest.Characters is null)
            foreach (var size in new System.Numerics.Vector2[] { new(44, 104), new(52, 110) })
              ValidateEntries(probe, size, id);
          continue;
        }
        CombatValidation.Course(definition, Catalog!);
        enemies.Add(id, course.Actors!.Select(placement => {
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
        if (Manifest.Characters is not null) continue;
        foreach (Profile profile in Profiles.Where(p => p.Actor is not null)) {
          CombatSpawn player = Player(id, profile);
          HasExoticArt |= player.Traversal?.UsesExoticTraversal == true &&
            (!profile.ExoticOnly || patch.ExoticCourse is not null || importedExotic);
          System.Numerics.Vector2 size = new(player.Spec.Width, player.Spec.Height);
          ValidateEntries(probe, size, id);
          foreach (CheckpointSpec point in course.Checkpoints ?? [])
            ValidateRespawn(probe, new(point.X, point.Y), size, $"{point.Id} ({profile.Id})", map is not null);
        }
      } catch (Exception error) when (error is InvalidDataException or IOException) {
        throw new InvalidDataException($"{Manifest.Scenes[id]}{(patch.Map is null ? "" : $" ({patch.Map})")}: {error.Message}", error);
      }
    }

    TravelValidation.Graph(Definitions.Values, Rules.Travel);
    LoadLoadout(path, environmentCatalog);
    LoadCharacters(path);
    ValidateLoadoutCharacters();
    ValidateVehicleEligibility(vehicleCatalog);
    LoadRpg(path);
    LoadParty(path);
    ReadDialogue(path);
    ReadAdventure(path);
    ReadEvents(path);
    LoadWorld(path);
    ValidateDialogue();
    ValidateAdventure();
    ValidateEvents();
    ValidateSavePolicy("none");
    foreach (var scene in Definitions.Values.Where(_ => Manifest.Characters is null)) {
      foreach (var exit in scene.Markers?.Exits ?? [])
        CombatValidation.Require(Profiles.Any(p => Eligible(scene.Id, p) && Eligible(exit.Scene, p)),
          $"{scene.Id}/{exit.Id}: no mutually eligible profile.");
      if (!CombatRules[scene.Id].Enabled || scene.Markers is not { } markers) continue;
      foreach (var profile in Profiles.Where(p => Eligible(scene.Id, p))) {
        var probe = new SceneInstance(scene);
        var spawn = Player(scene.Id, profile);
        probe.EnableCombat(Catalog!, CombatRules[scene.Id], Enemies[scene.Id], spawn);
        foreach (var (name, feet) in markers.Entries)
          CombatValidation.Require(probe.SafeArrival(feet, new(spawn.Spec.Width, spawn.Spec.Height)),
            $"{scene.Id}/{name}: occupied entry for {profile.Id}.");
      }
    }

    EnvironmentArtwork.Validate(ArtPath, EnvironmentArt.Concat(PhysicalArt));
    var actorSprite = ContentJson.Read<SpriteSpec>(Resolve(Path.Combine(ArtPath, "index"), "sprite.json"));
    CombatValidation.Require(actorSprite.Width is >= 1 and <= 1024 && actorSprite.Height is >= 1 and <= 1024 &&
      actorSprite.FootX >= 0 && actorSprite.FootX <= actorSprite.Width && actorSprite.FootY >= 0 && actorSprite.FootY <= actorSprite.Height &&
      actorSprite.Scale is >= 0.1f and <= 8, "Invalid player sprite frame, anchor or scale.");
    EnvironmentArtwork.Validate(ArtPath, ["actor"], actorSprite.Width * 7, actorSprite.Height);
    EnvironmentArtwork.Validate(ArtPath, ["solid", "slope"], 64, 64);
    EnvironmentArtwork.Validate(ArtPath, ["one-way"], 64, 16);
    if (Definitions.Values.Any(scene => scene.Traversal?.Enabled == true)) {
      var sprite = ContentJson.Read<SpriteSpec>(Resolve(Path.Combine(ArtPath, "index"), "traversal-sprite.json"));
      CombatValidation.Require(sprite.Width is >= 1 and <= 1024 && sprite.Height is >= 1 and <= 1024 &&
        sprite.FootX >= 0 && sprite.FootX <= sprite.Width && sprite.FootY >= 0 && sprite.FootY <= sprite.Height &&
        sprite.Scale is >= 0.1f and <= 8, "Invalid traversal pose frame, anchor or scale.");
      EnvironmentArtwork.Validate(ArtPath, ["traversal-poses"], sprite.Width * 6, sprite.Height);
      EnvironmentArtwork.Validate(ArtPath, ["traversal-regions"]);
    }
    if (HasExoticArt) {
      var pose = ContentJson.Read<SpriteSpec>(Resolve(Path.Combine(ArtPath, "index"), "exotic-sprite.json"));
      CombatValidation.Require(pose.Width is >= 1 and <= 1024 && pose.Height is >= 1 and <= 1024 &&
        pose.FootX >= 0 && pose.FootX <= pose.Width && pose.FootY >= 0 && pose.FootY <= pose.Height &&
        pose.Scale is >= 0.1f and <= 8, "Invalid exotic pose frame, anchor or scale.");
      EnvironmentArtwork.Validate(ArtPath, ["exotic-poses"], pose.Width * 4, pose.Height);
      EnvironmentArtwork.Validate(ArtPath, ["exotic-markers"]);
    }
    foreach (var (id, definition) in Definitions)
      CombatValidation.Require(Manifest.Characters is not null || Profiles.Any(p => Eligible(id, p)),
        $"{definition.Id}: no compatible profile.");

    foreach (var scene in Scenes.Where(_ => Manifest.Characters is null))
      foreach (var profile in Profiles)
        try {
          Effective(scene.Key, profile);
        } catch (InvalidDataException error) {
          throw new InvalidDataException($"{path} ({Manifest.Rules}, scene {Manifest.Scenes[scene.Key]}, profile {profile.Id}): {error.Message}", error);
        }
  }

  public ResolvedRules Effective(string scene, Profile profile, TuningPatch? session = null) {
    ScenePatch patch = Scenes[scene];
    var archetype = CombatRules[scene].Enabled && profile.Actor is { } actor ? Catalog!.Actors[actor].Movement : null;
    return RuleResolver.Resolve(Rules, patch.Rules ?? new(), archetype ?? new(), patch.Placement ?? new(),
      session, profile: profile.Movement);
  }

  public bool Eligible(string scene, Profile profile) =>
    (Definitions[scene].Traversal?.Enabled == true || !profile.TraversalOnly) &&
    (!profile.ExoticOnly || Definitions[scene].Traversal is { Enabled: true } t &&
      (Scenes[scene].ExoticCourse is not null || t.GrapplePoints.Count + t.GravityZones.Count > 0)) &&
    (CombatRules[scene].Enabled ? profile.Actor is not null : !profile.CombatOnly || Rules.Travel?.Available == true &&
      (Definitions[scene].Travel?.AllowCombatProfiles ?? Rules.Travel.AllowCombatProfiles ?? false));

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

  private string Resolve(string owner, string path) {
    if (imageReferences?.GetValueOrDefault((owner, path)) is { } captured) return captured;
    string resolved = ContentPath.Resolve(contentRoot, owner, path);
    if (Path.GetExtension(resolved).Equals(".png", StringComparison.OrdinalIgnoreCase))
      imageReferences?.Add((owner, path), resolved);
    return resolved;
  }

  private static void Exclusive(object? sidecar, object? imported, string id, string category) =>
    CombatValidation.Require(sidecar is null || imported is null, $"{id}: choose map or sidecar for {category} placements.");

  private static void ValidateEntries(SceneInstance probe, System.Numerics.Vector2 size, string id) {
    if (probe.Definition.Markers is not { } markers) {
      ValidateRespawn(probe, probe.Definition.Entry, size, id);
      return;
    }
    foreach (var (name, feet) in markers.Entries) ValidateRespawn(probe, feet, size, $"{id}/{name}", true);
  }

  private static void ValidateMapIds(SceneDefinition scene, TiledMap map) {
    HashSet<string> ids = new(map.Ids, StringComparer.Ordinal) { "player" };
    CombatValidation.Require(!map.Ids.Contains("player"), $"{scene.Id}: 'player' is reserved.");
    IEnumerable<string> other = [];
    if (map.Combat is null && scene.Combat is { } combat)
      other = other.Concat(combat.Actors.Select(a => a.Id)).Concat((combat.Checkpoints ?? []).Select(c => c.Id))
        .Concat((combat.Pickups ?? []).Select(p => p.Id));
    if (map.Environment is null) other = other.Concat(scene.Environment!.Objects.Select(o => o.Placement.Id));
    if (map.Props.Length == 0) other = other.Concat(scene.Physical!.Props.Select(p => p.Placement.Id));
    if (map.Regions.Length == 0) other = other.Concat(scene.Traversal!.Regions.Select(r => r.Id));
    if (map.Exotic.Points!.Length + map.Exotic.Zones!.Length == 0)
      other = other.Concat(scene.Traversal!.GrapplePoints.Select(p => p.Id)).Concat(scene.Traversal.GravityZones.Select(z => z.Id));
    foreach (string id in other)
      CombatValidation.Require(ids.Add(id), $"{scene.Id}: duplicate gameplay ID '{id}'.");
  }

  private static void ValidateRespawn(SceneInstance scene, System.Numerics.Vector2 feet, System.Numerics.Vector2 size,
    string id, bool mustStand = false) {
    CombatValidation.Require(scene.Safe(feet, size), $"{id}: unsafe entry or checkpoint.");
    scene.Definition.Environment?.ValidateRespawn(new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y));
    CombatValidation.Require(!mustStand || scene.Spawn(size, feet).Grounded, $"{id}: entry or checkpoint needs initial support.");
  }
}
