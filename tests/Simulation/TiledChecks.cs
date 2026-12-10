using System.Numerics;
using System.Text.Json.Nodes;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class TiledChecks {
  public static (string, Action)[] All => [
    ("Tiled firstgid, atlas geometry, all orthogonal flips and hidden collision", Visuals),
    ("Tiled layer tree, typed data, stable IDs and invalid format diagnostics", Validation),
    ("Tiled manifest extension and legacy/imported simulation equivalence", Selection),
    ("Tiled combat, checkpoint and moving platform simulation", CombatAndPlatform),
    ("Tiled physical throw, prop plate, ladder and moving grapple simulation", PhysicalAndTraversal)
  ];

  private static readonly string Content = Path.Combine(AppContext.BaseDirectory, "content");
  private static readonly string Gallery = Path.Combine("tiled", "maps", "gallery.tmj");

  private static void Check(bool pass, string message) {
    if (!pass) throw new InvalidOperationException(message);
  }

  private static void CombatAndPlatform() {
    var content = Load(Content);
    var (scene, combat) = Start(content, "k-plat:precise", new(450, 1408));
    var enemy = combat.Spawns.Single();
    Check(enemy.Actor!.Hp == 2 && enemy.Definition.Movement.WalkSpeed == 0 &&
      enemy.Definition.Traversal?.GroundDash == false, "Missing actor patch precedence or explicit false/zero.");
    Tick(combat, Actions.Primary);
    for (int i = 0; i < 35; i++) Tick(combat);
    Check(enemy.Actor is null || enemy.Actor.Hp < 2, "Melee missed imported target.");

    (_, combat) = Start(content, "k-plat:precise", new(760, 1408));
    Tick(combat);
    Check(combat.Checkpoint?.Id == "dock-checkpoint" &&
      new Vector2(combat.Checkpoint.X, combat.Checkpoint.Y) == new Vector2(768, 1408),
      "Imported checkpoint failed to activate exact spawn feet.");
    (scene, combat) = Start(content, "k-plat:precise", new(1470, 1408));
    Tick(combat, Actions.Interact);
    Tick(combat);
    Check(scene.Environment!.Signals.Contains("manual") &&
      scene.Environment.Objects.Single(o => o.Definition.Placement.Id == "manual-gate").Collider is null,
      "Imported toggle did not operate the gate.");
    var (_, atGoal) = Start(content, "k-plat:precise", new(4000, 1408));
    Tick(atGoal);
    Check(atGoal.Won, "Imported goal did not clear the course.");

    scene = new(content.Definitions["tiled-gallery"]);
    var rider = scene.Spawn(new(44, 104), new(1960, 1240));
    var deck = scene.Environment!.Objects.Single(o => o.Definition.Placement.Id == "dock-shuttle");
    for (int i = 0; i < 60; i++) scene.TickMovement(rider, new(), Actions.None, Actions.None);
    Check(deck.Area.X > 1900 && deck.Area.Y < 1240 && rider.Support?.Id == "dock-shuttle" &&
      Math.Abs(rider.Feet.X - deck.Area.X - 60) < 0.01f, "Imported path did not move and carry the player.");
  }

  private static void Fails(string root, JsonNode map, string expected) {
    string path = Path.Combine(root, Gallery);
    File.WriteAllText(path, map.ToJsonString());
    try {
      TiledImporter.Read(root, path, "invalid");
    } catch (InvalidDataException error) {
      Check(error.Message.Contains(expected, StringComparison.Ordinal) && error.Message.Contains("gallery.tmj"),
        $"Expected '{expected}', got '{error.Message}'.");
      return;
    }
    throw new InvalidOperationException($"Invalid Tiled content was accepted ({expected}).");
  }

  private static SandboxContent Load(string root) => new(Path.Combine(root, "game.json"));

  private static void PhysicalAndTraversal() {
    var content = Load(Content);
    var (scene, combat) = Start(content, "k-plat:precise", new(160, 1408));
    Tick(combat, Actions.Grab);
    Check(scene.Physical!.Carried?.Id == "throw-jar", "Could not grab imported jar.");
    for (int i = 0; i < 32; i++) Tick(combat, held: Actions.Run | Actions.Right);
    Tick(combat, Actions.Grab);
    Check(scene.Physical.Carried is null && scene.Physical.Targets.Single(p => p.Id == "throw-jar").Motor.Velocity.X > 0,
      "Imported jar did not throw.");
    for (int i = 0; i < 23; i++) Tick(combat);
    Check(combat.Spawns.Single().Actor is not { Hp: >= 2 }, "Thrown imported jar missed the imported enemy.");

    (scene, combat) = Start(content, "locomotion:river", new(1932, 1408));
    Tick(combat, held: Actions.Up);
    Check(combat.Player.Motor.Locomotion?.Region?.Id == "dock-ladder", "Imported ladder never became active.");
    (_, combat) = Start(content, "locomotion:river", new(2900, 1408));
    Tick(combat, held: Actions.Up);
    Check(combat.Player.Motor.Locomotion?.Region?.Id == "tidal-pool", "Imported water never became active.");
    (_, combat) = Start(content, "exotic:grappler", new(1960, 1408));
    Tick(combat, Actions.Grapple);
    Check(combat.Player.Motor.Locomotion?.Exotic.Anchor is null, "Solid shuttle should occlude anchor from below.");
    (_, combat) = Start(content, "exotic:grappler", new(1810, 1220));
    Tick(combat, Actions.Grapple, Actions.Right);
    Check(combat.Player.Motor.Locomotion?.Exotic.Anchor?.Id == "moving-hook", "Moving anchor was not selectable from the side.");
    (_, combat) = Start(content, "exotic:gravity", new(3300, 1408));
    Tick(combat);
    Check(combat.Player.Motor.GravitySign == -1, "Imported gravity zone did not invert the player.");

    WithContent(root => {
      var path = Path.Combine(root, Gallery);
      var map = JsonNode.Parse(File.ReadAllText(path))!;
      var placements = map["layers"]!.AsArray().Last()!["objects"]!.AsArray();
      placements.Single(p => p!["name"]!.GetValue<string>() == "plate-crate")!["x"] = 1180;
      File.WriteAllText(path, map.ToJsonString());
      (scene, combat) = Start(Load(root), "k-plat:precise", new(160, 1408));
      Tick(combat);
      Tick(combat);
      Check(scene.Environment!.Signals.Contains("crate") &&
        scene.Environment.Objects.Single(o => o.Definition.Placement.Id == "crate-gate").Collider is null,
        "Imported prop did not operate imported plate and gate.");
    });
  }

  private static void Selection() {
    WithContent(root => {
      var manifestPath = Path.Combine(root, "game.json");
      var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
      manifest["scenes"]!["custom-dock"] = "tiled/copy.json";
      manifest["entry"] = "custom-dock";
      File.Copy(Path.Combine(root, "tiled", "intro.json"), Path.Combine(root, "tiled", "copy.json"));
      File.WriteAllText(manifestPath, manifest.ToJsonString());
      var content = Load(root);
      var session = new SandboxSession(content);
      Check(session.Scene.Definition.Id == "custom-dock" && session.Map is not null &&
        session.Scene.Combat is null && session.Scene.Environment is null && session.Scene.Physical is null,
        "New manifest scene could not start as movement-only.");

      var map = session.Scene.Definition;
      var native = new SceneDefinition(map.Id, map.Bounds, [
        new("manual-solid", new(64, 640, 640, 64))
      ], map.Entry);
      var scene = new SceneInstance(native);
      var motor = scene.Spawn(session.Actor.Size);
      for (int i = 0; i < 42; i++) {
        Actions held = Actions.Right | (i is >= 10 and < 22 ? Actions.Jump : Actions.None);
        Actions press = i == 10 ? Actions.Jump : Actions.None;
        session.Scene.TickMovement(session.Actor, session.Rules.Movement, held, press);
        scene.TickMovement(motor, session.Rules.Movement, held, press);
        Check(motor.Feet == session.Actor.Feet && motor.Grounded == session.Actor.Grounded,
          $"Code-built and imported terrain diverged at tick {i}.");
      }

      manifest["scenes"]!["empty-subsystems"] = "tiled/empty.json";
      File.WriteAllText(Path.Combine(root, "tiled", "empty.json"),
        """{"map":"maps/intro.tmj","rules":{"environment":{"enabled":true},"physical":{"enabled":true},"traversal":{"enabled":true}}}""");
      File.WriteAllText(manifestPath, manifest.ToJsonString());
      var empty = Load(root).Definitions["empty-subsystems"];
      Check(empty.Combat?.Actors.Length == 0 && empty.Environment?.Enabled == true && empty.Physical?.Enabled == true &&
        empty.Traversal?.Enabled == true, "Empty enabled subsystems should instantiate from native definitions.");
    });
  }

  private static (SceneInstance, CombatScene) Start(SandboxContent content, string profileId, Vector2 feet) {
    const string Id = "tiled-gallery";
    var scene = new SceneInstance(content.Definitions[Id]);
    var player = content.Player(Id, content.Profiles.Single(p => p.Id == profileId)) with { Feet = feet };
    scene.EnableCombat(content.Catalog!, content.CombatRules[Id], content.Enemies[Id], player);
    return (scene, scene.Combat!);
  }

  private static void Tick(CombatScene combat, Actions press = Actions.None, Actions held = Actions.None) =>
    combat.Tick(combat.Player.Spawn.Movement, held | press, press, () => new(0, 0, 4224, 1664));

  private static void Validation() {
    WithContent(root => {
      string path = Path.Combine(root, Gallery);
      string original = File.ReadAllText(path);
      JsonNode Fresh() => JsonNode.Parse(original)!;
      var map = Fresh();
      var skyGroup = map["layers"]![0]!;
      skyGroup["opacity"] = 0.5;
      skyGroup["visible"] = false;
      skyGroup["layers"]![0]!["opacity"] = 0.8;
      map["layers"]![1]!["encoding"] = "csv";
      map["layers"]![1]!["compression"] = "";
      var objects = map["layers"]!.AsArray().Last()!["objects"]!.AsArray();
      var entry = objects[0]!;
      entry["class"] = "Entry";
      entry.AsObject().Remove("type");
      entry["name"] = "renamed in editor";
      var actor = objects.Single(p => p!["name"]!.GetValue<string>() == "training-target")!;
      actor.AsObject().Remove("point");
      actor["x"] = 524;
      actor["y"] = 1353;
      actor["width"] = 52;
      actor["height"] = 55;
      var inline = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "tiled", "tilesets", "signals.tsj")))!;
      inline["firstgid"] = 9;
      map["tilesets"]![1] = inline;
      File.WriteAllText(path, map.ToJsonString());
      var result = TiledImporter.Read(root, path, "test");
      Check(!result.Visuals.Layers[0].Visible && Math.Abs(result.Visuals.Layers[0].Opacity - 0.4f) < .0001f &&
        result.Visuals.Layers[0].Offset == new Vector2(-250, 24) &&
        Vector2.Distance(result.Visuals.Layers[0].Parallax, new(.315f, .3825f)) < .0001f &&
        result.Visuals.Layers[2].Name == "Hidden collision grid" && result.Visuals.Layers[3].Front,
        "Group composition or layer order differs.");
      Check(result.Ids.Contains("arrival") && result.Scene.Markers!.DefaultEntry == "start" &&
        result.Combat!.Actors[0].X == 550 && result.Combat.Actors[0].Y == 1408,
        "Class alias, stable identity or rectangle feet conversion differs.");
      var actorLayer = map["layers"]!.AsArray().Last()!;
      actorLayer["offsetx"] = 16;
      actorLayer["x"] = -1;
      File.WriteAllText(path, map.ToJsonString());
      var shifted = TiledImporter.Read(root, path, "offset");
      Check(shifted.Combat!.Actors[0].X == 502 && shifted.Combat.Checkpoints![0].X == 720 &&
        shifted.Environment!.Objects.Single(o => o.Id == "dock-shuttle").Path![0].X == 1852,
        "Object and referenced point or path did not inherit layer offsets.");
      var anchor = result.Exotic.Points!.Single(p => p.Id == "moving-hook");
      Check(anchor.Platform == "dock-shuttle" && anchor.Position == new Vector2(66, -52),
        "Anchor was not normalized relative to the platform.");

      map = Fresh();
      map["orientation"] = "hexagonal";
      Fails(root, map, "finite orthogonal");
      map = Fresh();
      map["layers"]![1]!["encoding"] = "base64";
      Fails(root, map, "native finite tile arrays");
      map = Fresh();
      map["layers"]![1]!["data"]!.AsArray().RemoveAt(0);
      Fails(root, map, "tile array length");
      map = Fresh();
      map["layers"]![1]!["data"]![0] = 0xffffffffu;
      Fails(root, map, "unknown GID");
      map = Fresh();
      map["layers"]![2]!["data"]![22 * 66] = 0x20000001u;
      Fails(root, map, "diagonal collision");
      map = Fresh();
      map["tilesets"]![1]!["firstgid"] = 8;
      Fails(root, map, "overlapping");
      map = Fresh();
      map["layers"]![1]!["data"]![0] = 4294967296L;
      Fails(root, map, "unsigned 32-bit");
      map = Fresh();
      map["layers"]![3]!["imagewidth"] = 123;
      Fails(root, map, "dimensions disagree with PNG");
      map = Fresh();
      map["tilesets"]![0]!["source"] = "../../../outside.tsj";
      Fails(root, map, "leaves content root");
      map = Fresh();
      map["layers"]!.AsArray().Last()!["objects"]![0]!["class"] = "Solid";
      Fails(root, map, "conflicting class and type");
      map = Fresh();
      map["layers"]!.AsArray().Last()!["objects"]![0]!["type"] = "UnsuspectedClass";
      Fails(root, map, "unknown gameplay class");
      map = Fresh();
      map["layers"]!.AsArray().Last()!["objects"]![0]!["properties"]![2]!["value"] = 1;
      Fails(root, map, "expected boolean");
      map = Fresh();
      map["layers"]!.AsArray().Last()!["objects"]![1]!["properties"]![0]!["value"] = "arrival";
      Fails(root, map, "duplicate gameplay ID");
      map = Fresh();
      map["layers"]!.AsArray().Last()!["objects"]![5]!["rotation"] = 15;
      Fails(root, map, "rotated objects");
      map = Fresh();
      map["layers"]!.AsArray().Last()!["objects"]![5]!["properties"]![1]!["value"] = 1;
      Fails(root, map, "reference a Spawn");
    });
  }

  private static void Visuals() {
    var content = Load(Content);
    var map = content.MapVisuals["tiled-gallery"];
    var tiles = map.Layers[1].Tiles;
    var sample = tiles.Where(t => t.Area.Y == 19 * 64 - 4).Take(8).ToArray();
    Check(sample.Length == 8 && sample.All(t => t.LocalId == 0 && t.Source == new Box(0, 0, 64, 64)) &&
      sample[^1].Gid == 0xe0000009u, "Second atlas, tileoffset or unsigned GIDs differ.");
    Check(tiles.Any(t => t.Gid == 5 && t.Source == new Box(2, 68, 64, 64)), "Atlas margin or spacing differs.");
    Check(content.Definitions["tiled-intro"].Geometry.Any(s => s.Id == "tile:3:12:9" &&
      s.Surface == Surface.RiseLeft), "Hidden layer or horizontal slope mirror failed.");

    Vector2[] corners = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
    string[] expected = ["0123", "0213", "2301", "1302", "1032", "2031", "3210", "3120"];
    for (uint flags = 0; flags < 8; flags++) {
      var (gid, transform) = TileTransform.Decode((flags << 29) | 0x10000009u);
      string actual = string.Concat(corners.Select(c => Array.IndexOf(corners, transform.SourceAt(c))));
      Check(gid == 9 && actual == expected[flags], $"Orthogonal corner order or reserved bit mismatch for {flags}.");
    }
  }

  private static void WithContent(Action<string> test) {
    string root = Directory.CreateTempSubdirectory("kplat-tiled-").FullName;
    try {
      foreach (string file in Directory.EnumerateFiles(Content, "*", SearchOption.AllDirectories)) {
        string target = Path.Combine(root, Path.GetRelativePath(Content, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
      }
      test(root);
    } finally {
      Directory.Delete(root, true);
    }
  }
}
