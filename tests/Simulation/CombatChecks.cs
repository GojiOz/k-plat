using System.Numerics;
using KPlat.Engine;

internal static class CombatChecks {
  private static readonly Box View = new(0, 0, 900, 410);
  private static readonly Tuning Still = new(WalkSpeed: 0, RunSpeed: 0);
  private static readonly ActorSpec Player = new(Team: "player", Width: 40, Height: 60, Art: "player", MuzzleX: 20, MuzzleY: -35);
  private static readonly ActorSpec Enemy = new(Width: 36, Height: 48, Art: "enemy");
  private static readonly MoveSpec Slash = new(Startup: 2, Active: 5, Recovery: 3,
    Volume: new(10, -55, 115, 55), KnockX: 0, KnockY: 0);
  private static readonly MoveSpec Shot = new(Recovery: 0, Projectile: "fast", KnockX: 0, KnockY: 0);

  public static (string, Action)[] All { get; } = [
    ("combat startup, facing, registry, recovery and chain", ActionTiming),
    ("combat ground and air moves, capability, ammo and restrictions", AirAndCapabilities),
    ("combat projectile sweep, wall tie, moving targets and pierce", ProjectileOrder),
    ("combat charge, aim, tap and input cancellation", Charge),
    ("combat stomp crossing, bounce, side and non-stompable contact", Stomp),
    ("combat health policies, resistance, iframes and knockback", Damage),
    ("combat rules precedence, scope, false/zero and content errors", Rules),
    ("combat boss vulnerability, threshold and course goal", Boss),
    ("combat timer freeze, blocked retry and camera hysteresis", Renewal),
    ("combat checkpoint, lives, pit, restart, permanence and fresh run", Death)
  ];

  private static void ActionTiming() {
    var left = EnemyAt("left", 105);
    var right = EnemyAt("right", 295);
    var combat = Create(Player with { Melee = "slash" }, [right, left],
      new() { ["slash"] = Slash with { Chain = "followup" }, ["followup"] = Slash with { Startup = 0, Damage = 2 } });
    Step(combat, Actions.Left, Actions.Primary);
    Equal(Actor(combat, "left").Hp, 5f);
    Equal(combat.Player.Attack!.Phase, "startup");
    Step(combat);
    Equal(Actor(combat, "left").Hp, 5f);
    Step(combat);
    Equal(Actor(combat, "left").Hp, 4f);
    for (int i = 0; i < 4; i++) Step(combat);
    Equal(Actor(combat, "left").Hp, 4f);
    Equal(Actor(combat, "right").Hp, 5f);
    Step(combat, pressed: Actions.Primary);
    for (int i = 0; i < 3; i++) Step(combat);
    Equal(Actor(combat, "left").Hp, 2f);
  }

  private static CombatActor Actor(CombatScene c, string id) => c.Spawns.Single(s => s.Definition.Id == id).Actor!;

  private static void AirAndCapabilities() {
    var enemy = EnemyAt("dummy", 271);
    var moves = new Dictionary<string, MoveSpec> {
      ["ground"] = Slash with { Restriction = "ground", Startup = 0 },
      ["air"] = Slash with { Restriction = "air", Startup = 0 }
    };
    var combat = Create(Player with { Melee = "ground", AirMelee = "air" }, [enemy], moves);
    Step(combat, Actions.Jump, Actions.Jump | Actions.Primary);
    Equal(combat.Player.Attack!.Id, "air");

    combat = Create(Player with { Melee = "ground" }, [enemy], moves);
    Step(combat, Actions.Jump, Actions.Jump | Actions.Primary);
    Equal(combat.Player.Attack, null);

    combat = Create(Player, [enemy], new() { ["shot"] = Shot });
    Step(combat, pressed: Actions.Primary | Actions.Secondary | Actions.Special);
    Equal(combat.Player.Attack, null);
    Equal(combat.Projectiles.Count, 0);

    combat = Create(Player with { Shot = "shot", Ammo = 1 }, [enemy],
      new() { ["shot"] = Shot with { AmmoCost = 1 } });
    Step(combat, pressed: Actions.Special);
    Equal(combat.Player.Ammo, 0);
    Step(combat, pressed: Actions.Special);
    Equal(Actor(combat, "dummy").Hp, 4f);
  }

  private static void Boss() {
    var boss = EnemyAt("boss", 270, Enemy with {
      Phases = [new(1, "slash", Period: 6, OpenTicks: 3), new(0.5f, "slash", Period: 8, OpenTicks: 4)],
      Sight = 0, Deaggro = 0
    }, new(Hp: 4, Iframes: 0));
    var moves = new Dictionary<string, MoveSpec> {
      ["slash"] = Slash with { Startup = 0, Active = 1, Recovery = 0, Damage = 2 }
    };
    var combat = Create(Player with { Melee = "slash" }, [boss], moves, goal: new(170, 340, 60, 60));
    for (int i = 0; i < 4; i++) Step(combat, pressed: Actions.Primary);
    Equal(Actor(combat, "boss").Hp, 2f);
    Step(combat);
    Equal(Actor(combat, "boss").PhaseIndex, 1);
    Equal(Actor(combat, "boss").Vulnerable, false);
    for (int i = 0; i < 5; i++) Step(combat, pressed: Actions.Primary);
    Equal(combat.GoalOpen, true);
    Equal(combat.Won, true);
  }

  private static void Charge() {
    var gun = Player with { Shot = "shot", Charged = "charged", ChargeTicks = 3 };
    var moves = new Dictionary<string, MoveSpec> { ["shot"] = Shot, ["charged"] = Shot with { Damage = 4 } };
    var bolt = new ProjectileSpec(Speed: 300, Aim: "eightWay");
    var combat = Create(gun, [], moves, bolt: bolt);
    Step(combat, pressed: Actions.Secondary);
    Equal(combat.Projectiles.Single().Move.Damage, 1f);

    combat = Create(gun, [], moves, bolt: bolt);
    Step(combat, Actions.Secondary, Actions.Secondary);
    Step(combat, Actions.Secondary);
    combat.CancelInput();
    Step(combat, Actions.Secondary);
    Step(combat);
    Equal(combat.Projectiles.Count, 0);
    Step(combat, Actions.Secondary, Actions.Secondary);
    Step(combat, Actions.Secondary);
    Step(combat, Actions.Secondary);
    Step(combat, Actions.Up | Actions.Left);
    var p = combat.Projectiles.Single();
    Equal(p.Move.Damage, 4f);
    Check(p.Velocity.X < 0 && p.Velocity.X == p.Velocity.Y, "Diagonal shot should use normalized up-left aim.");

    combat = Create(gun, [], moves, bolt: bolt);
    ActionBuffer input = new();
    input.Sample(Actions.Secondary);
    var edge = input.ConsumeEdges();
    combat.Tick(Still, edge.Held, edge.Pressed, () => View, edge.Released);
    input.Sample(Actions.None);
    input.Sample(Actions.Secondary);
    edge = input.ConsumeEdges();
    combat.Tick(Still, edge.Held, edge.Pressed, () => View, edge.Released);
    Equal(combat.Projectiles.Single().Move.Damage, 1f);
    Equal(combat.Player.Charge, 1);
    input.SuppressHeld();
    input.Sample(Actions.None);
    Equal(input.ConsumeEdges().Released, Actions.None);
  }

  private static CombatScene Create(ActorSpec player, CombatSpawn[] enemies,
    Dictionary<string, MoveSpec>? moves = null, CombatRulesPatch? settings = null,
    ActorPolicy? playerPolicy = null, Vector2? feet = null, Shape[]? geometry = null,
    ProjectileSpec? bolt = null, CheckpointSpec[]? checkpoints = null, Box? goal = null) {
    Vector2 start = feet ?? new Vector2(200, 400);
    var definition = new SceneDefinition("test", new(0, 0, 1000, 600),
      geometry ?? [new("floor", new(0, 400, 1000, 100))], start, new([], checkpoints, Goal: goal));
    var scene = new SceneInstance(definition);
    return scene.EnableCombat(new(new(), moves ?? new(), new() { ["fast"] = bolt ?? new(Speed: 24000) }),
      CombatRuleResolver.Scene((settings ?? new()) with { Enabled = true }, null), enemies,
      new("player", start, player, CombatRuleResolver.Actor(true, playerPolicy, null), Still));
  }

  private static void Damage() {
    var contact = EnemyAt("enemy", 219, Enemy with { Contact = 1 });
    var combat = Create(Player, [contact], playerPolicy: new(Hp: 3, Iframes: 12));
    Step(combat);
    Equal(combat.Player.Hp, 2f);
    Check(combat.Player.Motor.Velocity is { X: < 0, Y: < 0 }, "Contact applies an away/up impulse.");
    for (int i = 0; i < 4; i++) Step(combat);
    Equal(combat.Player.Hp, 2f);
    combat = Create(Player with { Resistance = new() { ["contact"] = 0 } }, [contact], playerPolicy: new(Damage: "oneHit"));
    Step(combat);
    Equal(combat.Player.Hp, 1f);
    Equal(combat.Player.Iframes, 0);
    Equal(combat.Player.Motor.Velocity, Vector2.Zero);
    combat = Create(Player, [contact], playerPolicy: new(Damage: "oneHit"), settings: new(Lives: 1));
    Step(combat);
    Equal(combat.GameOver, true);
    Equal(combat.Deaths, 1);
    Step(combat);
    Equal(combat.Deaths, 1);
  }

  private static void Death() {
    var permanent = EnemyAt("permanent", 265, policy: new(Damage: "oneHit"));
    var renewing = EnemyAt("reset", 298, policy: new(Damage: "oneHit", Respawn: "checkpoint"));
    var contact = EnemyAt("contact", 537, Enemy with { Contact = 1 });
    CheckpointSpec[] checkpoints = [new("point", new(170, 350, 60, 50), 340, 400)];
    var moves = new Dictionary<string, MoveSpec> { ["slash"] = Slash with { Startup = 0 } };
    var spec = Player with { Melee = "slash" };
    var combat = Create(spec, [permanent, renewing, contact], moves, new(Lives: 2), new(Damage: "oneHit"),
      checkpoints: checkpoints);
    Step(combat, pressed: Actions.Primary);
    Equal(combat.Checkpoint!.Id, "point");
    Equal(combat.Spawns.Single(s => s.Definition.Id == "permanent").Defeated, true);
    var other = Create(Player, []);
    Step(other);
    Equal(combat.TickIndex, 1);
    Equal(combat.Spawns.Single(s => s.Definition.Id == "permanent").Defeated, true);
    var run = new Tuning(WalkSpeed: 600, RunSpeed: 600, Acceleration: 24000);
    for (int i = 0; i < 55 && combat.Deaths == 0; i++)
      combat.Tick(run, Actions.Right, Actions.None, () => View);
    Equal(combat.Lives, 1);
    Equal(combat.Player.Motor.Feet, new Vector2(340, 400));
    Equal(combat.Player.Motor.Velocity, Vector2.Zero);
    Equal(combat.Player.Attack, null);
    Equal(combat.Spawns.Single(s => s.Definition.Id == "permanent").Defeated, true);
    Equal(combat.Spawns.Single(s => s.Definition.Id == "reset").Defeated, false);
    Equal(Create(spec, [permanent], moves).Spawns[0].Defeated, false);

    foreach (string mode in new[] { "restart", "checkpoint" }) {
      combat = Create(Player, [], settings: new(Death: mode, Lives: 2),
        geometry: [new("short", new(0, 400, 245, 45))],
        checkpoints: [new("point", new(175, 340, 50, 60), 100, 400)]);
      for (int i = 0; i < 120 && combat.Deaths == 0; i++)
        combat.Tick(run, Actions.Right, Actions.None, () => View);
      Equal(combat.Deaths, 1);
      Equal(combat.Player.Motor.Feet.X, mode == "restart" ? 200f : 100f);
    }
  }

  private static CombatSpawn EnemyAt(string id, float x, ActorSpec? spec = null, ActorPolicy? policy = null) =>
    new(id, new(x, 400), spec ?? Enemy, CombatRuleResolver.Actor(false, policy ?? new(Iframes: 0), null), Still);

  private static void Equal<T>(T actual, T expected) =>
    Check(EqualityComparer<T>.Default.Equals(actual, expected), $"Expected {expected}, got {actual}.");

  private static void Check(bool result, string message) {
    if (!result) throw new Exception(message);
  }

  private static void Invalid(Action action) {
    try {
      action();
      throw new Exception("Expected invalid data.");
    } catch (InvalidDataException) { }
  }

  private static void ProjectileOrder() {
    var gun = Player with { Shot = "shot" };
    var moves = new Dictionary<string, MoveSpec> { ["shot"] = Shot };
    var targets = new[] { EnemyAt("a-far", 490), EnemyAt("z-near", 270), EnemyAt("ally", 244, Enemy with { Team = "player" }) };
    var combat = Create(gun, targets, moves);
    Step(combat, pressed: Actions.Special);
    Equal(Actor(combat, "z-near").Hp, 4f);
    Equal(Actor(combat, "a-far").Hp, 5f);
    Equal(Actor(combat, "ally").Hp, 5f);

    Shape floor = new("floor", new(0, 400, 1000, 100));
    combat = Create(gun, targets, moves,
      geometry: [floor, new("thin", new(252, 310, 2, 90))]);
    Step(combat, pressed: Actions.Special);
    Equal(combat.Projectiles.Count, 0);
    Equal(Actor(combat, "z-near").Hp, 5f);

    combat = Create(gun, targets, moves, geometry: [floor, new("thin", new(420, 310, 2, 90))],
      bolt: new(Speed: 24000, Pierce: true));
    Step(combat, pressed: Actions.Special);
    Equal(Actor(combat, "z-near").Hp, 4f);
    Equal(Actor(combat, "a-far").Hp, 5f);

    var crossing = EnemyAt("crossing", 242, Enemy with { Behavior = "patrol", Roam = 100 }) with {
      Movement = new(WalkSpeed: 2400, RunSpeed: 2400, Acceleration: 24000)
    };
    combat = Create(gun with { MuzzleX = 15 }, [crossing], moves, bolt: new(Speed: 1500, Radius: 1));
    Step(combat, pressed: Actions.Special);
    Equal(Actor(combat, "crossing").Hp, 4f);
  }

  private static void Renewal() {
    var spec = Player with { Melee = "slash" };
    var moves = new Dictionary<string, MoveSpec> { ["slash"] = Slash with { Startup = 0, HitStop = 2 } };
    var timing = EnemyAt("timed", 240, policy: new(Damage: "oneHit", Respawn: "timed", Delay: 2));
    var combat = Create(spec, [timing], moves);
    Step(combat, pressed: Actions.Primary);
    Equal(combat.Spawns[0].Remaining, 2);
    for (int i = 0; i < 2; i++) Step(combat);
    Equal(combat.TickIndex, 1);
    Equal(combat.Spawns[0].Remaining, 2);
    var run = new Tuning(WalkSpeed: 600, RunSpeed: 600, Acceleration: 24000);
    for (int i = 0; i < 2; i++) combat.Tick(run, Actions.Right, Actions.None, () => View);
    Equal(combat.Spawns[0].Pending, true);
    for (int i = 0; i < 12; i++) combat.Tick(run, Actions.Right, Actions.None, () => View);
    Equal(combat.Spawns[0].Defeated, false);

    var camera = EnemyAt("camera", 300, policy: new(Damage: "oneHit", Respawn: "camera", Margin: 80));
    combat = Create(spec, [camera], moves);
    Step(combat, pressed: Actions.Primary);
    Step(combat); Step(combat);
    Step(combat, view: new(320, 0, 500, 500));
    Equal(combat.Spawns[0].CameraExited, false);
    Step(combat, view: new(450, 0, 500, 500));
    Equal(combat.Spawns[0].CameraExited, true);
    Step(combat, view: new(320, 0, 500, 500));
    Equal(combat.Spawns[0].Defeated, true);
    Step(combat);
    Equal(combat.Spawns[0].Defeated, false);
  }

  private static void Rules() {
    var policy = CombatRuleResolver.Actor(false, new(Damage: "oneHit", Respawn: "timed", Delay: 44),
      new(Delay: 12, Iframes: 20), new(Damage: "numericHp", Hp: 9), new(Respawn: "never", Delay: 0, Iframes: 0));
    Equal(policy.Damage, "numericHp");
    Equal(policy.Sources["damage"], "archetype");
    Equal(policy.Delay, 0);
    Equal(policy.Iframes, 0);
    Equal(policy.Respawn, "never");
    Equal(CombatRuleResolver.Scene(new(Enabled: true, HealthHud: true), new(Enabled: false, HealthHud: false)).HealthHud, false);
    Equal(CombatRuleResolver.Scene(null, null).Enabled, false);
    Invalid(() => CombatRuleResolver.Scene(null, new(Enabled: true)));
    Invalid(() => CombatRuleResolver.Actor(false, new(Respawn: "sceneReentry"), null, placement: new(Respawn: "never")));
    Invalid(() => CombatRuleResolver.Actor(false, new(Delay: -1), null, placement: new(Delay: 0)));
    Invalid(() => CombatRuleResolver.Actor(true, new(Respawn: "never"), null));
    Invalid(() => CombatValidation.Catalog(new(new(), new() { ["bad"] = Shot }, new())));
    var scene = new SceneInstance(new("disabled", View, [], Vector2.Zero, new([])));
    try {
      scene.EnableCombat(new(new(), new(), new()), CombatRuleResolver.Scene(null, null), [],
        new("player", Vector2.Zero, Player, CombatRuleResolver.Actor(true, null, null), Still));
      throw new Exception("Disabled scene accepted combat.");
    } catch (InvalidOperationException) { }
    string file = Path.GetTempFileName();
    try {
      foreach (string json in new[] { """{"enabled":true,"enabled":false}""", """{"healthHud":null}""",
        """{"unknown":false}""", """{"lives":"3"}""" }) {
        File.WriteAllText(file, json);
        Invalid(() => ContentJson.Read<CombatRulesPatch>(file));
      }
    } finally {
      File.Delete(file);
    }
  }

  private static void Step(CombatScene combat, Actions held = Actions.None, Actions pressed = Actions.None, Box? view = null) =>
    combat.Tick(Still, held, pressed, () => view ?? View);

  private static void Stomp() {
    var spec = Player with { Stomp = 3 };
    var hazard = EnemyAt("target", 200, Enemy with { Contact = 1 });
    var combat = Create(spec, [hazard], feet: new(200, 328));
    for (int i = 0; i < 24; i++) Step(combat);
    Equal(Actor(combat, "target").Hp, 2f);
    Equal(combat.Player.Hp, 5f);
    Check(combat.Player.Motor.Feet.Y < 352, "A stomp must bounce above the enemy.");
    combat = Create(spec, [hazard], feet: new(215, 400));
    Step(combat);
    Equal(Actor(combat, "target").Hp, 5f);
    Equal(combat.Player.Hp, 4f);
    combat = Create(spec, [hazard with { Spec = hazard.Spec with { Stompable = false } }], feet: new(200, 328));
    for (int i = 0; i < 14; i++) Step(combat);
    Equal(Actor(combat, "target").Hp, 5f);
    Equal(combat.Player.Hp, 4f);
  }
}
