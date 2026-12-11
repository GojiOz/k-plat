using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class TravelChecks {
  public static (string, Action)[] All => [
    ("native travel named arrival, ordinal and priority, reciprocal latch and inactive tick", Native),
    ("native travel invalid references, blocked entry, and failed request retry", Rejection),
    ("native frozen destination platform blocks authored arrival until clear", MovingArrival),
    ("native key transaction, switch arbitration and departure occupancy", Keys),
    ("native active ticks, hit-stop, reentry and reset provenance", Lifecycle),
    ("camera zones priority, fixed center, forced tick clamp, and restoration", Camera),
    ("Tiled named travel, interaction, pause/focus, and F2", ImportedSession),
    ("Tiled combat resources, checkpoint, permanent/reentry actors, and reset provenance", ImportedCombat),
    ("Tiled carry, transfer identity, return and blocked atomicity", ImportedProps),
    ("fresh stage arrival preserves the travelled prop and suppresses its rebuilt origin", FreshProp),
    ("Tiled foreign prop recovery returns one lifetime to the origin", ImportedRecovery),
    ("Tiled drop door leaves the held prop settling in the source", ImportedDrop)
  ];

  private static readonly TravelRules Game = new(Available: true, Enabled: true);
  private static readonly Vector2 Size = new(44, 104);
  private static readonly Box Door = new(60, 360, 100, 140);
  private static readonly Box View = new(0, 0, 1920, 1080);
  private static SandboxContent Content() => new(Path.Combine(AppContext.BaseDirectory, "content", "game.json"));

  private static void Camera() {
    Box world = new(0, 0, 3000, 700);
    var forced = new CameraZone("scroll", new(0, 0, 2500, 500), world, 2, "forced",
      new(Zoom: 2, DeadX: 0), Vector2.UnitX, 600);
    var locked = new CameraZone("lock", new(800, 0, 200, 500), new(500, 0, 700, 700), 7, "fixed", new(Zoom: 3));
    var scene = new SceneInstance(Room("camera", new(100, 500), zones: [forced, locked]));
    var actor = scene.Spawn(Size);
    var camera = new ZoneCamera();
    camera.Update(scene.Definition, actor, new(1.25f), null, true, false);
    Vector2 original = camera.Camera.Center;
    camera.Update(scene.Definition, actor, new(1.25f), null, false, false);
    Check(camera.Camera.Center == original && camera.Progress == 0, "Forced scroll advanced during suspension.");
    for (int i = 0; i < 300; i++) camera.Update(scene.Definition, actor, new(1.25f), null, false, true);
    Check(camera.Zone == forced && camera.Viewport.Right == world.Right && camera.Progress > 1000,
      "Forced scroll missed its end clamp or used the wrong viewport.");
    actor = scene.Spawn(Size, new(900, 500));
    camera.Update(scene.Definition, actor, new(1.25f), null, false, true);
    Check(camera.Zone == locked && camera.Camera.Center == new Vector2(850, 350) && camera.Settings.Zoom == 3,
      "Higher priority fixed camera did not lock.");
    actor = scene.Spawn(Size, new(2700, 500));
    camera.Update(scene.Definition, actor, new(1.25f), null, false, true);
    Check(camera.Zone is null && camera.Settings.Zoom == 1.25f && camera.Bounds == scene.Definition.Bounds,
      "Zone values leaked after departure.");
  }

  private static void Check(bool passed, string message) {
    if (!passed) throw new InvalidOperationException(message);
  }

  private static void ImportedCombat() {
    var content = Content();
    string gallery = "tiled-gallery", intro = "tiled-intro", pump = "tiled-pump";
    var profile = content.Profiles.Single(p => p.Id == "hybrid");
    var rooms = new Dictionary<string, TravelTarget>();
    TravelTarget Target(string id, bool reentry) {
      if (id != pump && rooms.TryGetValue(id, out var cached)) return cached;
      return rooms[id] = Make(content, id, profile, content.Definitions[id].Entry);
    }
    var travel = new SceneTravel(content.Rules.Travel);
    var start = rooms[gallery] = Make(content, gallery, profile, new(85, 1408));
    var combat = start.Scene.Combat!;
    combat.Tick(new(), Actions.Special, Actions.Special, () => View);
    int? ammo = combat.Player.Ammo;
    float hp = combat.Player.Hp;
    var west = travel.Tick(start.Scene, combat.Player.Motor, new(), Actions.Left, Actions.Interact,
      Actions.None, (_, _) => View, Target).Arrival;
    Check(west?.Scene.Definition.Id == intro && travel.State?.Ammo == ammo, "Combat state did not become dormant.");
    var introExit = west!.Scene.Definition.Markers!.Exits.Single();
    var atEast = west.Scene.Spawn(Size, new(introExit.Area.X + 20, 640));
    var back = travel.Tick(west.Scene, atEast, new(), Actions.None, Actions.None,
      Actions.None, (_, _) => View, Target).Arrival;
    Check(back?.Scene == start.Scene && combat.Player.Ammo == ammo && combat.Player.Hp == hp,
      "Cached combat player restored stale resources.");

    var checkpoint = Make(content, gallery, profile, new(760, 1408));
    var checkedCombat = checkpoint.Scene.Combat!;
    checkedCombat.Tick(new(), Actions.None, Actions.None, () => View);
    // Use the out-of-bounds spawn for an isolated death tick without altering geometry.
    var falling = Make(content, gallery, profile, new(400, 1700));
    var death = travel.Tick(falling.Scene, falling.Scene.Combat!.Player.Motor, new(), Actions.Interact,
      Actions.Interact, Actions.None, (_, _) => View, Target);
    Check(death.Died && death.Arrival is null && checkedCombat.Checkpoint?.Id == "dock-checkpoint",
      "Death tick traveled or the imported checkpoint did not activate.");

    var reactor = Target(pump, false);
    Check(reactor.Scene.Combat!.Spawns.Single().Definition.Policy.Respawn == "never" &&
      combat.Spawns.Single().Definition.Policy.Respawn == "reentry", "Authored renewal policies were lost.");
    Check(reactor.Scene.Environment is null && travel.Lifecycle(reactor.Scene.Definition) == "resetOnReentry",
      "Pump room lifecycle did not resolve.");
  }

  private static void ImportedDrop() {
    var content = Content();
    const string Gallery = "tiled-gallery", Pump = "tiled-pump";
    var profile = content.Profiles[0];
    var layout = content.Definitions[Pump];
    var markers = layout.Markers!;
    var authoredDrop = markers.Exits.Single(e => e.Held == "drop");
    var source = new SceneInstance(new(layout.Id, layout.Bounds, layout.Geometry, layout.Entry,
      layout.Combat, layout.Environment, layout.Physical, layout.Traversal,
      markers with { Exits = [authoredDrop with { Area = new(530, 512, 100, 128) }] }, layout.Travel)) {
      TravelEnabled = true
    };
    var spawn = content.Player(Pump, profile) with { Feet = new(555, 640) };
    var combat = source.EnableCombat(content.Catalog!, content.CombatRules[Pump], content.Enemies[Pump], spawn);
    var destination = Make(content, Gallery, profile, new(836, 1408));
    var travel = new SceneTravel(content.Rules.Travel);
    SceneTick Step(Actions edge) =>
      travel.Tick(source, combat.Player.Motor, new(), edge, edge, Actions.None, (_, _) => View, (_, _) => destination);
    Step(Actions.Grab);
    var prop = source.Physical!.Carried;
    Check(prop?.Id == "inspection-crate", "Drop door fixture could not grab the inspection crate.");
    var arrival = Step(Actions.Interact).Arrival;
    Check(arrival?.Scene == destination.Scene && prop is { Held: false, Settling: true, Present: true } &&
      source.Physical.Targets.Contains(prop) && !destination.Scene.Physical!.Targets.Contains(prop),
      travel.Blocked ?? "The drop door did not leave the exact prop settling in the source.");
  }

  private static void ImportedProps() {
    var content = Content();
    string gallery = "tiled-gallery", pump = "tiled-pump";
    var profile = content.Profiles[0];
    var travel = new SceneTravel(content.Rules.Travel);
    var from = Make(content, gallery, profile, new(900, 1408));
    var to = Make(content, pump, profile, new(160, 640));
    TravelTarget? Resolve(string id, bool reentry) => id == pump ? to : id == gallery ? from : null;
    var rejectRoom = Make(content, gallery, profile, new(126, 1408));
    var rejectMotor = rejectRoom.Scene.Combat!.Player.Motor;
    travel.Tick(rejectRoom.Scene, rejectMotor, new(), Actions.Grab, Actions.Grab,
      Actions.None, (_, _) => View, Resolve);
    var jar = rejectRoom.Scene.Physical!.Carried;
    Check(jar?.Id == "throw-jar", "Reject fixture did not grab the jar.");
    travel.Tick(rejectRoom.Scene, rejectMotor, new(), Actions.None, Actions.Interact,
      Actions.None, (_, _) => View, (_, _) => Make(content, "tiled-intro", profile, new(1472, 640)));
    Check(rejectRoom.Scene.Physical.Carried == jar && travel.Blocked?.Contains("Put down") == true,
      "Default reject door detached a held entity.");
    var motor = from.Scene.Combat!.Player.Motor;
    travel.Tick(from.Scene, motor, new(), Actions.Grab, Actions.Grab,
      Actions.None, (_, _) => View, Resolve);
    var prop = from.Scene.Physical!.Carried;
    Check(prop?.Id == "travel-crate", "Transfer fixture did not grab the authored crate.");
    var rejected = travel.Tick(from.Scene, motor, new(), Actions.None, Actions.Interact,
      Actions.None, (_, _) => View, (_, _) => null);
    Check(rejected.Arrival is null && from.Scene.Physical.Carried == prop, "Rejected transfer detached the crate.");
    var accepted = travel.Tick(from.Scene, motor, new(), Actions.None, Actions.Interact,
      Actions.None, (_, _) => View, Resolve).Arrival;
    Check(accepted?.Scene == to.Scene && to.Scene.Physical!.Carried == prop &&
      prop!.Origin == gallery && !from.Scene.Physical.Targets.Contains(prop), travel.Blocked ?? "Live crate did not transfer.");
    var returned = travel.Tick(to.Scene, accepted!.Actor, new(), Actions.None, Actions.Interact,
      Actions.None, (_, _) => View, Resolve).Arrival;
    Check(returned?.Scene == from.Scene && from.Scene.Physical.Carried == prop &&
      !to.Scene.Physical!.Targets.Contains(prop!) && from.Scene.Physical.Targets.Count(t => t.Id == prop!.Id) == 1,
      travel.Blocked ?? "Return duplicated or lost the transferred crate.");
  }

  private static void FreshProp() {
    var content = Content();
    const string Gallery = "tiled-gallery", Pump = "tiled-pump";
    var profile = content.Profiles[0];
    var travel = new SceneTravel(content.Rules.Travel);
    var origin = Make(content, Gallery, profile, new(900, 1408));
    var room = Make(content, Pump, profile, new(160, 640));
    var controller = origin.Scene.Combat!.Player.Motor;
    travel.Tick(origin.Scene, controller, new(), Actions.Grab, Actions.Grab,
      Actions.None, (_, _) => View, (_, _) => room);
    var prop = origin.Scene.Physical!.Carried!;
    var outgoing = origin.Scene.Definition.Markers!.Exits.Single(e => e.Held == "transfer");
    var arrived = travel.TryArrival(origin.Scene, controller, outgoing, (_, _) => room, new());
    Check(arrived is not null && room.Scene.Physical!.Carried == prop, "Stage transfer lost the original prop.");
    var rebuilt = Make(content, Gallery, profile, new(836, 1408));
    var back = room.Scene.Definition.Markers!.Exits.Single(e => e.Held == "transfer");
    var returned = travel.TryArrival(room.Scene, arrived!.Actor, back, (_, _) => rebuilt, new(Fresh: true));
    Check(returned?.Scene == rebuilt.Scene && rebuilt.Scene.Physical!.Carried == prop &&
      rebuilt.Scene.Physical.Targets.Count(p => p.Id == prop.Id) == 1 &&
      !origin.Scene.Physical.Targets.Contains(prop) && !room.Scene.Physical!.Targets.Contains(prop),
      travel.Blocked ?? "Fresh stage arrival duplicated or replaced the travelled prop.");
  }

  private static void ImportedRecovery() {
    var content = Content();
    string gallery = "tiled-gallery", pump = "tiled-pump";
    var from = Make(content, gallery, content.Profiles[0], new(900, 1408));
    var to = Make(content, pump, content.Profiles[0], new(160, 640));
    var travel = new SceneTravel(content.Rules.Travel);
    TravelTarget Resolve(string id, bool reentry) => id == gallery ? from : to;
    SceneTick Step(TravelTarget room, Actions edge = Actions.None) =>
      travel.Tick(room.Scene, room.Scene.Combat!.Player.Motor, new(), edge, edge, Actions.None,
        (_, _) => View, Resolve);
    Step(from, Actions.Grab);
    var prop = from.Scene.Physical!.Carried!;
    Check(Step(from, Actions.Context).Arrival?.Scene == to.Scene && to.Scene.Physical!.Carried == prop,
      "Context at a transfer door threw the held crate.");
    to.Scene.Physical!.RequestReset();
    Check(!prop.Present && !to.Scene.Physical.Targets.Contains(prop),
      "Foreign prop remained in the death room after origin recovery was requested.");
    Check(Step(to, Actions.Interact).Arrival?.Scene == from.Scene, "Return route failed after recovery request.");
    int lifetime = prop.Lifetime;
    for (int i = 0; i < 100; i++) Step(from);
    Check(prop.Present && prop.Lifetime == lifetime + 1 && prop.Motor.Feet == new Vector2(947, 1408) &&
      from.Scene.Physical.Targets.Count(t => t.Id == prop.Id) == 1 && !to.Scene.Physical.Targets.Contains(prop),
      "Recovery duplicated the prop, renewed it twice, or used the foreign scene's coordinates.");
  }

  private static void ImportedSession() {
    var content = Content();
    var session = new SandboxSession(content);
    void Frame(Actions held = Actions.None, Actions edge = Actions.None, bool focused = true, double elapsed = FixedStep.Seconds) =>
      session.Advance(elapsed, held, edge, focused);
    for (int i = 0; i < 8; i++) Frame(edge: Actions.Scene);
    Check(session.Scene.Definition.Id == "tiled-intro", "F3 failed to reach the imported introduction.");
    Frame(edge: Actions.Pause);
    Vector2 before = session.Actor.Feet;
    Frame(Actions.Right | Actions.Run, elapsed: .25);
    Check(session.Actor.Feet == before, "Pause did not suspend movement.");
    Frame(edge: Actions.Pause);
    Frame(Actions.Right, focused: false, elapsed: .25);
    Frame(Actions.Right, focused: true, elapsed: .25);
    Check(session.Actor.Feet == before, "Focus loss or regain advanced simulation.");
    Frame();
    for (int i = 0; i < 230 && session.Scene.Definition.Id == "tiled-intro"; i++)
      Frame(Actions.Right | Actions.Run, elapsed: i % 2 == 0 ? .1 : FixedStep.Seconds);
    Check(session.Scene.Definition.Id == "tiled-gallery" &&
      session.Actor.Feet == new Vector2(160, 1408) && session.Scene.Combat?.TickIndex == 0,
      "The imported route did not land at the named entry or ran post-transition ticks.");
    Frame(edge: Actions.Reset);
    Check(session.Scene.Combat?.TickIndex == 0 && session.TravelDebug.Contains("visits 0"),
      "F2 did not clear visit and scene state.");
  }

  private static void Keys() {
    var route = new SceneExit("door", Door, "right", "named", "interact", Signal: "enabled",
      Key: "amber", ConsumeKey: true);
    SceneDefinition native = Room("left", new(100, 500), [route]);
    var environment = new EnvironmentDefinition(new(true, true), null, new Dictionary<string, EnvironmentSpec> {
      ["key"] = new("key", "key"), ["plate"] = new("plate", "plate"),
      ["switch"] = new("switch", "switch", Mode: "toggle")
    }, [
      new("key", "key", new(80, 460, 40, 40), Key: "amber"),
      new("plate", "plate", new(65, 485, 75, 15), Signal: "occupied"),
      new("switch", "switch", new(82, 440, 36, 60), Signal: "enabled")
    ], native.Bounds);
    var source = new SceneInstance(new(native.Id, native.Bounds, native.Geometry, native.Entry,
      environment: environment, markers: native.Markers));
    var destination = new SceneInstance(Room("right", new(100, 500)));
    var invalid = new SceneInstance(Room("right", new(100, 500), block: true));
    var travel = new SceneTravel(Game);
    Motor actor = source.Spawn(Size);
    TravelTarget Resolve(string id, bool again) => new(destination, Size, null);
    SceneTick Step(Actions press, Func<string, bool, TravelTarget?> resolve) =>
      travel.Tick(source, actor, new(), press, press, Actions.None, (_, _) => View, resolve);
    Check(Step(Actions.Context, Resolve).Arrival is null &&
      source.Environment!.Signals.SetEquals(["enabled", "occupied"]) && source.Environment.KeyCount == 1,
      "Context fired the door and switch on the same edge.");
    // The switch continues to consume edges during overlap. Move a small distance away from it within the door.
    actor = source.Spawn(Size, new(145, 500));
    var activeEnvironment = source.Environment!;
    Check(Step(Actions.Interact, (_, _) => new(invalid, Size, null)).Arrival is null &&
      activeEnvironment.KeyCount == 1, "An obstructed destination consumed the key.");
    Check(Step(Actions.Interact, Resolve).Arrival?.Scene == destination &&
      activeEnvironment.KeyCount == 0 && !activeEnvironment.Signals.Contains("occupied"),
      "A successful departure failed to consume the key or clear its plate.");
  }

  private static void Lifecycle() {
    ActorSpec player = new(Team: "player", Art: "test", Width: 44, Height: 104, Melee: "test");
    ActorSpec guard = new(Art: "test", Width: 40, Height: 40, Score: 17);
    var catalog = new CombatCatalog(new() { ["player"] = player, ["guard"] = guard },
      new() { ["test"] = new(Volume: new(5, -58, 120, 56), Damage: 20, HitStop: 2, Recovery: 0, KnockX: 0, KnockY: 0) }, new());
    TravelTarget MakeRoom(string id, string other, bool rebuild) {
      var route = new SceneExit("door", Door, other, "start", "interact");
      var native = Room(id, new(100, 500), [route]);
      var course = new CombatCourse([new("guard", "guard", 180, 500)]);
      var instance = new SceneInstance(new(id, native.Bounds, native.Geometry, native.Entry,
        course, markers: native.Markers, travel: new(Lifecycle: rebuild ? "resetOnReentry" : "retain")));
      var spawn = new CombatSpawn("player", native.Entry, player, CombatRuleResolver.Actor(true, null, null), new());
      var enemy = new CombatSpawn("guard", new(180, 500), guard,
        CombatRuleResolver.Actor(false, new(Respawn: rebuild ? "never" : "reentry"), null), new());
      instance.EnableCombat(catalog, CombatRuleResolver.Scene(new(Enabled: true), null), [enemy], spawn);
      return new(instance, Size, null, spawn);
    }

    var retained = MakeRoom("retained", "reset", false);
    var travel = new SceneTravel(Game);
    TravelTarget Resolve(string id, bool again) => id == "retained" ? retained : MakeRoom("reset", "retained", true);
    SceneTick Step(SceneInstance scene, Actions action = Actions.None) =>
      travel.Tick(scene, scene.Combat!.Player.Motor, new(), action, action, Actions.None, (_, _) => View, Resolve);
    var original = retained.Scene.Combat!;
    Step(retained.Scene, Actions.Primary);
    Check(original.Spawns[0].Defeated && original.Score == 17 && original.Freeze == 2,
      "Fixture guard was not defeated during an active attack.");
    int frozenTick = original.TickIndex;
    Check(Step(retained.Scene, Actions.Interact).Arrival is null &&
      Step(retained.Scene, Actions.Interact).Arrival is null && original.TickIndex == frozenTick,
      "Hit-stop advanced time or triggered travel.");
    Check(original.Spawns[0].Defeated && !original.Spawns[0].Pending,
      "A reentry guard renewed before actual departure.");
    var reset = Step(retained.Scene, Actions.Interact).Arrival!.Scene;
    int parkedTick = original.TickIndex;
    Step(reset, Actions.Primary);
    Step(reset);
    Step(reset);
    Check(reset.Combat!.Score == 34 && reset.Combat.Spawns[0].Defeated && original.TickIndex == parkedTick,
      "Score did not transfer, guard survived, or inactive ticks advanced.");
    var back = Step(reset, Actions.Interact).Arrival!.Scene;
    Check(back == retained.Scene && original.Spawns[0].Pending && original.Score == 34,
      "Retained guard did not arm on reentry or resources were restored from the cache.");
    Step(back);
    Check(!original.Spawns[0].Defeated, "Reentry guard did not renew at clear feet.");
    Step(back, Actions.Primary);
    Step(back);
    Step(back);
    Check(original.Spawns[0].Defeated && original.Score == 34, "Second defeat farmed score.");
    var rebuilt = Step(back, Actions.Interact).Arrival!.Scene;
    Check(rebuilt != reset && rebuilt.Combat!.TickIndex == 0 && rebuilt.Combat.Score == 34 &&
      rebuilt.Combat.Spawns[0].Defeated, "Rebuilt room retained its clock or restored its permanent guard.");
    travel.Reset();
    Check(travel.State is null && travel.Visits("retained") == 0, "Reset did not clear the run ledger.");
  }

  private static TravelTarget Make(SandboxContent content, string id, Profile profile, Vector2 initial) {
    var def = content.Definitions[id];
    var scene = new SceneInstance(def) { TravelEnabled = true };
    if (!content.CombatRules[id].Enabled) return new(scene, Size, null);
    var player = content.Player(id, profile) with { Feet = initial };
    scene.EnableCombat(content.Catalog!, content.CombatRules[id], content.Enemies[id], player);
    return new(scene, new(player.Spec.Width, player.Spec.Height), player.Traversal, player);
  }

  private static void MovingArrival() {
    var route = new SceneExit("exit", Door, "right", "named");
    var left = new SceneInstance(Room("left", new(100, 500), [route]));
    var native = Room("right", new(700, 500));
    var environment = new EnvironmentDefinition(new(true, true), null, new Dictionary<string, EnvironmentSpec> {
      ["platform"] = new("platform", "deck", Speed: 600, Dwell: 2)
    }, [new("platform", "platform", new(200, 416, 55, 20), [new(200, 416), new(85, 416)])], native.Bounds);
    var right = new SceneInstance(new(native.Id, native.Bounds, native.Geometry, native.Entry,
      environment: environment, markers: native.Markers));
    var travel = new SceneTravel(Game);
    var visitor = left.Spawn(Size);
    var parked = right.Spawn(Size);
    while (right.SafeArrival(visitor.Feet, Size) && right.Environment!.TickIndex < 100)
      right.TickMovement(parked, new(), Actions.None, Actions.None);
    int before = right.Environment!.TickIndex;
    TravelTarget Resolve(string id, bool again) => new(right, Size, null);
    Check(travel.TryTravel(left, visitor, Resolve) is null &&
      travel.Blocked?.Contains("obstructed") == true && right.Environment.TickIndex == before,
      "Blocked live moving-platform arrival was missed or the probe advanced the destination.");
    while (!right.SafeArrival(visitor.Feet, Size) && right.Environment.TickIndex < 100)
      right.TickMovement(parked, new(), Actions.None, Actions.None);
    travel.TryTravel(left, left.Spawn(Size, new(700, 500)), Resolve);
    Check(travel.TryTravel(left, visitor, Resolve)?.Scene == right, "Clear moving platform did not permit a new arrival.");
  }

  private static void Native() {
    var left = new SceneInstance(Room("left", new(100, 500), [
      new("z", Door, "right", "default", Priority: 8), new("a", Door, "right", "named", Priority: 8),
      new("low", Door, "right", "default")
    ]));
    var right = new SceneInstance(Room("right", new(700, 500), [new("back", Door, "left", "named")]));
    var travel = new SceneTravel(Game);
    TravelTarget Resolve(string id, bool reentry) => new(id == "left" ? left : right, Size, null);
    TravelValidation.Graph([left.Definition, right.Definition], Game);
    var actor = left.Spawn(Size);
    var result = travel.Tick(left, actor, new(), Actions.None, Actions.None, Actions.None,
      (_, _) => View, Resolve, suspended: true);
    Check(result.Arrival is null && !result.Active, "Suspended tick attempted travel.");
    var arrival = travel.Tick(left, actor, new(), Actions.None, Actions.None, Actions.None, (_, _) => View, Resolve).Arrival;
    Check(arrival?.Entry == "named" && arrival.Actor.Feet == new Vector2(100, 500) &&
      arrival.Actor.Facing == -1 && travel.Candidate == "a", "Named arrival or priority ordering failed.");
    Check(travel.TryTravel(right, arrival!.Actor, Resolve) is null, "Reciprocal overlap immediately sent the player back.");
    travel.TryTravel(right, right.Spawn(Size), Resolve);
    Check(travel.TryTravel(right, arrival.Actor, Resolve)?.Scene == left && travel.Visits("left") == 2,
      "Reciprocal route did not rearm on departure and reentry.");
  }

  private static void Rejection() {
    var source = new SceneInstance(Room("source", new(100, 500), [new("out", Door, "target", "named")]));
    var blocked = new SceneInstance(Room("target", new(700, 500), block: true));
    var clear = new SceneInstance(Room("target", new(700, 500)));
    var travel = new SceneTravel(Game);
    bool obstruction = true;
    TravelTarget Resolve(string id, bool reentry) => new(obstruction ? blocked : clear, Size, null);
    var actor = source.Spawn(Size);
    Check(travel.TryTravel(source, actor, Resolve) is null && travel.Blocked?.Contains("obstructed") == true &&
      travel.Visits("target") == 0 && actor.Feet == source.Definition.Entry, "Blocked arrival mutated session state.");
    obstruction = false;
    Check(travel.TryTravel(source, actor, Resolve) is null, "Blocked overlap spammed a second request.");
    travel.TryTravel(source, source.Spawn(Size, new(700,500)), Resolve);
    Check(travel.TryTravel(source, actor, Resolve)?.Scene == clear, "Leaving the exit failed to rearm it.");
    try {
      TravelValidation.Graph([source.Definition], Game);
    } catch (InvalidDataException) {
      return;
    }
    throw new InvalidOperationException("A missing destination passed graph validation.");
  }

  private static SceneDefinition Room(string id, Vector2 start, SceneExit[]? exits = null, bool block = false,
    CameraZone[]? zones = null) {
    List<Shape> shapes = [new("floor", new(0, 500, 3000, 64))];
    if (block) shapes.Add(new("block", new(70, 370, 60, 100)));
    var markers = new SceneMarkers("start", new Dictionary<string, Vector2> {
      ["start"] = start, ["named"] = new(100, 500)
    }, exits ?? [], new Dictionary<string, Box>(), new Dictionary<string, int> { ["named"] = -1 }, zones);
    return new(id, new(0, 0, 3000, 700), shapes, start, markers: markers);
  }
}
