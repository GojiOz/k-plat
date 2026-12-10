using System.Numerics;
using KPlat.Engine;

internal static class EnvironmentChecks {
  private static readonly Box Bounds = new(0, 0, 1200, 750);
  private static readonly Shape Floor = new("floor", new(0, 600, 1200, 40));
  private static readonly EnvironmentRulesPatch Enabled = new(true, true);
  private static readonly Tuning Still = new(WalkSpeed: 0, RunSpeed: 0);
  private static readonly Vector2 Size = new(40, 60);
  private static readonly ActorSpec Player = new(Team: "player", Art: "test", Width: 40, Height: 60);
  public static (string, Action)[] All { get; } = [
    ("environment optional data, availability, override and invalid references", Validation),
    ("environment horizontal, vertical and diagonal player/enemy support", Support),
    ("environment solid push, wall/ceiling blocking, one-way relative rise, drop and jump", Collision),
    ("environment conveyor, ice, wind, spring and crumble clearance", Surfaces),
    ("environment signal snapshot, toggle, held/latched plates, gate clearance and key use", Signals),
    ("environment head reward provenance, melee block hits and regeneration", Blocks),
    ("environment relative projectile sweep, gate shielding and one-way pass-through", Projectiles),
    ("environment hazard phases, sweep, death and checkpoint/permanent state", Hazards),
    ("environment crusher blocked damage, overlapping hazards and iframes", Crusher),
    ("environment multi-waypoint lift reverses and loop closes by travel", Paths),
    ("environment hit-stop, inactive scene, fresh run and interaction input suppression", Timers)
  ];

  private static void Blocks() {
    var (scene, combat) = Combat([
      (new EnvironmentSpec("reward", "art", Hits: ["head"], RewardScore: 75, Rules: new(Reset: true)),
        new("reward", "reward", new(170, 465, 60, 25), Drop: new(180, 575, 40, 25))),
      (new EnvironmentSpec("block", "art", Hits: ["melee"], Hp: 2, Regenerate: 8),
        new("block", "block", new(270, 480, 30, 120)))
    ], player: Player with { Melee = "slash" });
    Step(combat, Actions.Jump, Actions.Jump);
    for (int i = 0; i < 55; i++) Step(combat, Actions.Jump);
    Equal(Obj(scene, "reward").Spent, true);
    Equal(combat.Score, 75L);
    scene.Environment!.RequestReset();
    for (int j = 0; j < 2; j++) {
      Step(combat, Actions.Jump, Actions.Jump);
      for (int i = 0; i < 55; i++) Step(combat, Actions.Jump);
      Equal(combat.Score, 75L);
    }
    Step(combat, pressed: Actions.Primary);
    for (int i = 0; i < 5; i++) Step(combat);
    Equal(Obj(scene, "block").Hp, 1f);
    Step(combat, pressed: Actions.Primary);
    Equal(Obj(scene, "block").Collider, null);
    for (int i = 0; i < 8; i++) Step(combat);
    Equal(Obj(scene, "block").Hp, 2f);

    var (shielded, attacker) = Combat([
      (new EnvironmentSpec("block", "art", Hits: ["melee"]), new("behind-wall", "block", new(285, 480, 24, 120)))
    ], player: Player with { Melee = "slash" }, geometry: [Floor, new("shield", new(254, 450, 4, 150))]);
    Step(attacker, pressed: Actions.Primary);
    Equal(Obj(shielded, "behind-wall").Hp, 1f);
  }

  private static void Check(bool value, string detail) {
    if (!value) throw new Exception(detail);
  }

  private static void Collision() {
    var scene = Movement([
      (new EnvironmentSpec("platform", "art", Speed: 2400), Moving("pusher", new(310, 490, 45, 110), new(520, 490)))
    ], [Floor, new("stop", new(550, 450, 10, 150))]);
    var body = scene.Spawn(Size, new(400, 600));
    for (int i = 0; i < 20; i++) scene.TickMovement(body, Still, Actions.None, Actions.None);
    var pusher = Obj(scene, "pusher");
    Check(pusher.Blocked && body.Feet.X > 400 && body.Collider.Right <= 550, "Platform should push then retry at the wall.");
    Check(!pusher.Area.Overlaps(body.Collider), "Push embedded the actor.");
    Vector2 stopped = body.Feet;
    for (int i = 0; i < 20; i++) scene.TickMovement(body, Still, Actions.None, Actions.None);
    Equal(body.Feet, stopped);

    scene = Movement([
      (new EnvironmentSpec("platform", "art", Speed: 2400), Moving("lift", new(300, 520, 120, 18), new(300, 340)))
    ], [Floor, new("ceiling", new(320, 360, 100, 35))]);
    body = scene.Spawn(Size, new(360, 520));
    for (int i = 0; i < 12; i++) scene.TickMovement(body, Still, Actions.None, Actions.None);
    Check(Obj(scene, "lift").Blocked && body.Collider.Y >= 395, "Rider must clear the ceiling.");

    scene = Movement([
      (new EnvironmentSpec("platform", "art", Surface: "oneWay", Speed: 2400),
        Moving("oneway", new(300, 540, 140, 20), new(300, 420)))
    ]);
    var above = scene.Spawn(Size, new(372, 515));
    scene.TickMovement(above, Still, Actions.None, Actions.None);
    Equal(above.Support?.Id, "oneway");
    scene.TickMovement(above, Still, Actions.Down | Actions.Jump, Actions.Jump);
    Equal(above.Support, null);
    for (int i = 0; i < 40; i++) scene.TickMovement(above, Still, Actions.None, Actions.None);
    Equal(above.Support?.Id, "floor");

    scene = Movement([
      (new EnvironmentSpec("platform", "art", Surface: "oneWay", Speed: 120, Dwell: 90),
        Moving("top", new(300, 505, 140, 20), new(330, 500)))
    ]);
    body = scene.Spawn(Size, new(365, 600));
    scene.TickMovement(body, Still, Actions.Jump, Actions.Jump);
    for (int i = 0; i < 55; i++) scene.TickMovement(body, Still, Actions.Jump, Actions.None);
    Equal(body.Support?.Id, "top");
    scene.TickMovement(body, Still, Actions.Jump, Actions.Jump);
    Check(!body.Grounded && body.Velocity.Y < 0, "Jump must release a moving support.");
  }

  private static (SceneInstance, CombatScene) Combat(
    (EnvironmentSpec Spec, EnvironmentPlacement Placement)[] objects, ActorSpec? player = null,
    Shape[]? geometry = null, CombatSpawn[]? enemies = null, CheckpointSpec[]? checkpoints = null,
    ProjectileSpec? bolt = null, MoveSpec? slash = null, CombatRules? rules = null, Vector2? entry = null) {
    var start = entry ?? new(200, 600);
    var scene = new SceneInstance(new("test", Bounds, geometry ?? [Floor], start,
      new([], checkpoints), Definition(objects)));
    var catalog = new CombatCatalog(new(), new() {
      ["slash"] = slash ?? new(Active: 4, Recovery: 0, Volume: new(15, -58, 112, 55), KnockX: 0, KnockY: 0),
      ["shot"] = new(Recovery: 0, Projectile: "bolt", KnockX: 0, KnockY: 0)
    }, new() { ["bolt"] = bolt ?? new(Speed: 12000, Radius: 2) });
    var policy = CombatRuleResolver.Actor(true, new(Hp: 5, Iframes: 12), null);
    return (scene, scene.EnableCombat(catalog, rules ?? CombatRuleResolver.Scene(new(Enabled: true, SpawnIframes: 0), null),
      enemies ?? [], new("player", start, player ?? Player, policy, Still)));
  }

  private static void Crusher() {
    var alternate = new CheckpointSpec("safe", new(160, 550, 60, 50), 90, 600);
    var (scene, combat) = Combat([
      (new EnvironmentSpec("crusher", "art", Speed: 600, Damage: 2, Cooldown: 40),
        Moving("press", new(240, 470, 45, 105), new(190, 470))),
      (new EnvironmentSpec("hazard", "art", Damage: 1, KnockX: 0, KnockY: 0),
        new("after", "spike", new(180, 540, 24, 60), Rules: new(Damage: false)))
    ], entry: new(195, 600), checkpoints: [alternate],
      geometry: [Floor, new("west-stop", new(135, 480, 40, 120))]);
    Step(combat);
    for (int i = 0; i < 6; i++) Step(combat);
    Check(Obj(scene, "press").Blocked, "Expected a blocked crusher retry.");
    Equal(combat.Player.Hp, 3f);
    Check(!Obj(scene, "press").Area.Overlaps(combat.Player.Motor.Collider), "Crusher embedded the player.");
    for (int i = 0; i < 10; i++) Step(combat);
    Equal(combat.Player.Hp, 3f);

    (_, combat) = Combat([
      (new EnvironmentSpec("hazard", "art", Damage: 2, KnockX: 0, KnockY: 0),
        new("first", "spike", new(180, 540, 40, 60))),
      (new EnvironmentSpec("hazard", "art", Damage: 2, KnockX: 0, KnockY: 0),
        new("second", "spike", new(180, 540, 40, 60)))
    ]);
    Step(combat);
    Equal(combat.Player.Hp, 3f);
    Check(combat.Player.Iframes > 0, "An environment hit must grant combat iframes.");
  }

  private static EnvironmentDefinition Definition(
    (EnvironmentSpec Spec, EnvironmentPlacement Placement)[] objects) =>
    new(Enabled, null, objects.Select((pair, i) => (Id: $"object-{i}", pair.Spec)).ToDictionary(p => p.Id, p => p.Spec),
      objects.Select((pair, i) => pair.Placement with { Object = $"object-{i}" }), Bounds);

  private static void Equal<T>(T actual, T expected) {
    if (!EqualityComparer<T>.Default.Equals(actual, expected)) throw new Exception($"Expected {expected}, got {actual}.");
  }

  private static void Hazards() {
    var enemy = new CombatSpawn("permanent", new(267, 600), new(Art: "enemy"),
      CombatRuleResolver.Actor(false, new(Hp: 1, Respawn: "never"), null), Still);
    var (scene, combat) = Combat([
      (new EnvironmentSpec("trap", "art", Teams: ["player"], Warning: 4, Active: 5, Recovery: 10, Damage: 2, KnockX: 0, KnockY: 0),
        new("trap", "trap", new(185, 550, 35, 50))),
      (new EnvironmentSpec("hazard", "art", Teams: ["player"], Damage: 0, Lethal: true),
        new("lava", "hazard", new(660, 540, 2, 60)))
    ], player: Player with { Melee = "slash" }, enemies: [enemy],
      checkpoints: [new("safe", new(160, 550, 85, 50), 100, 600)]);
    Step(combat, pressed: Actions.Primary);
    Equal(Obj(scene, "trap").Phase, "warning");
    Equal(combat.Player.Hp, 5f);
    Check(combat.Spawns.Single().Defeated, "Expected permanent enemy defeat.");
    for (int i = 0; i < 4; i++) Step(combat);
    Equal(combat.Player.Hp, 3f);
    Equal(Obj(scene, "trap").Phase, "active");
    for (int i = 0; i < 4; i++) Step(combat);
    Equal(combat.Player.Hp, 3f);
    for (int i = 0; i < 30 && combat.Deaths == 0; i++)
      combat.Tick(new(Acceleration: 24000, WalkSpeed: 2400, RunSpeed: 2400), Actions.Right, Actions.None, () => Bounds);
    Equal(combat.Deaths, 1);
    Equal(combat.Player.Motor.Feet, new Vector2(100, 600));
    Equal(combat.Player.Hp, 5f);
    Check(combat.Spawns.Single().Defeated, "Checkpoint resurrected a permanent enemy.");
    Step(combat);
    Equal(combat.Deaths, 1);

    var (_, immune) = Combat([
      (new EnvironmentSpec("hazard", "art", Damage: 0, Lethal: true, DamageType: "heat"), new("heat", "heat", new(180, 550, 40, 50)))
    ], player: Player with { Resistance = new() { ["heat"] = 0 } });
    Step(immune);
    Equal(immune.Deaths, 0);
  }

  private static void Invalid(Action action) {
    try {
      action();
    } catch (InvalidDataException) {
      return;
    }
    throw new Exception("Expected invalid environment definition.");
  }

  private static SceneInstance Movement((EnvironmentSpec Spec, EnvironmentPlacement Placement)[] objects,
    Shape[]? geometry = null) => new(new("test", Bounds, geometry ?? [Floor], new(90, 600), environment: Definition(objects)));

  private static EnvironmentPlacement Moving(string id, Box area, EnvironmentPoint destination) =>
    new(id, id, area, [new(area.X, area.Y), destination]);

  private static EnvironmentState Obj(SceneInstance scene, string id) =>
    scene.Environment!.Objects.Single(o => o.Definition.Placement.Id == id);

  private static void Paths() {
    var scene = Movement([
      (new EnvironmentSpec("switch", "art", Mode: "toggle"),
        new("switch", "switch", new(140, 540, 80, 60), Signal: "move")),
      (new EnvironmentSpec("platform", "art", Speed: 600, Travel: "signal"),
        new("lift", "lift", new(380, 470, 85, 16), [new(380, 470), new(390, 470), new(390, 440)], "move")),
      (new EnvironmentSpec("platform", "art", Speed: 600, Travel: "loop"),
        new("loop", "loop", new(700, 470, 80, 16), [new(700, 470), new(710, 470), new(710, 480)]))
    ]);
    var actor = scene.Spawn(Size, new(180, 600));
    scene.TickMovement(actor, Still, Actions.Interact, Actions.Interact);
    scene.TickMovement(actor, Still, Actions.Interact, Actions.Interact);
    var lift = Obj(scene, "lift");
    Equal(lift.Area.X, 390f);
    scene.TickMovement(actor, Still, Actions.None, Actions.None);
    Equal(lift.Area.X, 380f);
    var loop = Obj(scene, "loop");
    Check(loop.Area.X > 700 && loop.Area.Y > 470, "Loop wrap should travel the return segment.");
    scene.TickMovement(actor, Still, Actions.None, Actions.None);
    Equal(loop.Area.X, 700f);
    Equal(loop.Area.Y, 470f);
  }

  private static void Projectiles() {
    var (scene, combat) = Combat([
      (new EnvironmentSpec("block", "art", Hits: ["projectile"]), new("target", "block", new(305, 540, 16, 60))),
      (new EnvironmentSpec("platform", "art", Surface: "oneWay", Speed: 2400), Moving("passing-deck", new(253, 540, 15, 55), new(285, 540)))
    ], player: Player with { Shot = "shot" });
    Step(combat, pressed: Actions.Special);
    Equal(Obj(scene, "target").Collider, null);

    (scene, combat) = Combat([
      (new EnvironmentSpec("platform", "art", Speed: 2400, Dwell: 2), Moving("shutter", new(285, 490, 8, 12), new(285, 594))),
      (new EnvironmentSpec("block", "art", Hits: ["projectile"]), new("behind", "block", new(340, 545, 6, 55)))
    ], player: Player with { Shot = "shot" }, bolt: new(Speed: 2400, Radius: 3));
    Step(combat, pressed: Actions.Special);
    Check(combat.Projectiles.Count == 1, "Shot should approach the moving shutter.");
    Step(combat);
    Check(combat.Projectiles.Count == 0, "Moving solid should intercept projectile during relative sweep.");
    Equal(Obj(scene, "behind").Hp, 1f);

    (_, combat) = Combat([
      (new EnvironmentSpec("gate", "art"), new("gate", "gate", new(268, 480, 10, 120), Key: "blue")),
      (new EnvironmentSpec("key", "art"), new("key", "key", new(600, 570, 10, 30), Key: "blue")),
      (new EnvironmentSpec("block", "art", Hits: ["projectile"]), new("block", "block", new(300, 550, 20, 50)))
    ], player: Player with { Shot = "shot" });
    Step(combat, pressed: Actions.Special);
    Equal(combat.Projectiles.Count, 0);
  }

  private static void Signals() {
    var objects = new (EnvironmentSpec, EnvironmentPlacement)[] {
      (new EnvironmentSpec("gate", "art"), new("a-gate", "gate", new(310, 475, 25, 125), Signal: "relay")),
      (new EnvironmentSpec("plate", "art"), new("z-plate", "plate", new(250, 575, 75, 25), Signal: "relay")),
      (new EnvironmentSpec("switch", "art", Mode: "toggle"), new("toggle", "switch", new(135, 500, 90, 100), Signal: "relay")),
      (new EnvironmentSpec("plate", "art", Mode: "latched"), new("latch", "plate", new(380, 585, 80, 15), Signal: "latch")),
      (new EnvironmentSpec("platform", "art", Travel: "signal", Speed: 600),
        Moving("elevator", new(400, 410, 100, 20), new(400, 300)) with { Signal = "latch" }),
      (new EnvironmentSpec("key", "art"), new("key", "key", new(510, 540, 40, 60), Key: "blue")),
      (new EnvironmentSpec("gate", "art"), new("keyed", "gate", new(590, 450, 25, 150), Key: "blue"))
    };
    var scene = Movement(objects);
    Motor player = scene.Spawn(Size, new(198, 600));
    scene.TickMovement(player, Still, Actions.Interact, Actions.Interact);
    Equal(scene.Environment!.Signals.Contains("relay"), true);
    Equal(Obj(scene, "a-gate").Collider is not null, true);
    scene.TickMovement(player, Still, Actions.Interact, Actions.None);
    Equal(Obj(scene, "a-gate").Collider, null);
    scene.TickMovement(player, Still, Actions.Interact, Actions.Interact);
    var atPlate = scene.Spawn(Size, new(299, 600));
    scene.TickMovement(atPlate, Still, Actions.None, Actions.None);
    var gate = Obj(scene, "a-gate");
    Check(gate.Blocked && gate.Collider is null, "Gate must wait for the occupant.");
    scene.TickMovement(atPlate, Still, Actions.None, Actions.None);
    Equal(scene.Environment.Signals.Contains("relay"), true);
    var atLatch = scene.Spawn(Size, new(415, 600));
    scene.TickMovement(atLatch, Still, Actions.None, Actions.None);
    Equal(scene.Environment.Signals.Contains("relay"), false);
    var atKey = scene.Spawn(Size, new(535, 600));
    scene.TickMovement(atKey, Still, Actions.None, Actions.None);
    Check(gate.Collider is not null && !gate.Blocked, "Released plate should close once clear.");
    Check(Obj(scene, "elevator").Area.Y < 410 && scene.Environment.Signals.Contains("latch"), "Latched plate drives lift.");
    Equal(scene.Environment.KeyCount, 1);
    var nearDoor = scene.Spawn(Size, new(565, 600));
    scene.TickMovement(nearDoor, Still, Actions.Interact, Actions.Interact);
    Equal(scene.Environment.KeyCount, 0);
    scene.TickMovement(nearDoor, Still, Actions.None, Actions.None);
    Equal(Obj(scene, "keyed").Collider, null);
  }

  private static void Step(CombatScene combat, Actions held = Actions.None, Actions pressed = Actions.None) =>
    combat.Tick(Still, held, pressed, () => Bounds);

  private static void Support() {
    foreach (var destination in new EnvironmentPoint[] { new(540, 520), new(350, 370), new(520, 360) }) {
      var enemy = new CombatSpawn("rider", new(420, 520), new(Art: "enemy"), CombatRuleResolver.Actor(false, null, null), Still);
      var movement = Movement([
        (new EnvironmentSpec("platform", "art", Speed: 508, Dwell: 2), Moving("ride", new(350, 520, 160, 20), destination))
      ]);
      Motor rider = movement.Spawn(Size, new(380, 520));
      for (int i = 0; i < 1000; i++) {
        movement.TickMovement(rider, Still, Actions.None, Actions.None);
        var deck = Obj(movement, "ride");
        Equal(rider.Support?.Id, "ride");
        Check(Math.Abs(rider.Feet.X - deck.Area.X - 30) < 0.005f, "Support drifted horizontally.");
        Equal(rider.Feet.Y, deck.Area.Y);
        Equal(rider.Velocity, Vector2.Zero);
      }
      var (scene, combat) = Combat([
        (new EnvironmentSpec("platform", "art", Speed: 508, Dwell: 2), Moving("ride", new(350, 520, 160, 20), destination))
      ], enemies: [enemy]);
      var platform = Obj(scene, "ride");
      for (int i = 0; i < 1000; i++) {
        Step(combat);
        var motor = combat.Spawns.Single().Actor!.Motor;
        Equal(motor.Support?.Id, "ride");
        Check(Math.Abs(motor.Feet.X - platform.Area.X - 70) < 0.005f, "Enemy support drifted.");
        Equal(motor.Feet.Y, platform.Area.Y);
      }
    }
  }

  private static void Surfaces() {
    var scene = Movement([
      (new EnvironmentSpec("conveyor", "art", Belt: -300), new("belt", "belt", new(190, 575, 130, 25))),
      (new EnvironmentSpec("ice", "art", Traction: 0), new("ice", "ice", new(350, 575, 140, 25))),
      (new EnvironmentSpec("wind", "art", Wind: 2400), new("wind", "wind", new(520, 420, 115, 180))),
      (new EnvironmentSpec("spring", "art", Activation: "trigger", Launch: new(120, -950)), new("spring", "spring", new(680, 380, 100, 220))),
      (new EnvironmentSpec("crumble", "art", Surface: "oneWay", Delay: 2, Regenerate: 3, Activation: "first", Rules: new(Reset: true)),
        new("crumble", "crumble", new(840, 550, 100, 10)))
    ]);
    var belt = scene.Spawn(Size, new(260, 575));
    scene.TickMovement(belt, new(WalkSpeed: 80), Actions.Right, Actions.None);
    Check(belt.Feet.X < 260 && belt.Velocity.X > 0 && belt.Belt == -300, "Belt contaminated input speed.");
    scene.TickMovement(belt, Still, Actions.Jump, Actions.Jump);
    Equal(belt.Belt, 0f);
    var ice = scene.Spawn(Size, new(405, 575));
    scene.TickMovement(ice, new(), Actions.Right, Actions.None);
    Equal(ice.Traction, 0f);
    Equal(ice.Velocity.X, 0f);
    var wind = scene.Spawn(Size, new(550, 530));
    scene.TickMovement(wind, Still, Actions.None, Actions.None);
    Check(Math.Abs(wind.Velocity.X - 40) < 0.001f, "Wind should apply bounded acceleration.");

    var spring = scene.Spawn(Size, new(715, 600));
    scene.TickMovement(spring, Still, Actions.Jump, Actions.Jump);
    Equal(spring.Velocity.Y, -950f);
    scene.TickMovement(spring, Still, Actions.None, Actions.None);
    Check(spring.Velocity.Y > -950 && spring.Velocity.Y < -850, "Spring must not relaunch or jump-cut inside its trigger.");

    var crumble = scene.Spawn(Size, new(885, 550));
    scene.TickMovement(crumble, Still, Actions.None, Actions.None);
    var platform = Obj(scene, "crumble");
    Equal(platform.Phase, "warning");
    scene.TickMovement(crumble, Still, Actions.None, Actions.None);
    Equal(platform.Phase, "warning");
    scene.TickMovement(crumble, Still, Actions.None, Actions.None);
    Equal(platform.Collider, null);
    Equal(crumble.Grounded, false);
    for (int i = 0; i < 16; i++) scene.TickMovement(crumble, Still, Actions.None, Actions.None);
    Check(platform.Blocked && platform.Collider is null, "Crumble regenerated into the falling actor.");
    scene.Environment!.RequestReset();
    scene.TickMovement(crumble, Still, Actions.None, Actions.None);
    Equal(platform.ResetPending, true);
    var away = scene.Spawn(Size, new(1020, 600));
    scene.TickMovement(away, Still, Actions.None, Actions.None);
    Equal(platform.Phase, "ready");
    Check(platform.Collider is not null, "Clearance should permit queued object reset.");
  }

  private static void Timers() {
    var objects = new (EnvironmentSpec, EnvironmentPlacement)[] {
      (new EnvironmentSpec("platform", "art", Speed: 180), Moving("deck", new(330, 450, 90, 20), new(600, 450))),
      (new EnvironmentSpec("switch", "art", Mode: "once"), new("once", "once", new(160, 560, 80, 40), Signal: "once"))
    };
    var enemy = new CombatSpawn("hit", new(270, 600), new(Art: "enemy"), CombatRuleResolver.Actor(false, null, null), Still);
    var (scene, combat) = Combat(objects, player: Player with { Melee = "slash" }, enemies: [enemy],
      slash: new(Active: 1, Recovery: 0, Volume: new(10, -55, 100, 55), HitStop: 3));
    Step(combat, pressed: Actions.Primary);
    Equal(combat.Freeze, 3);
    var deck = Obj(scene, "deck");
    Box position = deck.Area;
    int tick = scene.Environment!.TickIndex;
    var unrelated = Movement(objects);
    for (int i = 0; i < 30; i++) unrelated.TickMovement(unrelated.Spawn(Size), Still, Actions.None, Actions.None);
    Equal(deck.Area, position);
    Equal(scene.Environment.TickIndex, tick);
    for (int i = 0; i < 3; i++) Step(combat, pressed: Actions.Interact);
    Equal(deck.Area, position);
    Check(!Obj(scene, "once").Engaged, "Hit-stop leaked interaction.");
    ActionBuffer input = new();
    input.Sample(Actions.Interact);
    input.SuppressHeld();
    var suppressed = input.Consume();
    Step(combat, suppressed.Held, suppressed.Pressed);
    Check(deck.Area != position && !Obj(scene, "once").Engaged, "Suppressed input leaked on resume.");
    input.Sample(Actions.None);
    input.Sample(Actions.Interact);
    var fresh = input.Consume();
    Step(combat, fresh.Held, fresh.Pressed);
    Equal(Obj(scene, "once").Engaged, true);
    Equal(Obj(Movement(objects), "once").Engaged, false);
  }

  private static void Validation() {
    Equal(new SceneInstance(new("blank", Bounds, [], new(100, 100))).Environment, null);
    Invalid(() => new EnvironmentDefinition(new(false), new(Enabled: true), new Dictionary<string, EnvironmentSpec>(), [], Bounds));
    Invalid(() => new EnvironmentDefinition(Enabled, new(Available: true), new Dictionary<string, EnvironmentSpec>(), [], Bounds));
    Invalid(() => Definition([(new EnvironmentSpec("gate", "art"), new("g", "g", new(100, 100, 20, 20), Signal: "unknown"))]));
    Invalid(() => Definition([(new EnvironmentSpec("wind", "art"), new("bad id", "w", new(100, 100, 20, 20)))]));
    Invalid(() => Definition([(new EnvironmentSpec("wind", "art"), new("w", "w", new(100, 100, 0, 20)))]));
    Invalid(() => Definition([(new EnvironmentSpec("plate", "art", Mode: "toggle"), new("p", "p", new(100, 100, 20, 20), Signal: "p"))]));
    Invalid(() => Definition([(new EnvironmentSpec("platform", "art"), new("p", "p", new(100, 100, 20, 20), [new(100, 100), new(100, 100)]))]));
    Invalid(() => Definition([(new EnvironmentSpec("block", "art", Hits: ["laser"]), new("p", "p", new(100, 100, 20, 20)))]));
    var area = new Box(110, 110, 60, 20);
    var definition = new EnvironmentDefinition(Enabled with { Objects = new(false, true, true) },
      new(Objects: new(Enabled: true, Reset: false)), new Dictionary<string, EnvironmentSpec> {
        ["ice"] = new EnvironmentSpec("ice", "art", Traction: 0, Rules: new(Damage: false))
      }, [new("ice", "ice", area, Rules: new(Enabled: false, Reset: true))], Bounds);
    var ice = definition.Objects.Single();
    Equal(ice.Enabled, false);
    Equal(ice.Damage, false);
    Equal(ice.Reset, true);
    Equal(ice.Spec.Traction, 0f);
    Equal(ice.Sources["damage"], "archetype");
  }
}
