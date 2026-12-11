using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class CharacterChecks {
  public static (string, Action)[] All => [
    ("character opt-out, selection, precedence and invalid references", Selection),
    ("form clearance, authored startup, expiration and safe retry", Clearance),
    ("atomic resource charges, delay and recharge", Resources),
    ("actual dash, blocked dash, grapple and flight depletion", Traversal),
    ("form damage absorption, health/ammo limits and checkpoint death", Combat),
    ("Tiled unlock once, active form across travel, rebuild and fresh run", Travel),
    ("form carry rejection, thrown lifetime and air budget", Physical),
    ("character focus and pause freeze pending and resource clocks", Focus),
    ("Tiled shortcut, moving support and one-way deck with a live form", Route),
    ("costed NPC attack uses the ordinary combat activation", Nonplayer)
  ];

  private const string Concourse = "forms-concourse";
  private const string Foundry = "forms-foundry";
  private static readonly Box View = new(0, 0, 1920, 1080);
  private static readonly SandboxContent Content = Load("character-game.json");

  private static void Check(bool pass, string message) {
    if (!pass) throw new InvalidOperationException(message);
  }

  private static SandboxContent Load(string file) => new(Path.Combine(AppContext.BaseDirectory, "content", file));

  private static (SceneInstance Scene, Motor Actor) MoveRoom(CharacterRun run, Vector2 feet) {
    var scene = new SceneInstance(Content.Definitions[Concourse]);
    var target = Content.CharacterTarget(Concourse, run.Form)!;
    var motor = scene.Spawn(target.Size, feet, target.Traversal);
    scene.BindCharacter(motor, run, target.Physical);
    return (scene, motor);
  }

  private static Motor Transform(CharacterRun run, SceneInstance scene, Motor motor, string form) {
    for (int i = 0; i < 4 && run.Selected != form; i++) run.SelectNext();
    return run.TickForm(scene, motor, Actions.Transform, id => Content.CharacterTarget(scene.Definition.Id, id));
  }

  private static Motor Retry(CharacterRun run, SceneInstance scene, Motor motor, int ticks) {
    for (int i = 0; i < ticks; i++) {
      run.Advance(motor.Grounded);
      motor = run.TickForm(scene, motor, Actions.None, id => Content.CharacterTarget(scene.Definition.Id, id));
    }
    return motor;
  }

  private static SandboxSession Relay() {
    var session = new SandboxSession(Content);
    Step(session, Actions.NextForm);
    Step(session);
    Step(session, Actions.NextForm);
    Step(session);
    Step(session, Actions.Transform);
    Step(session);
    Check(session.Character?.Id == "relay" && !session.SelectingCharacter, "Relay selection missed.");
    return session;
  }

  private static void Step(SandboxSession session, Actions held = Actions.None, bool focus = true) =>
    session.Advance(FixedStep.Seconds, held, Actions.None, focus);

  private static void Nonplayer() {
    var room = new SceneInstance(Content.Definitions[Foundry]);
    var sentry = Content.Enemies[Foundry].Single(e => e.Id == "foundry-turret");
    var ability = new AbilityLoadout(new() { ["cell"] = new(1, 1) },
      new() { ["fire"] = new(AbilityAction.Shot, new() { ["cell"] = 1 }) },
      new() { [AbilityAction.Shot] = "fire" });
    sentry = sentry with { Feet = new(520, 768), Spec = sentry.Spec with { Abilities = ability } };
    var player = Content.CharacterTarget(Foundry, "dockhand")!.Combat!;
    var combat = room.EnableCombat(Content.Catalog!, Content.CombatRules[Foundry], [sentry], player);
    var actor = combat.Spawns.Single().Actor!;
    combat.Tick(new(), Actions.None, Actions.None, () => View);
    Check(actor.Attack?.Id == "turret-shot" && actor.Motor.LocalResources?.Value("cell") == 0,
      "AI failed to activate the real move with its only charge.");
    for (int i = 0; i < 200; i++) combat.Tick(new(), Actions.None, Actions.None, () => View);
    Check(actor.Attack is null && actor.Motor.LocalResources?.Value("cell") == 0,
      "AI bypassed the cost on a subsequent attack.");
  }

  private static void Route() {
    var run = Content.CreateCharacter("relay");
    var (room, actor) = MoveRoom(run, new(1600, 768));
    var door = room.Definition.Markers!.Exits.Single(e => e.Id == "gantry-door");
    room.TickMovement(actor, Content.FormRules(Concourse, "relay").Movement, Actions.Jump | Actions.Right, Actions.Jump);
    for (int i = 0; i < 45; i++) {
      room.TickMovement(actor, Content.FormRules(Concourse, "relay").Movement, Actions.Jump | Actions.Right, Actions.None);
      Check(!door.Area.Overlaps(actor.Collider), "Ordinary jumping bypassed the upper route.");
    }
    run.ChangeUnlock(new(UnlockKind.Form, "kite"));
    run.ChangeUnlock(new(UnlockKind.Ability, "winch"));
    (room, actor) = MoveRoom(run, new(1630, 768));
    actor = Transform(run, room, actor, "kite");
    var tuning = Content.FormRules(Concourse, "kite").Movement;
    room.TickMovement(actor, tuning, Actions.Up, Actions.Grapple);
    for (int i = 0; i < 60 && actor.Locomotion!.Exotic.Anchor is not null; i++)
      room.TickMovement(actor, tuning, Actions.None, Actions.None);
    for (int i = 0; i < 65 && !door.Area.Overlaps(actor.Collider); i++) {
      Actions direction = actor.Feet.Y > 423 ? Actions.Up : Actions.Right;
      room.TickMovement(actor, tuning, Actions.Traversal | direction, Actions.None);
      if (actor.Feet.X > door.Area.Right) break;
    }
    Check(door.Area.Overlaps(actor.Collider), $"Kite could not fly to the upper door from the anchor at {actor.Feet}.");

    room = new(Content.Definitions[Foundry]);
    var kite = Content.CharacterTarget(Foundry, "kite")!;
    var platform = room.Environment!.Objects.Single(o => o.Definition.Placement.Id == "training-lift");
    actor = room.Spawn(kite.Size, new(platform.Area.X + 60, platform.Area.Y), kite.Traversal);
    room.BindCharacter(actor, run);
    Vector2 start = actor.Feet;
    for (int i = 0; i < 14; i++) room.TickMovement(actor, tuning, Actions.None, Actions.None);
    Check(actor.Support?.Id == "training-lift" && actor.Feet.X > start.X && actor.Feet.Y < start.Y,
      "Active form did not move in sync with the lift.");
    actor = room.Spawn(kite.Size, new(768, 512), kite.Traversal);
    Check(actor.Support?.Surface == Surface.OneWay, "Actor did not land on the deck seam.");
    room.BindCharacter(actor, run);
    room.TickMovement(actor, tuning, Actions.Jump | Actions.Down, Actions.Jump);
    Check(actor.IgnoredPlatformIds.Count() == 5, "One-way drop did not ignore the connected deck.");
  }

  private static void Selection() {
    Check(new SandboxSession(Load("game.json")).Character is null, "Legacy manifest gained a character state.");
    var session = new SandboxSession(Content);
    Step(session, Actions.Right);
    Check(session.SelectingCharacter && session.Actor.Feet == Content.Definitions[Concourse].Entry,
      "Selection leaked movement.");
    Step(session, Actions.Transform);
    Check(session.Character?.Id == "dockhand" && !session.SelectingCharacter, "Default character selection failed.");
    var swift = Content.CreateCharacter("swift");
    Check(swift.Form == "swift" && Content.FormRules(Concourse, "swift").Movement.RunSpeed >
      Content.FormRules(Concourse, "dockhand").Movement.RunSpeed, "Character profiles resolve identically.");
    Check(Content.FormRules(Concourse, "swift").Sources["runSpeed"] == "form" &&
      Content.CharacterTarget(Foundry, "bulwark")!.Combat!.Policy.Sources["hp"] == "form",
      "Form patch provenance missing.");
    Check(!swift.ChangeUnlock(new(UnlockKind.Form, "newt")) &&
      !swift.ChangeUnlock(new(UnlockKind.Ability, "unknown")), "Unknown unlock applied.");
    bool rejected = false;
    try {
      _ = new AbilityResources(new Dictionary<string, PoolSpec> { ["x"] = new(4, 5) }, new Dictionary<string, AbilitySpec>(), []);
    } catch (InvalidDataException) {
      rejected = true;
    }
    Check(rejected, "Invalid authored resource accepted.");

    string temp = Path.Combine(Path.GetTempPath(), $"k-plat-characters-{Guid.NewGuid():N}");
    string source = Path.Combine(AppContext.BaseDirectory, "content");
    try {
      foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
        string copy = Path.Combine(temp, Path.GetRelativePath(source, file));
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(file, copy);
      }
      string catalog = Path.Combine(temp, "characters.json");
      var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(catalog))!.AsObject();
      json.Remove("roster");
      File.WriteAllText(catalog, json.ToJsonString());
      var fixedSession = new SandboxSession(new(Path.Combine(temp, "character-game.json")));
      Check(!fixedSession.SelectingCharacter && fixedSession.Character?.Id == "dockhand", "Fixed protagonist did not start directly.");
      json["forms"]!["kite"]!["activation"] = "missing";
      File.WriteAllText(catalog, json.ToJsonString());
      try {
        _ = new SandboxContent(Path.Combine(temp, "character-game.json"));
        throw new InvalidOperationException("Invalid form reference accepted.");
      } catch (InvalidDataException e) {
        Check(e.Message.Contains("characters.json") && e.Message.Contains("missing"), "Form error lacks source and ID.");
      }
    } finally {
      if (Directory.Exists(temp)) Directory.Delete(temp, true);
    }
  }

  private static void Clearance() {
    var run = Content.CreateCharacter("relay");
    var (scene, actor) = MoveRoom(run, new(468, 768));
    int before = run.Resources.Value("flux");
    Check(Transform(run, scene, actor, "bulwark") == actor && run.Denied?.Contains("obstructed") == true &&
      run.Resources.Value("flux") == before, "Low roof consumed startup or a transform cost.");
    Check(Transform(run, scene, actor, "kite") == actor && run.Denied?.Contains("Locked") == true,
      "Unowned form activated.");
    var floor = MoveRoom(run, new(220, 768));
    Check(Transform(run, floor.Scene, floor.Actor, "bulwark") == floor.Actor, "Startup was instant.");
    var armor = Retry(run, floor.Scene, floor.Actor, 6);
    Check(armor != floor.Actor && run.Form == "bulwark" && armor.Feet == floor.Actor.Feet &&
      armor.Size.Y == 150 && run.Resources.Value("flux") < 255, "Startup failed to replace the collider at the anchor.");

    run = Content.CreateCharacter("relay");
    floor = MoveRoom(run, new(770, 768));
    var small = Transform(run, floor.Scene, floor.Actor, "newt");
    Check(run.Form == "newt" && small.Size.Y == 55, "Newt did not transform.");
    var under = MoveRoom(run, new(935, 768));
    small = Retry(run, under.Scene, under.Actor, 300);
    Check(small == under.Actor && run.PendingReturn && run.Denied?.Contains("obstructed") == true,
      "Expiry embedded the base collider or teleported it.");
    for (int i = 0; i < 36 && run.PendingReturn; i++) {
      under.Scene.TickMovement(small, new(), Actions.Right, Actions.None);
      small = Retry(run, under.Scene, small, 1);
    }
    Check(run.Form == "relay" && !run.PendingReturn && small.Feet.X > 991,
      $"Safe pending reversion did not retry while leaving the roof at {small.Feet}.");
  }

  private static void Resources() {
    var pools = new Dictionary<string, PoolSpec> { ["x"] = new(15, 10, 2, 2), ["y"] = new(9, 1) };
    var ability = new AbilitySpec(AbilityAction.Dash, new() { ["x"] = 4, ["y"] = 3 },
      Cooldown: 2, Charges: 1, Recharge: 3);
    var state = new AbilityResources(pools, new Dictionary<string, AbilitySpec> { ["dash"] = ability }, ["dash"]);
    Check(!state.TryUse("dash", AbilityAction.Dash) && state.Value("x") == 10, "Partial debit on failed transaction.");
    state.Grant("y", 2);
    Check(state.TryUse("dash", AbilityAction.Dash) && state.Value("x") == 6 && state.Value("y") == 0,
      "Successful multi-pool transaction did not settle.");
    state.Grant("y", int.MaxValue);
    for (int i = 0; i < 2; i++) state.Tick(false);
    Check(!state.TryUse("dash", AbilityAction.Dash) && state.Value("x") == 6 && state.Value("y") == 9,
      "Cooldown, charge, delay or grant clamping incorrect.");
    state.Tick(false);
    Check(state.Value("x") == 8 && state.TryUse("dash", AbilityAction.Dash), "Deterministic recharge did not restore the use.");
    state.SetOwned("dash", false);
    Check(!state.TryUse("dash", AbilityAction.Dash), "Revoked ability activated.");
  }

  private static void Traversal() {
    var run = Content.CreateCharacter("relay");
    var floor = MoveRoom(run, new(230, 768));
    float x = floor.Actor.Feet.X;
    floor.Scene.TickMovement(floor.Actor, new(), Actions.Right, Actions.Dash);
    Check(floor.Actor.Feet.X > x + 8 && run.Resources.Value("flux") == 210,
      "Costed dash did not move and debit once.");
    var blockedRun = Content.CreateCharacter("relay");
    // The low roof's solid vertical face blocks an airborne horizontal dash at touching distance.
    var wall = new SceneInstance(new("wall", new(0, 0, 1000, 800), [
      new("floor", new(0, 500, 1000, 100)), new("stop", new(250, 290, 70, 210))
    ], new(227, 500), traversal: Content.Definitions[Concourse].Traversal));
    var relayTarget = Content.CharacterTarget(Concourse, "relay")!;
    var motor = wall.Spawn(relayTarget.Size, new(227, 500), relayTarget.Traversal);
    wall.BindCharacter(motor, blockedRun);
    wall.TickMovement(motor, new(), Actions.Right, Actions.Dash);
    Check(motor.Feet.X == 227 && blockedRun.Resources.Value("flux") == 245, "Blocked dash spent flux.");

    run = Content.CreateCharacter("relay");
    run.ChangeUnlock(new(UnlockKind.Form, "kite"));
    var open = MoveRoom(run, new(1620, 768));
    motor = Transform(run, open.Scene, open.Actor, "kite");
    int balance = run.Resources.Value("flux");
    open.Scene.TickMovement(motor, new(), Actions.Up, Actions.Grapple);
    Check(motor.Locomotion?.Exotic.Anchor is null && run.Resources.Value("flux") == balance,
      "Locked grapple spent resources.");
    run.ChangeUnlock(new(UnlockKind.Ability, "winch"));
    open.Scene.TickMovement(motor, new(), Actions.Up, Actions.Grapple);
    Check(motor.Locomotion?.Exotic.Anchor is not null && run.Resources.Value("flux") == balance - 42,
      "Eligible authored anchor did not debit on attachment.");
    open.Scene.TickMovement(motor, new(), Actions.Up, Actions.Grapple);
    for (int i = 0; i < 100 && !run.PendingReturn; i++)
      open.Scene.TickMovement(motor, new(), Actions.Traversal | Actions.Up, Actions.None);
    Check(run.PendingReturn && motor.Locomotion?.Mode != "flight" && run.Resources.Value("flux") < 3,
      "Sustained flight stayed powered after depletion.");
  }

  private static void Combat() {
    var run = Content.CreateCharacter("relay");
    var definition = Content.Definitions[Foundry];
    var room = new SceneInstance(definition);
    var baseTarget = Content.CharacterTarget(Foundry, "relay")!;
    var player = baseTarget.Combat! with { Feet = new(1048, 768) };
    var enemy = Content.Enemies[Foundry][0] with { Feet = new(1220, 768) };
    var combat = room.EnableCombat(Content.Catalog!, Content.CombatRules[Foundry] with { Lives = 3 }, [enemy], player);
    room.BindCharacter(combat.Player.Motor, run);
    combat.CharacterRespawn = () => player;
    void Tick(Actions held = Actions.None, Actions pressed = Actions.None, Actions released = Actions.None) =>
      combat.Tick(new(), held, pressed, () => View, released);
    Tick();
    Check(combat.Checkpoint?.Id == "watch-checkpoint", "Real checkpoint did not activate.");
    Tick(Actions.Secondary, Actions.Secondary);
    for (int i = 0; i < 36; i++) Tick(Actions.Secondary);
    int flux = run.Resources.Value("flux");
    combat.CancelInput();
    Tick(released: Actions.Secondary);
    Check(combat.Player.Attack is null && combat.Player.Ammo == 24 && run.Resources.Value("flux") == flux,
      "Suppressed charge release bought an attack.");
    Tick(Actions.Secondary, Actions.Secondary);
    for (int i = 0; i < 36; i++) Tick(Actions.Secondary);
    Tick(released: Actions.Secondary);
    Check(combat.Player.Ammo == 22 && combat.Player.Attack?.Id == "power-shot" &&
      run.Resources.Value("flux") == flux - 68, "Charged projectile failed atomic ammo and flux spend.");
    for (int i = 0; i < 35; i++) Tick();
    float hp = combat.Player.Hp;
    Transform(run, room, combat.Player.Motor, "bulwark");
    var armor = Retry(run, room, combat.Player.Motor, 6);
    Check(combat.Player.Motor == armor && combat.Player.MaxHp == 10 && combat.Player.Hp == hp &&
      combat.Player.Ammo == 22 && combat.Lives == 3, "Form switch refreshed combat resources.");
    // Spawn a fresh encounter to test the armor absorbing one real, lethal-sized contact hit.
    room = new(definition);
    combat = room.EnableCombat(Content.Catalog!, Content.CombatRules[Foundry] with { Lives = 3 },
      [enemy with { Feet = new(1140, 768), Spec = enemy.Spec with { Contact = 200, Behavior = "stationary" } }],
      Content.CharacterTarget(Foundry, "bulwark")!.Combat! with { Feet = new(1048, 768) });
    room.BindCharacter(combat.Player.Motor, run);
    combat.CharacterRespawn = () => player;
    for (int i = 0; i < 25 && !run.PendingReturn; i++) Tick(Actions.Right);
    Check(run.PendingReturn && combat.Player.Alive && combat.Deaths == 0 && combat.Lives == 3,
      "Absorbed hit took a life or did not start reversion.");
    for (int i = 0; i < 20 && run.PendingReturn; i++) {
      Tick(Actions.Left);
      Retry(run, room, combat.Player.Motor, 1);
    }
    Check(run.Form == "relay" && combat.Player.MaxHp == 6 && combat.Player.Hp == 6,
      "Forced reversion did not clamp the remaining absolute HP.");
    for (int i = 0; i < 60; i++) Tick();
    for (int i = 0; i < 180 && combat.Deaths == 0; i++) Tick(Actions.Right);
    Check(combat.Deaths == 1 && combat.Lives == 2 && combat.Player.Alive &&
      combat.Player.Motor.Feet == new Vector2(1050, 768),
      $"Ordinary death failed at {combat.Player.Motor.Feet}, deaths {combat.Deaths}, lives {combat.Lives}, checkpoint {combat.Checkpoint?.Id}.");
  }

  private static void Travel() {
    var run = Content.CreateCharacter("relay");
    var travel = new SceneTravel(Content.Rules.Travel);
    var (concourse, actor) = MoveRoom(run, new(1176, 768));
    SceneInstance? firstFoundry = null;
    TravelTarget? Target(string id, bool _) {
      var room = id == Concourse ? concourse : new SceneInstance(Content.Definitions[id]);
      var form = Content.CharacterTarget(id, run.Form)!;
      if (form.Combat is { } spawn) {
        room.EnableCombat(Content.Catalog!, Content.CombatRules[id], Content.Enemies[id], spawn);
        firstFoundry ??= room;
      }
      return new(room, form.Size, form.Traversal, form.Combat, form.Physical);
    }
    SceneTick Tick(SceneInstance room, Motor player, Actions edge = Actions.None) =>
      travel.Tick(room, player, new(), edge, edge, Actions.None, (_, _) => View, Target);
    Tick(concourse, actor);
    Check(run.IsUnlocked("kite") && run.IsClaimed(Concourse, "kite-license"), "Authored overlap failed to acquire Kite.");
    run.ChangeUnlock(new(UnlockKind.Form, "kite", Grant: false));
    Tick(concourse, actor);
    Check(!run.IsUnlocked("kite"), "One-shot marker granted twice.");
    run.ChangeUnlock(new(UnlockKind.Form, "kite"));
    run.Restrict(["kite"], ["winch"]);
    Check(run.IsUnlocked("kite"), "Scene restriction revoked ownership.");
    var denied = Transform(run, concourse, actor, "kite");
    Check(denied == actor && run.Form == "relay", "Scene-restricted form activated.");
    run.Restrict([], []);
    var atDoor = concourse.Spawn(actor.Size, new(2385, 768), Content.CharacterTarget(Concourse, "relay")!.Traversal);
    concourse.BindCharacter(atDoor, run);
    var transformed = Transform(run, concourse, atDoor, "kite");
    int flux = run.Resources.Value("flux");
    var foundry = Tick(concourse, transformed, Actions.Interact).Arrival;
    Check(foundry is not null && run.Form == "kite" && foundry.Actor.Size == transformed.Size &&
      foundry.Scene.Combat?.Player.Ammo is null && foundry.Scene.Combat?.Player.StoredAmmo == 24 &&
      run.Resources.Value("flux") == flux, travel.Blocked ?? "Form or dormant ammo lost on first arrival.");
    var arrival = foundry!;
    for (int i = 0; i < 42 && arrival.Actor.Feet.X > 105; i++)
      travel.Tick(arrival.Scene, arrival.Actor, new(), Actions.Left, Actions.None, Actions.None, (_, _) => View, Target);
    var back = Tick(arrival.Scene, arrival.Actor, Actions.Interact).Arrival;
    Check(back?.Scene == concourse && run.IsUnlocked("kite") && run.Resources.Value("flux") == flux,
      travel.Blocked ?? "Return lost identity, unlock or flux.");
    var next = concourse.Spawn(transformed.Size, new(2385, 768), Content.CharacterTarget(Concourse, "kite")!.Traversal);
    concourse.BindCharacter(next, run);
    var rebuilt = Tick(concourse, next, Actions.Interact).Arrival;
    Check(rebuilt is not null && rebuilt.Scene != firstFoundry &&
      rebuilt.Scene.Physical?.Targets.Count(t => t.Id == "throw-barrel") == 1 &&
      rebuilt.Scene.Combat?.Player.StoredAmmo == 24 && run.IsClaimed(Concourse, "kite-license"),
      travel.Blocked ?? "Reentry rebuild duplicated a prop or dropped provenance/resources.");

    var session = Relay();
    session.Character!.ChangeUnlock(new(UnlockKind.Form, "kite"));
    Step(session, Actions.Reset);
    Check(session.SelectingCharacter, "F2 did not reenter the authored roster.");
    Step(session);
    Step(session, Actions.NextForm);
    Step(session);
    Step(session, Actions.NextForm);
    Step(session);
    Step(session, Actions.Transform);
    Check(session.Character?.IsUnlocked("kite") == false &&
      session.Character.Resources.Value("flux") == 245, "F2 retained unlocks, cooldown or pool state.");
  }

  private static void Physical() {
    var run = Content.CreateCharacter("relay");
    var (room, actor) = MoveRoom(run, new(645, 768));
    room.TickMovement(actor, new(), Actions.Grab, Actions.Grab);
    var held = room.Physical!.Carried;
    Check(held?.Id == "relay-crate", "Fixture crate was not lifted.");
    Check(Transform(run, room, actor, "newt") == actor && room.Physical.Carried == held,
      "Carrying permitted a transform or detached the object.");
    room.TickMovement(actor, new(), Actions.Grab | Actions.Right, Actions.Grab);
    Check(held is { Held: false, Settling: true } &&
      Transform(run, room, actor, "newt") == actor, "Transform discarded active throw separation.");
    for (int i = 0; i < 12; i++) room.TickMovement(actor, new(), Actions.None, Actions.None);
    Check(room.Physical.Targets.Count(t => t.Id == "relay-crate") == 1, "Throw duplicated its authored placement.");
    (room, actor) = MoveRoom(run, new(245, 520));
    var small = Transform(run, room, actor, "newt");
    Check(small != actor && small.Feet == actor.Feet && small.Locomotion?.Jumps == 0,
      "Airborne switch refreshed an air-jump budget.");
    room.TickMovement(small, new(), Actions.Jump, Actions.Jump);
    Check(small.Velocity.Y > 0, "Airborne form switch purchased a free jump.");
  }

  private static void Focus() {
    var session = Relay();
    Step(session, Actions.NextForm);
    Step(session);
    Step(session, Actions.Transform);
    Check(session.Character!.TransitionStatus.Contains("Starting"), "Authored startup did not begin.");
    Step(session, Actions.Transform, focus: false);
    for (int i = 0; i < 10; i++) Step(session, Actions.Transform, false);
    Step(session, Actions.Transform);
    Step(session, Actions.Transform);
    Check(session.Character.Form == "relay" && session.Character.Resources.Value("flux") is >= 245 and <= 255,
      "Focus change leaked transform or advanced resource clocks.");
    Step(session);
    Step(session, Actions.Pause);
    int before = session.Character.Resources.Value("flux");
    for (int i = 0; i < 25; i++) Step(session, Actions.Transform);
    Check(session.Character.Form == "relay" && session.Character.Resources.Value("flux") == before,
      "Pause leaked transform input or regenerated resources.");
  }
}
