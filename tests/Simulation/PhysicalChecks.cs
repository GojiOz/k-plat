using System.Numerics;
using KPlat.Engine;

internal static class PhysicalChecks {
  private static readonly Box Bounds = new(0, 0, 1100, 760);
  private static readonly Shape Floor = new("floor", new(0, 600, 1100, 36));
  private static readonly Vector2 Entry = new(200, 600);
  private static readonly Vector2 Size = new(40, 60);
  private static readonly Tuning Motion = new(Acceleration: 6000, Deceleration: 6000, WalkSpeed: 300, RunSpeed: 500);
  private static readonly PhysicalRulesPatch Game = new(true, true, Player: new(Strength: 5, Range: 70));
  private static readonly PhysicalSpec Crate = new("crate", 40, 40,
    Rules: new(Lift: true, Push: true, Pull: true, Rideable: true, Plate: true, Surfaces: true, Mass: 2, Rearm: 0));
  private static readonly ActorSpec Hero = new(Team: "player", Width: 40, Height: 60, Art: "test", Stomp: 3);
  public static (string, Action)[] All { get; } = [
    ("physical availability, typed precedence, absent combat and shadowed validation", Validation),
    ("physical context arbitration, grip range, line of sight and strength", Arbitration),
    ("physical carry clearance, deliberate drop, stable lifetime and inactive scene", Carry),
    ("physical push/pull ground limits and stacked rider transport", PushPull),
    ("physical plate exclusion, prior-tick signal, safe gate closing and deck transport", Plate),
    ("physical throw sweep, block priority, once-per-lifetime damage and renewal", Throw),
    ("physical upward, vertical down and diagonal throw inputs", Aim),
    ("physical release clears a stationary, walking, running, ascending or falling owner", ThrowSeparation),
    ("physical release preserves reversal and inherited velocity", ThrowInheritance),
    ("physical release keeps adjacent walls, ceilings and returning owner collision", ThrowClearance),
    ("physical living actor suspension, safe profile switch and death release", ActorCarry),
    ("physical descending top support, ride displacement and side damage", Ride),
    ("physical recovery delay, reset clearance and permanent defeat", Recovery),
    ("physical roots require an above grab and cannot be pushed", Root),
    ("physical pit recovery waits for occupied spawn clearance", Pit),
    ("physical gate waits for a crate and conveyor transports without input", GateAndBelt),
    ("physical thrown actor hits and returns to AI without a new lifetime", ActorThrow)
  ];

  private static void ActorCarry() {
    var enemy = new ActorSpec(Art: "test", Width: 36, Height: 44, Contact: 2,
      Behavior: "patrol", Physical: new(Lift: true, Mass: 2, ThrowDamage: 3));
    var (scene, combat) = Combat([], [("carrier-target", enemy, 268, 600, null)]);
    Step(combat, press: Actions.Grab);
    var target = scene.Physical!.Carried;
    Check(target?.Actor == combat.Spawns[0].Actor && target?.Held == true, "Grab should attach the living actor.");
    float hp = combat.Player.Hp;
    for (int i = 0; i < 20; i++) Step(combat);
    Check(combat.Player.Hp == hp && target!.Actor!.Attack is null && !combat.Spawns[0].Defeated,
      "Held actor should have no contact, attack or renewal.");
    combat.SwitchPlayer(new("player", Entry, Hero with { Physical = new(Enabled: false) },
      CombatRuleResolver.Actor(true, null, null), Motion));
    Check(scene.Physical.Carried is null && target!.Present && target.Actor!.Alive,
      "Profile switch should release the same living lifetime.");
    for (int i = 0; i < 60; i++) Step(combat);
    Check(!target!.Settling && target.Actor!.Motor.Feet.Y == 600, "Released actor should settle and resume.");

    var hazard = (new EnvironmentSpec("hazard", "art", Lethal: true, Teams: ["player"]),
      new EnvironmentPlacement("lava", "lava", new(320, 580, 60, 20)));
    (scene, combat) = Combat([("crate-a", Crate, 260, 600)], [], environment: [hazard]);
    Step(combat, press: Actions.Grab);
    Check(scene.Physical!.Carried is not null, "Expected prop in hand before death.");
    for (int i = 0; i < 45 && combat.Deaths == 0; i++) Step(combat, Actions.Right);
    Check(combat.Deaths == 1 && scene.Physical.Carried is null && Find(scene, "crate-a").Present,
      "Death must clear ownership and preserve the prop.");
  }

  private static void ActorThrow() {
    var courier = new ActorSpec(Art: "test", Width: 36, Height: 44,
      Physical: new(Lift: true, ThrowDamage: 3, SelfDamage: 1, ReleaseStun: 0));
    var victim = new ActorSpec(Art: "test", Width: 40, Height: 140, Score: 10);
    var (scene, combat) = Combat([], [
      ("courier", courier, 260, 600, new(Hp: 5)),
      ("victim", victim, 343, 600, new(Hp: 3))
    ], player: new(ThrowX: 2400));
    Step(combat, press: Actions.Grab);
    var original = Find(scene, "courier");
    Step(combat, press: Actions.Grab);
    Check(original.Thrown, "Living actor should use the throw path.");
    for (int i = 0; i < 75; i++) Step(combat);
    Check(combat.Spawns.Single(a => a.Definition.Id == "victim").Defeated && combat.Score == 10 &&
      Find(scene, "courier") == original && original.Actor!.Hp == 4 && !original.Settling,
      "Victim, self-damage or live-actor identity was wrong after impact.");
  }

  private static void Aim() {
    foreach (var (aim, x, y) in new[] {
      (Actions.Up, 0, -1),
      (Actions.Down | Actions.Run, 0, 1),
      (Actions.Down | Actions.Right, 1, 1)
    }) {
      var scene = Movement([("crate", Crate, 258, 600)]);
      Motor player = scene.Spawn(Size);
      Move(scene, player, press: Actions.Grab);
      Move(scene, player, aim, Actions.Grab);
      var prop = Find(scene, "crate");
      Check(prop.Thrown && Math.Sign(prop.Motor.Velocity.X) == x && Math.Sign(prop.Motor.Velocity.Y) == y,
        $"Wrong throw direction for {aim}: {prop.Motor.Velocity}.");
    }
  }

  private static void Arbitration() {
    var toggle = (new EnvironmentSpec("switch", "art", Mode: "toggle"),
      new EnvironmentPlacement("switch", "toggle", new(177, 540, 60, 60), Signal: "s"));
    var gate = (new EnvironmentSpec("gate", "art"),
      new EnvironmentPlacement("gate", "gate", new(900, 480, 20, 120), Signal: "s"));
    var scene = Movement([("z", Crate, 258, 600), ("a", Crate, 258, 534)], environment: [toggle, gate]);
    Motor player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Context);
    Check(scene.Physical!.Carried?.Id == "a", "Stable equal-gap selection should choose ordinal ID.");
    Check(!scene.Environment!.Signals.Contains("s"), "Shared edge also activated the switch.");
    Move(scene, player, press: Actions.Interact);
    Check(scene.Environment.Signals.Contains("s"), "Independent Interact remains available with hands full.");

    scene = Movement([("crate", Crate, 270, 600)], [Floor, new("slice", new(240, 515, 4, 85))],
      [toggle, gate]);
    player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Context);
    Check(scene.Physical!.Carried is null && scene.Environment!.Signals.Contains("s"), "Wall should cause Interact fallback.");

    scene = Movement([("heavy", Crate with { Rules = Crate.Rules! with { Mass = 8 } }, 258, 600)]);
    player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    Check(scene.Physical!.Carried is null && scene.Physical.Prompt.Contains("heavy"), "Strength should veto a nearby target.");
    scene = Movement([("far", Crate, 372, 600)]);
    player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    Check(scene.Physical!.Carried is null, "Out-of-range prop was grabbed.");
  }

  private static void Carry() {
    var scene = Movement([("crate", Crate, 262, 600)], [Floor, new("ceiling", new(310, 475, 200, 47))]);
    Motor player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    var crate = Find(scene, "crate");
    Check(crate.Held && scene.Physical!.Carrier == player && crate.Motor.Collider.Bottom < player.Collider.Y,
      "Attachment should be overhead with one owner.");
    for (int i = 0; i < 60; i++) Move(scene, player, Actions.Right);
    Check(crate.Motor.Collider.Right <= 310 && player.Feet.X < 310, "Held prop or rider crossed the low ceiling.");
    var snapshot = (crate.Motor.Feet, scene.Physical!.TickIndex);
    var inactive = Movement([]);
    Move(inactive, inactive.Spawn(Size));
    Check(snapshot == (crate.Motor.Feet, scene.Physical.TickIndex), "Inactive scene advanced.");
    Move(scene, player, Actions.Down, Actions.Grab);
    for (int i = 0; i < 45; i++) Move(scene, player, Actions.Right);
    Check(crate is { Held: false, Thrown: false, Lifetime: 1 } && player.Feet.X > 410,
      "Deliberate drop should clear ownership with no throw and allow passage.");
  }

  private static void Check(bool value, string detail) {
    if (!value) throw new Exception(detail);
  }

  private static (SceneInstance, CombatScene) Combat((string, PhysicalSpec, float, float)[] props,
    (string Id, ActorSpec Spec, float X, float Y, ActorPolicy? Policy)[] actors, Shape[]? geometry = null,
    (EnvironmentSpec, EnvironmentPlacement)[]? environment = null, PhysicalPolicy? player = null) {
    var course = new CombatCourse(actors.Select(a => new ActorPlacement(a.Id, a.Id, a.X, a.Y)).ToArray());
    var scene = Make(props, geometry, environment, course, player);
    var spawns = actors.Select(a => new CombatSpawn(a.Id, new(a.X, a.Y), a.Spec,
      CombatRuleResolver.Actor(false, null, null, a.Policy), Motion)).ToArray();
    var catalog = new CombatCatalog(actors.ToDictionary(a => a.Id, a => a.Spec), [], []);
    return (scene, scene.EnableCombat(catalog, CombatRuleResolver.Scene(new(Enabled: true), null), spawns,
      new("player", Entry, Hero, CombatRuleResolver.Actor(true, null, null), Motion)));
  }

  private static PhysicalTarget Find(SceneInstance scene, string id) => scene.Physical!.Targets.Single(t => t.Id == id);

  private static void GateAndBelt() {
    var switchSpec = new EnvironmentSpec("switch", "art", Mode: "toggle");
    var gateSpec = new EnvironmentSpec("gate", "art");
    var scene = Movement([("crate", Crate, 290, 600)], environment: [
      (switchSpec, new("toggle", "toggle", new(160, 525, 82, 75), Signal: "signal")),
      (gateSpec, new("gate", "gate", new(376, 450, 76, 150), Signal: "signal"))
    ]);
    Motor player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Interact);
    for (int i = 0; i < 64; i++) Move(scene, player, Actions.Right);
    var crate = Find(scene, "crate");
    var gate = scene.Environment!.Objects.Single(o => o.Definition.Placement.Id == "gate");
    Check(gate.Area.Overlaps(crate.Motor.Collider), $"Crate stopped at {crate.Motor.Feet} instead of in the gate.");
    for (int i = 0; i < 30; i++) Move(scene, player, Actions.Left);
    Move(scene, player, press: Actions.Interact);
    Move(scene, player);
    Check(gate.Blocked && gate.Collider is null && !gate.Area.Overlaps(player.Collider),
      "A crate alone should prevent a closing gate from embedding it.");

    scene = Movement([("crate", Crate, 365, 584)], environment: [
      (new EnvironmentSpec("conveyor", "art", Belt: 120, Teams: ["prop"]),
        new("belt", "belt", new(300, 584, 270, 16)))
    ]);
    player = scene.Spawn(Size);
    Move(scene, player);
    float x = Find(scene, "crate").Motor.Feet.X;
    for (int i = 0; i < 20; i++) Move(scene, player);
    Check(Find(scene, "crate").Motor.Feet.X == x + 40, "Conveyor must advance the supported crate by exactly its belt speed.");
  }

  private static SceneInstance Make((string Id, PhysicalSpec Spec, float X, float Y)[] props,
    Shape[]? geometry, (EnvironmentSpec, EnvironmentPlacement)[]? environment, CombatCourse? combat,
    PhysicalPolicy? player = null) {
    var physical = new PhysicalDefinition(Game, new(Player: player), props.ToDictionary(p => p.Id, p => p.Spec),
      props.Select(p => new PhysicalPlacement(p.Id, p.Id, p.X, p.Y)), combat is not null);
    var dynamic = environment is null ? null : new EnvironmentDefinition(new(true, true), null,
      environment.ToDictionary(e => e.Item2.Object, e => e.Item1), environment.Select(e => e.Item2), Bounds);
    return new(new("test", Bounds, geometry ?? [Floor], Entry, combat, dynamic, physical));
  }

  private static void Move(SceneInstance scene, Motor player, Actions held = Actions.None, Actions press = Actions.None) =>
    scene.TickMovement(player, Motion, held, press);

  private static SceneInstance Movement((string, PhysicalSpec, float, float)[] props, Shape[]? geometry = null,
    (EnvironmentSpec, EnvironmentPlacement)[]? environment = null) => Make(props, geometry, environment, null);

  private static void Pit() {
    var scene = Movement([("crate", Crate with { Rules = Crate.Rules! with { RecoveryTicks = 4 } }, 295, 600)],
      [new("edge", new(0, 600, 340, 36))]);
    Motor player = scene.Spawn(Size);
    var crate = Find(scene, "crate");
    for (int i = 0; i < 100 && crate.Motor.Feet.Y == 600; i++) Move(scene, player, Actions.Right);
    Check(crate.Motor.Feet.Y > 600, $"Pushed crate did not cross the lip: {crate.Motor.Feet}.");
    // Another player instance occupies the authored recovery space after the push.
    player = scene.Spawn(Size, new(295, 600));
    for (int i = 0; i < 60; i++) Move(scene, player);
    Check(!crate.Present && crate.ResetPending && crate.Lifetime == 1, $"Pit recovery should wait for space: feet {crate.Motor.Feet}, present {crate.Present}, lifetime {crate.Lifetime}.");
    for (int i = 0; i < 60; i++) Move(scene, player, Actions.Left);
    Check(crate.Present && crate.Lifetime == 2 && crate.Motor.Feet == new Vector2(295, 600),
      "Pit recovery should restore exactly one crate at its authored feet.");
  }

  private static void Plate() {
    var plate = (new EnvironmentSpec("plate", "art", Teams: ["prop"], AcceptProps: true, MinMass: 2),
      new EnvironmentPlacement("plate", "plate", new(248, 594, 55, 6), Signal: "s"));
    var gate = (new EnvironmentSpec("gate", "art"),
      new EnvironmentPlacement("gate", "gate", new(400, 440, 50, 160), Signal: "s"));
    var scene = Movement([("crate", Crate, 265, 600)], environment: [plate, gate]);
    Motor player = scene.Spawn(Size);
    Move(scene, player);
    Check(scene.Environment!.Signals.Contains("s") && scene.Environment.Objects.Single(o => o.Definition.Placement.Id == "gate").Collider is not null,
      "Plate should publish before consumer reads it.");
    Move(scene, player, press: Actions.Grab);
    var door = scene.Environment.Objects.Single(o => o.Definition.Placement.Id == "gate");
    Check(!scene.Environment.Signals.Contains("s") && door.Collider is null, "Held prop counts on plate or gate read current signal.");
    Move(scene, player);
    Check(door.Collider is not null, "Empty gate should close one tick later.");

    scene = Movement([("crate", Crate, 395, 550), ("top", Crate, 395, 510)], environment: [
      (new EnvironmentSpec("platform", "art", Surface: "oneWay", Speed: 120),
        new("deck", "deck", new(350, 550, 100, 10), Path: [new(350, 550), new(550, 550)]))
    ]);
    player = scene.Spawn(Size, new(395, 470));
    Move(scene, player);
    var baseCrate = Find(scene, "crate");
    var top = Find(scene, "top");
    float start = baseCrate.Motor.Feet.X;
    for (int i = 0; i < 20; i++) Move(scene, player);
    Check(baseCrate.Motor.Feet.X - start == 40 && top.Motor.Feet.X == baseCrate.Motor.Feet.X &&
      player.Feet.X == top.Motor.Feet.X, "Platform did not carry a stack and player by the same displacement.");
  }

  private static void PushPull() {
    var heavy = Crate with { Rules = Crate.Rules! with { Lift = false, Mass = 4 } };
    var scene = Movement([("base", heavy, 270, 600), ("top", Crate, 270, 560)],
      [Floor, new("stop", new(370, 490, 20, 110))]);
    Motor player = scene.Spawn(Size);
    Move(scene, player);
    for (int i = 0; i < 120; i++) Move(scene, player, Actions.Right);
    var baseCrate = Find(scene, "base");
    var top = Find(scene, "top");
    Check(baseCrate.Motor.Feet.X > 335 && baseCrate.Motor.Collider.Right <= 370 &&
      baseCrate.Motor.Feet.X == top.Motor.Feet.X && top.Motor.Support?.Id == "base",
      $"Stack must move as a unit and stop at a wall: base {baseCrate.Motor.Feet}, top {top.Motor.Feet}.");
    float x = baseCrate.Motor.Feet.X;
    Move(scene, player, Actions.Grab, Actions.Grab);
    for (int i = 0; i < 35; i++) Move(scene, player, Actions.Grab | Actions.Left);
    Check(baseCrate.Motor.Feet.X < x - 20 && top.Motor.Feet.X == baseCrate.Motor.Feet.X, "Explicit grip failed to pull stack.");
    x = baseCrate.Motor.Feet.X;
    for (int i = 0; i < 15; i++) Move(scene, player, Actions.Left);
    Check(baseCrate.Motor.Feet.X == x && scene.Physical!.Grip is null, "Releasing Grab should leave the stack.");
  }

  private static void Recovery() {
    var crate = Crate with { Rules = Crate.Rules! with { Recover = true, RecoveryTicks = 3, Reset = true } };
    var scene = Movement([("pit", crate, 888, 610)],
      [new("west", new(0, 600, 700, 36)), new("ledge", new(855, 610, 45, 8), Surface.OneWay)]);
    Motor player = scene.Spawn(Size);
    Move(scene, player);
    scene.Physical!.RequestReset();
    Move(scene, player);
    Check(Find(scene, "pit").Lifetime == 2, "Death reset should renew once with a distinct lifetime.");
    var spec = new ActorSpec(Art: "test", Width: 40, Height: 140, Score: 8);
    (scene, var combat) = Combat([("rock", crate with { Rules = crate.Rules! with { ThrowDamage = 99 } }, 260, 600)],
      [("permanent", spec, 333, 600, new(Respawn: "never"))], player: new(ThrowX: 2400));
    Step(combat, press: Actions.Grab);
    Step(combat, press: Actions.Grab);
    for (int i = 0; i < 12; i++) Step(combat);
    Check(combat.Spawns[0].Defeated && combat.Score == 8, "Expected one defeat and one reward.");
    scene.Physical!.RequestReset();
    for (int i = 0; i < 30; i++) Step(combat);
    Check(combat.Spawns[0].Defeated && combat.Score == 8, "Ordinary reset revived permanent defeat or duplicated score.");
  }

  private static void Ride() {
    var actor = new ActorSpec(Art: "test", Width: 60, Height: 75, Behavior: "airborne", Roam: 20, Contact: 2,
      Physical: new(Rideable: true));
    var (scene, combat) = Combat([], [("rider", actor, 267, 600, null)]);
    Step(combat, Actions.Right | Actions.Jump, Actions.Jump);
    for (int i = 0; i < 12; i++) Step(combat, Actions.Right | Actions.Jump);
    for (int i = 0; i < 80 && combat.Player.Motor.Support?.Id != "rider"; i++) Step(combat);
    Check(combat.Player.Motor.Support?.Id == "rider" && combat.Player.Hp == combat.Player.MaxHp &&
      combat.Spawns[0].Actor!.Hp == combat.Spawns[0].Actor!.MaxHp, "Safe top should override stomp and contact.");
    var before = combat.Player.Motor.Feet;
    var enemyBefore = Find(scene, "rider").Motor.Feet;
    Step(combat);
    Check(Vector2.Distance(combat.Player.Motor.Feet - before, Find(scene, "rider").Motor.Feet - enemyBefore) < 0.01f,
      "Rider must move exactly once by the creature's resolved delta.");
    Step(combat, Actions.Down | Actions.Jump, Actions.Jump);
    Check(combat.Player.Motor.Support?.Id != "rider", "One-way creature should allow down+jump.");
    (scene, combat) = Combat([], [("rider", actor with { Behavior = "stationary" }, 260, 600, null)]);
    for (int i = 0; i < 35; i++) Step(combat, Actions.Right);
    Check(combat.Player.Hp < combat.Player.MaxHp, "Side contact should still be dangerous.");
  }

  private static void Root() {
    var sprout = Crate with { Rooted = true, Rules = new(Lift: true, Rideable: true) };
    var scene = Movement([("root", sprout, 270, 600)]);
    Motor player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    Check(Find(scene, "root").Rooted && scene.Physical!.Carried is null,
      "Root cannot be extracted from the side.");
    player = scene.Spawn(Size, new(270, 560));
    Move(scene, player);
    Move(scene, player, press: Actions.Grab);
    Check(scene.Physical!.Carried is { Id: "root", Rooted: false }, "Standing above and grabbing should extract the root.");
  }

  private static void Step(CombatScene combat, Actions held = Actions.None, Actions press = Actions.None) =>
    combat.Tick(Motion, held, press, () => Bounds);

  private static void Throw() {
    var rock = Crate with { Rules = Crate.Rules! with { ThrowDamage = 5, Response = "bounce" } };
    var enemy = new ActorSpec(Art: "test", Width: 40, Height: 150, Score: 9);
    var (scene, combat) = Combat([("rock", rock, 260, 600)], [("enemy", enemy, 333, 600,
      new(Hp: 5, Respawn: "timed", Delay: 8))], player: new(ThrowX: 2400));
    Step(combat, press: Actions.Grab);
    Step(combat, press: Actions.Grab);
    var projectile = Find(scene, "rock");
    Check(projectile.Thrower == "player" && projectile.Motor.Velocity.X == 2400, "Throw velocity or ownership was lost.");
    for (int i = 0; i < 15; i++) Step(combat);
    Check(combat.Score == 9 && projectile.Hits.SetEquals(["enemy/1"]) && !combat.Spawns[0].Defeated &&
      Find(scene, "enemy").Lifetime == 2, "Throw must hit once and renew a new enemy lifetime.");
    var block = (new EnvironmentSpec("block", "art", Hits: ["throw"], Hp: 1),
      new EnvironmentPlacement("slice", "slice", new(313, 440, 1, 160)));
    (scene, combat) = Combat([("rock", rock, 260, 600)], [("enemy", enemy, 333, 600, null)],
      environment: [block], player: new(ThrowX: 2400));
    Step(combat, press: Actions.Grab);
    Step(combat, press: Actions.Grab);
    for (int i = 0; i < 8; i++) Step(combat);
    Check(scene.Environment!.Objects[0].Collider is null && combat.Score == 0,
      "A thin block must win the tie with a hurtbox and absorb that throw impact.");
  }

  private static void ThrowClearance() {
    var scene = Movement([("crate", Crate, 258, 600)], [
      Floor, new("wall", new(330, 480, 2, 60))
    ]);
    Motor player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    var prop = Find(scene, "crate");
    for (int i = 0; i < 40; i++) Move(scene, player, Actions.Right);
    Check(prop.Held && prop.Motor.Collider.Right is >= 325 and <= 330, "Expected held crate beside the wall.");
    Move(scene, player, Actions.Right, Actions.Grab);
    Check(!prop.Thrown && prop.Motor.Collider.Right <= 330 && prop.Motor.Velocity.X == 0,
      "A wall immediately beside the held crate must stop the throw.");

    scene = Movement([("crate", Crate, 258, 600)], [Floor, new("ceiling", new(140, 488, 190, 4))]);
    player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    prop = Find(scene, "crate");
    Check(prop.Held, "The crate should fit below the ceiling before release.");
    Move(scene, player, Actions.Up, Actions.Grab);
    Check(!prop.Thrown && prop.Motor.Collider.Y >= 492 && prop.Motor.Velocity.Y == 0,
      "The ceiling must stop an upward throw during separation.");

    scene = Movement([("crate", Crate, 258, 600)]);
    player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    prop = Find(scene, "crate");
    Move(scene, player, Actions.Up, Actions.Grab);
    Check(prop.Thrown && !prop.Separating, "Upward clearance should end separation without waiting for a timer.");
    for (int i = 0; i < 65; i++) Move(scene, player);
    Check(!prop.Thrown && prop.Motor.Support?.Id == "physical:rider-clearance" &&
      prop.Motor.Collider.Bottom <= player.Collider.Y + 0.01f, "A returning throw must collide with its former owner.");

    var (frontScene, combat) = Combat([("crate", Crate, 258, 600)], [], player: new(Anchor: "front"));
    Step(combat, press: Actions.Grab);
    var front = Find(frontScene, "crate");
    Check(front.Held, "Expected the crate to attach in front of the carrier.");
    float startX = combat.Player.Motor.Feet.X;
    Step(combat, Actions.Right | Actions.Run, Actions.Grab);
    Check(combat.Player.Motor.Feet.X > startX + 1 && front.Thrown,
      "The carrier must also ignore the released prop while stepping forward into its old collider.");

    scene = Make([("crate", Crate with { Rules = Crate.Rules! with { Drop = "inPlace" } }, 258, 600)],
      null, null, null);
    player = scene.Spawn(Size);
    Move(scene, player, press: Actions.Grab);
    prop = Find(scene, "crate");
    Move(scene, player, Actions.Down, Actions.Grab);
    for (int i = 0; i < 12; i++) Move(scene, player);
    Check(!prop.Thrown && !prop.Separating && prop.Motor.Support?.Id == "physical:rider-clearance",
      "An in-place drop should keep ordinary player clearance from the first tick.");
  }

  private static void ThrowInheritance() {
    var (scene, combat) = Combat([("crate", Crate, 258, 600)], [],
      player: new(ThrowX: 780, ThrowY: 650, Inherit: 0.5f));
    Step(combat, press: Actions.Grab);
    for (int i = 0; i < 10; i++) Step(combat, Actions.Right | Actions.Run);
    for (int i = 0; i < 4; i++)
      Step(combat, Actions.Right | Actions.Jump, i == 0 ? Actions.Jump : Actions.None);
    Vector2 before = combat.Player.Motor.Velocity;
    Check(before.X > 0 && before.Y < 0, "Expected a rightward, ascending carrier before reversing.");
    Vector2 launch = Vector2.Normalize(new Vector2(-1, -1)) * new Vector2(780, 650) + before * 0.5f;
    Step(combat, Actions.Left | Actions.Up, Actions.Grab);
    var prop = Find(scene, "crate");
    Vector2 expected = launch + new Vector2(0, Crate.Gravity * (float)FixedStep.Seconds);
    Check(prop.Thrown && Vector2.Distance(prop.Motor.Velocity, expected) < 0.01f && prop.Motor.Velocity.X < 0,
      $"Reversal should use the current aim and the carrier velocity at release. Expected {expected}, got {prop.Motor.Velocity}.");
  }

  private static void ThrowSeparation() {
    var creature = new ActorSpec(Art: "test", Width: 40, Height: 40, Contact: 4,
      Physical: new(Lift: true, ThrowDamage: 4, Targets: "all"));
    foreach (bool actor in new[] { false, true }) {
      foreach (string motion in new[] { "stationary", "walking", "running", "ascending", "falling" }) {
        var (scene, combat) = actor ? Combat([], [("target", creature, 258, 600, null)]) :
          Combat([("target", Crate, 258, 600)], []);
        Step(combat, press: Actions.Grab);
        var target = Find(scene, "target");
        Check(target.Held, "Expected a carried entity before release.");
        Actions movement = motion == "stationary" ? Actions.None : Actions.Right;
        if (motion is "running" or "ascending" or "falling") movement |= Actions.Run;
        if (motion != "stationary")
          for (int i = 0; i < 12; i++) Step(combat, movement);
        if (motion is "ascending" or "falling") {
          Step(combat, movement | Actions.Jump, Actions.Jump);
          if (motion == "falling")
            for (int i = 0; i < 25 && combat.Player.Motor.Velocity.Y <= 150; i++) Step(combat, movement);
          Check(!combat.Player.Motor.Grounded &&
            (motion == "ascending" ? combat.Player.Motor.Velocity.Y < 0 : combat.Player.Motor.Velocity.Y > 0),
            $"Expected carrier to be {motion}.");
        }
        float x = target.Motor.Feet.X;
        Step(combat, movement, Actions.Grab);
        for (int i = 0; i < 9; i++) Step(combat, movement);
        Check(target.Thrown && target.Motor.Velocity.X == 780 && target.Motor.Feet.X > x + 120 &&
          !target.Separating && combat.Player.Hp == combat.Player.MaxHp,
          $"{(actor ? "Creature" : "Prop")} throw lost momentum, failed to separate, or hit its {motion} carrier.");
      }
    }
  }

  private static void Validation() {
    Check(new SceneInstance(new("old", Bounds, [Floor], Entry)).Physical is null, "Old scene acquired physical state.");
    var settings = PhysicalSettings.Resolve(new(Push: true, Strength: 3), new(Strength: 0),
      new(Push: false), new(Range: 0));
    Check(settings.Values is { Strength: 0, Push: false, Range: 0 } && settings.Sources["Push"] == "archetype",
      "Zero/false and their sources should be preserved.");
    Reject(() => PhysicalSettings.Resolve(new(Strength: -1), new(Strength: 2)));
    Reject(() => new PhysicalDefinition(null, new(Enabled: true), new Dictionary<string, PhysicalSpec>(), [], false));
    Reject(() => Movement([("danger", Crate with { Rules = new(ThrowDamage: 1) }, 275, 600)]));
    Reject(() => new PhysicalDefinition(Game, null, new Dictionary<string, PhysicalSpec>(),
      [new("unknown", "missing", 400, 600)], false));
    var scene = Movement([("safe", Crate, 275, 600)]);
    Move(scene, scene.Spawn(Size));
    Check(scene.Combat is null && Find(scene, "safe").Motor.Grounded, "Harmless prop requires no combat data.");

    static void Reject(Action test) {
      try { test(); } catch (InvalidDataException) { return; }
      throw new Exception("Invalid physical configuration was accepted.");
    }
  }
}
