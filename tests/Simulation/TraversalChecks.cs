using System.Numerics;
using KPlat.Engine;

internal static class TraversalChecks {
  public static (string, Action)[] All => [
    ("traversal opt-out, typed precedence and invalid regions", Rules),
    ("air jump edge and budget, coyote, one-way drop", AirJump),
    ("dash at maximum speed, thin obstruction and cooldown", Dash),
    ("foot-anchored crouch, crawl and blocked stand", Crouch),
    ("wall slide, away vector and steering lock", Wall),
    ("ledge hang, swept mantle and covered rejection", Ledge),
    ("ladder alignment, one-way top entry and jump dismount", Climb),
    ("water current, swim acceleration, drag and surface breach", Swim),
    ("charge release, suppressed release and slam landing", ChargeAndSlam),
    ("glide, hover and directional flight budgets", Aerial),
    ("traversal slam shares terrain and actor damage without a second stomp", SlamIntegration),
    ("traversal carry release, stance hurtbox and profile clearance", CarryIntegration),
    ("moving support relocation and active traversal timers", TransportAndTimers),
    ("dynamic obstruction aborts an in-progress mantle", MantleAbort),
    ("damage and death clear advanced locomotion", DamageReset)
  ];

  private static readonly Box Bounds = new(0, 0, 900, 700);
  private static readonly Shape Floor = new("floor", new(0, 500, 900, 60));

  private static void Aerial() {
    var f = Create(new() { Glide = true, Hover = true, HoverTicks = 3, Flight = true, FlightTicks = 4 },
      [Floor], new(70, 500));
    f.Tick(Actions.Jump, Actions.Jump);
    for (int i = 0; i < 4; i++) f.Tick(Actions.Traversal | Actions.Right);
    Check(f.State.Mode == "flight" && f.State.FlightRemaining == 0 && f.Motor.Velocity.X > 0, "Directional flight budget.");
    for (int i = 0; i < 3; i++) f.Tick(Actions.Traversal);
    Check(f.State.Mode == "hover" && f.Motor.Velocity.Y == 0 && f.State.HoverRemaining == 0, "Hover budget.");
    f.Tick(Actions.Traversal | Actions.Right);
    Check(f.State.Mode == "glide", "Glide follows exhausted powered modes.");
    f.Tick();
    Check(f.Motor.Velocity.Y > 0 && f.State.Mode == "normal", "Release returns gravity.");
    for (int i = 0; i < 90; i++) f.Tick();
    Check(f.Motor.Grounded && f.State.FlightRemaining == 4 && f.State.HoverRemaining == 3, "Landing recharge.");
  }

  private static void AirJump() {
    var f = Create(new() { AirJumps = 1, AirJumpSpeed = 700 }, [Floor], new(100, 500));
    f.Tick(Actions.Jump, Actions.Jump);
    Check(f.State.Jumps == 1, "Ground jump spent the air jump.");
    f.Tick(Actions.Jump);
    Check(f.State.Jumps == 1, "Holding Jump spent the air jump.");
    f.Tick();
    f.Tick(Actions.Jump, Actions.Jump);
    Check(f.State.Jumps == 0 && f.Motor.Velocity.Y == -700, "Second edge should jump at the authored speed.");
    var deck = new Shape("deck", new(30, 400, 250, 8), Surface.OneWay);
    var drop = Create(new() { AirJumps = 1, Charge = true }, [Floor, deck], new(100, 400));
    drop.Tick(Actions.Down | Actions.Jump | Actions.Traversal, Actions.Jump | Actions.Traversal);
    Check(drop.Motor.Feet.Y > 400 && drop.State.Jumps == 1 && drop.State.ChargeTicks == 0, "Drop wins over charge and air jump.");

    var lip = Create(new() { AirJumps = 1 }, [new("lip", new(0, 500, 105, 32))], new(105, 500));
    while (lip.Motor.Grounded) lip.Tick(Actions.Right | Actions.Run);
    lip.Tick(Actions.Jump, Actions.Jump);
    Check(lip.State.Jumps == 1 && lip.Motor.Velocity.Y < 0, "Coyote must precede the air jump.");
    var buffer = Create(new() { AirJumps = 1 }, [Floor], new(100, 499));
    buffer.Tick();
    buffer.Tick(Actions.Jump, Actions.Jump);
    buffer.Tick(Actions.Jump);
    Check(buffer.Motor.Velocity.Y < 0 && buffer.State.Jumps == 1, "Buffered landing jump should stay ordinary.");
  }

  private static void ChargeAndSlam() {
    var f = Create(new() { Charge = true, ChargeTicks = 4, ChargeMin = 500, ChargeMax = 900,
      Slam = true, SlamSpeed = 1700, SlamRecovery = 3 }, [Floor], new(100, 500));
    Actions chord = Actions.Down | Actions.Traversal;
    f.Tick(chord, Actions.Traversal);
    f.Tick(chord);
    f.State.CancelInput();
    f.Tick(Actions.None, Actions.None, Actions.Traversal);
    Check(f.Motor.Grounded, "Suppressed charge fired.");
    f.Tick(chord, Actions.Traversal);
    for (int i = 0; i < 3; i++) f.Tick(chord);
    f.Tick(Actions.None, Actions.None, Actions.Traversal);
    Check(f.Motor.Velocity.Y == -900, "Full charged jump impulse.");
    for (int i = 0; i < 5; i++) f.Tick();
    f.Tick(chord, Actions.Traversal);
    Check(f.State.SlamStep, "Explicit airborne slam started.");
    for (int i = 0; i < 6 && !f.Motor.Grounded; i++) f.Tick();
    Check(f.State.SlamLanding == Floor && f.State.Mode == "slamRecovery", "One slam landing event.");
    f.Tick();
    Check(f.State.SlamLanding is null && !f.State.SlamStep, "Landing event must clear on the next tick.");
  }

  private static void CarryIntegration() {
    Vector2 entry = new(100, 500);
    Shape roof = new("roof", new(400, 360, 170, 74));
    var physical = new PhysicalDefinition(new(true, true, Player: new(Strength: 5, Range: 70)), null,
      new Dictionary<string, PhysicalSpec> {
        ["crate"] = new("crate", 36, 36, Rules: new(Lift: true, Mass: 1, ThrowDamage: 2))
      }, [new("crate", "crate", 164, 500)], true);
    var (scene, combat) = CreateCombat(new() {
      GroundDash = true, CrouchHeight = 60, CrouchHurtHeight = 68
    }, [Floor, roof], entry, physical: physical);
    void Tick(Actions held = Actions.None, Actions pressed = Actions.None) =>
      combat.Tick(new(), held, pressed, () => Bounds);

    Tick(Actions.None, Actions.Grab | Actions.Dash);
    Check(scene.Physical!.Carried is not null && combat.Player.Motor.Locomotion!.Mode != "dash",
      "A simultaneous lift should take precedence over dash.");
    Tick(Actions.Jump, Actions.Jump);
    Tick(Actions.Right, Actions.Grab);
    var prop = scene.Physical.Targets.Single();
    Check(prop.Thrown && prop.Motor.Velocity.X > 0,
      "Midair release should preserve separation and inherited motion.");
    for (int i = 0; i < 8; i++) Tick();
    Check(!prop.Motor.Collider.Overlaps(combat.Player.Motor.Collider), "Throw should clear the owner after moving.");
    (_, combat) = CreateCombat(new() { CrouchHeight = 60, CrouchHurtHeight = 68 },
      [Floor, roof], new(380, 500));
    for (int i = 0; i < 45 && combat.Player.Motor.Feet.X < 442; i++) Tick(Actions.Down | Actions.Right);
    Check(combat.Player.Motor.Feet.X >= 442, "Expected the crouched player under the roof.");
    Check(combat.Player.Motor.IsCrouched && combat.Player.Hurtbox.Height == 68, "Independent crouched hurtbox missing.");
    Check(!combat.SwitchPlayer(combat.Player.Spawn), "A standing profile should not spawn inside the roof.");
    for (int i = 0; i < 260 && combat.Player.Motor.Feet.X < 603; i++) Tick(Actions.Down | Actions.Right);
    Check(combat.SwitchPlayer(combat.Player.Spawn) && !combat.Player.Motor.IsCrouched, "Profile switch did not normalize stance.");
  }

  private static void Check(bool condition, string message) {
    if (!condition) throw new InvalidOperationException(message);
  }

  private static void Climb() {
    var ladder = new TraversalRegion("ladder", "ladder", new(60, 320, 80, 180), Align: true);
    var deck = new Shape("deck", new(30, 320, 240, 12), Surface.OneWay);
    var f = Create(new() { Climb = true }, [Floor, deck], new(135, 500), ladder);
    f.Tick();
    Check(f.State.Mode == "normal", "Merely overlapping attached to a ladder.");
    for (int i = 0; i < 44; i++) f.Tick(Actions.Up);
    Check(f.Motor.Feet.Y <= 320.01f && Math.Abs(f.Motor.Feet.X - 100) < 1, "Climb reached aligned one-way top.");
    f.Tick(Actions.Down);
    Check(f.State.Mode == "climb" && f.Motor.Feet.Y > 320, "Down should re-enter from the top.");
    f.Tick(Actions.Jump, Actions.Jump);
    Check(f.State.Mode == "normal" && f.Motor.Velocity.Y < 0, "Jump should detach.");
  }

  private static Fixture Create(TraversalPatch patch, Shape[] geometry, Vector2 feet, params TraversalRegion[] regions) {
    var traversal = new TraversalDefinition(new(Available: true), new(Enabled: true), regions, Bounds);
    var scene = new SceneInstance(new("test", Bounds, geometry, feet, traversal: traversal));
    return new(scene, scene.Spawn(new(40, 100), feet, traversal.Resolve(true, profile: patch, height: 100)));
  }

  private static (SceneInstance, CombatScene) CreateCombat(TraversalPatch patch, Shape[] geometry,
    Vector2 feet, EnvironmentDefinition? environment = null, PhysicalDefinition? physical = null,
    CombatSpawn[]? enemies = null) {
    var traversal = new TraversalDefinition(new(Available: true, Enabled: true), null, [], Bounds);
    ActorSpec hero = new(Team: "player", Width: 40, Height: 100, Art: "hero", Stomp: 9, Melee: "hit");
    var scene = new SceneInstance(new("traversal-combat", Bounds, geometry, feet,
      new CombatCourse([]), environment, physical, traversal));
    var combat = scene.EnableCombat(new(new(), new() {
      ["hit"] = new(Volume: new(0, -100, 120, 95), Damage: 1, HitStop: 4)
    }, new()), CombatRuleResolver.Scene(new(Enabled: true), null), enemies ?? [],
      new("player", feet, hero, CombatRuleResolver.Actor(true, new(Hp: 8), null), new(),
        Traversal: traversal.Resolve(true, profile: patch, height: hero.Height)));
    return (scene, combat);
  }

  private static void Crouch() {
    var roof = new Shape("roof", new(100, 385, 150, 45));
    var f = Create(new() { CrouchHeight = 60, CrawlSpeed = 220 }, [Floor, roof], new(70, 500));
    for (int i = 0; i < 24; i++) f.Tick(Actions.Down | Actions.Right);
    Check(f.Motor.Feet.X > 120 && f.Motor.Feet.Y == 500 && f.Motor.Collider.Height == 60, "Crawl feet drifted or was blocked.");
    f.Tick();
    Check(f.Motor.IsCrouched && f.State.Rejected == "Standing clearance", "Roof must prevent standing.");
    for (int i = 0; i < 70; i++) f.Tick(Actions.Right);
    Check(!f.Motor.IsCrouched && f.Motor.Collider.Height == 100, "Standing height did not restore.");
  }

  private static void DamageReset() {
    foreach (bool lethal in new[] { false, true }) {
      var hazard = new EnvironmentSpec("hazard", "hazard", Lethal: lethal, Damage: 2, Teams: ["player"]);
      var environment = new EnvironmentDefinition(new(true, true), null,
        new Dictionary<string, EnvironmentSpec> { ["hazard"] = hazard },
        [new("hazard", "hazard", new(146, 420, 95, 80))], Bounds);
      var (_, combat) = CreateCombat(new() { GroundDash = true }, [Floor], new(100, 500), environment);
      Motor original = combat.Player.Motor;
      combat.Tick(new(), Actions.Right, Actions.Dash, () => Bounds);
      Check(original.Locomotion!.Mode == "dash", "Expected dash before the hazard.");
      combat.Tick(new(), Actions.Right, Actions.None, () => Bounds);
      if (lethal) {
        Check(combat.Deaths == 1 && combat.Player.Motor != original &&
          combat.Player.Motor.Locomotion!.Cooldown == 0 && !combat.Player.Motor.IsCrouched,
          "Death should create a clear standing motor.");
      } else {
        Check(combat.Player.Hp == 6 && original.Locomotion.Mode == "normal" && original.Velocity.Y < 0,
          "Damage should cancel dash and apply the ordinary knockback.");
      }
    }
  }

  private static void Dash() {
    var wall = new Shape("thin", new(157, 280, 2, 220));
    var f = Create(new() { GroundDash = true, DashSpeed = 2400, DashTicks = 10, DashCooldown = 12 }, [Floor, wall], new(100, 500));
    f.Tick(Actions.Right, Actions.Dash);
    Check(f.Motor.Feet.X <= 137.001f && f.State.Mode == "normal", "Dash tunneled through or retained thrust on a thin wall.");
    f.Tick(Actions.Left, Actions.Dash);
    Check(f.State.Mode == "normal" && f.State.Cooldown > 0, "Cooldown allowed immediate redash.");
    for (int i = 0; i < 13; i++) f.Tick();
    f.Tick(Actions.Left, Actions.Dash);
    Check(f.State.Mode == "dash" && f.Motor.Velocity.X < 0, "Cooldown did not end.");
  }

  private static void Ledge() {
    Shape ledge = new("lip", new(165, 370, 120, 130));
    var f = Create(new() { Ledge = true, LedgeReach = 24, LedgeHeight = 70 }, [Floor, ledge], new(132, 433));
    f.Tick(Actions.Right);
    Check(f.State.Mode == "hang" && f.State.LedgeTarget is not null, "Expected reachable ledge.");
    for (int i = 0; i < 20; i++) f.Tick(Actions.Up);
    Check(f.Motor.Grounded && f.Motor.Feet.Y == 370 && f.Motor.Feet.X > 185, "Mantle failed to clear side and reach the top.");
    var blocked = Create(new() { Ledge = true, LedgeReach = 24, LedgeHeight = 70 },
      [Floor, ledge, new("cap", new(165, 245, 120, 46))], new(132, 433));
    blocked.Tick(Actions.Right);
    Check(blocked.State.Mode != "hang" && blocked.State.Rejected == "Ledge clearance", "Overhang must reject the ledge.");
  }

  private static void MantleAbort() {
    var ledge = new Shape("lip", new(165, 370, 140, 130));
    var cap = new EnvironmentSpec("platform", "cap", Speed: 2400, Dwell: 90);
    var environment = new EnvironmentDefinition(new(true, true), null,
      new Dictionary<string, EnvironmentSpec> { ["cap"] = cap },
      [new("cap", "cap", new(260, 245, 55, 46), [new(260, 245), new(180, 245)])], Bounds);
    var traversal = new TraversalDefinition(new(Available: true, Enabled: true), null, [], Bounds);
    Vector2 feet = new(132, 433);
    var scene = new SceneInstance(new("dynamic-ledge", Bounds, [Floor, ledge], feet,
      environment: environment, traversal: traversal));
    Motor climber = scene.Spawn(new(40, 100), feet, traversal.Resolve(true,
      new() { Ledge = true, LedgeReach = 24, LedgeHeight = 70 }));
    scene.TickMovement(climber, new(), Actions.Right, Actions.None);
    Check(climber.Locomotion!.Mode == "hang", "Initial mantle route should be clear.");
    for (int i = 0; i < 17 && climber.Locomotion.Rejected is null; i++)
      scene.TickMovement(climber, new(), Actions.Up, Actions.None);
    Check(climber.Locomotion.Rejected == "Mantle obstruction" &&
      !climber.Collider.Overlaps(scene.Environment!.Objects.Single().Area), "Moving cap must abort without embedding.");
  }

  private static void Rules() {
    var game = new TraversalRules(true, true, Player: new() { AirJumps = 3, GroundDash = true });
    var scene = new TraversalRules(Player: new() { AirJumps = 2 });
    var definition = new TraversalDefinition(game, scene, [], Bounds);
    var settings = definition.Resolve(true, new() { AirJumps = 1 }, new() { GroundDash = false }, new() { AirJumps = 0 })!;
    Check(settings.AirJumps == 0 && !settings.GroundDash && settings.Sources.Contains("placement"), "Precedence lost explicit false/zero.");
    var disabled = new TraversalDefinition(game, scene with { Enabled = false }, [], Bounds);
    Check(disabled.Resolve(true) is null, "Scene disable should opt out.");
    Reject(() => new TraversalDefinition(null, new(Enabled: true), [], Bounds));
    Reject(() => definition.Resolve(true, new() { AirJumps = -1 }, placement: new() { AirJumps = 1 }));
    var water = new TraversalRegion("pool", "water", new(60, 360, 200, 140));
    Reject(() => new TraversalDefinition(game, scene, [water, water], Bounds));

    var plain = new SceneInstance(new("plain", Bounds, [Floor], new(120, 500)));
    var original = plain.Spawn(new(40, 100));
    var disabledScene = new SceneInstance(new("disabled", Bounds, [Floor], new(120, 500), traversal: disabled));
    var optedOut = disabledScene.Spawn(original.Size, original.Feet, settings);
    for (int i = 0; i < 50; i++) {
      Actions action = i == 0 ? Actions.Jump : Actions.None;
      original.Tick(plain, new(), Actions.Right | action, action);
      optedOut.Tick(disabledScene, new(), Actions.Right | action | Actions.Traversal, action | Actions.Dash);
      Check(optedOut.Feet == original.Feet && optedOut.Velocity == original.Velocity, "Disabled traversal changed baseline movement.");
    }
  }

  private static void Reject(Action test) {
    try { test(); }
    catch (InvalidDataException) { return; }
    throw new InvalidOperationException("Expected traversal validation failure.");
  }

  private static void SlamIntegration() {
    var block = new EnvironmentSpec("block", "brick", Hp: 2, Hits: ["slam"]);
    var environment = new EnvironmentDefinition(new(true, true), null,
      new Dictionary<string, EnvironmentSpec> { ["brick"] = block },
      [new("brick", "brick", new(70, 430, 80, 70))], Bounds);
    var (scene, combat) = CreateCombat(new() { Slam = true, SlamDamage = 2 }, [Floor], new(100, 340), environment);
    combat.Tick(new(), Actions.Down, Actions.Traversal, () => Bounds);
    for (int i = 0; i < 10; i++) combat.Tick(new(), Actions.None, Actions.None, () => Bounds);
    Check(scene.Environment!.Objects.Single().Collider is null, "Slam should remove an authored slam block.");

    var victim = new CombatSpawn("victim", new(100, 500), new(Art: "victim", Width: 60, Height: 60),
      CombatRuleResolver.Actor(false, new(Hp: 8), null), new());
    (_, combat) = CreateCombat(new() { Slam = true, SlamDamage = 2 }, [Floor], new(100, 340), enemies: [victim]);
    combat.Tick(new(), Actions.Down, Actions.Traversal, () => Bounds);
    for (int i = 0; i < 10; i++) combat.Tick(new(), Actions.None, Actions.None, () => Bounds);
    Check(combat.Spawns.Single().Actor?.Hp == 6, "Slam must deal its own damage once without ordinary stomp.");
  }

  private static void Swim() {
    var water = new TraversalRegion("pool", "water", new(60, 380, 220, 120), CurrentX: 100);
    var f = Create(new() { Swim = true }, [Floor], new(120, 415), water);
    for (int i = 0; i < 6; i++) f.Tick();
    Check(f.State.Mode == "swim" && f.Motor.Velocity.X > 0, "Current did not accelerate swimmer.");
    f.Tick(Actions.Up | Actions.Jump, Actions.Jump);
    Check(f.Motor.Velocity.Y < -500, "Surface breach impulse missing.");
    for (int i = 0; i < 10; i++) f.Tick(Actions.Up);
    Check(f.Motor.Feet.Y < 380 && f.State.Region is null, "Breach was caught by water on ascent.");
  }

  private static void TransportAndTimers() {
    var deck = new EnvironmentSpec("platform", "deck", Surface: "oneWay", Speed: 120);
    var environment = new EnvironmentDefinition(new(true, true), null,
      new Dictionary<string, EnvironmentSpec> { ["deck"] = deck },
      [new("deck", "deck", new(50, 400, 200, 16), [new(50, 400), new(400, 400)])], Bounds);
    var victim = new CombatSpawn("victim", new(192, 500), new(Art: "victim", Width: 30, Height: 135),
      CombatRuleResolver.Actor(false, new(Hp: 8), null), new());
    var (_, combat) = CreateCombat(new() { GroundDash = true, DashCooldown = 30 }, [Floor],
      new(100, 400), environment, enemies: [victim]);
    combat.Tick(new(), Actions.None, Actions.None, () => Bounds);
    Check(combat.Player.Motor.Feet.X == 102 && combat.Player.Motor.Support?.Id == "deck",
      "Moving support should transport the player by its actual delta once.");
    combat.Tick(new(), Actions.Right, Actions.Dash | Actions.Primary, () => Bounds);
    var state = combat.Player.Motor.Locomotion!;
    Check(combat.Freeze == 4 && state.Cooldown == 30, "Attack did not establish hit-stop during dash.");
    Vector2 feet = combat.Player.Motor.Feet;
    for (int i = 0; i < 4; i++)
      combat.Tick(new(), Actions.None, Actions.Traversal, () => throw new InvalidOperationException("Hit-stop updated view."));
    Check(state.Cooldown == 30 && combat.Player.Motor.Feet == feet, "Hit-stop advanced traversal or transport.");
    combat.Tick(new(), Actions.None, Actions.None, () => Bounds);
    Check(state.Cooldown == 29, "Cooldown did not resume on an active tick.");
  }

  private static void Wall() {
    Shape wall = new("wall", new(160, 220, 16, 280));
    var f = Create(new() { WallSlide = true, WallJump = true, WallFall = 100, WallLock = 4 },
      [Floor, wall], new(140, 385));
    f.Tick(Actions.Right);
    Check(f.State.Mode == "wallSlide" && f.Motor.Velocity.Y <= 100, "Wall slide missed solid side.");
    f.Tick(Actions.Right | Actions.Jump, Actions.Jump);
    Check(f.Motor.Velocity.X < 0 && f.Motor.Velocity.Y < 0 && f.State.SteeringLock == 4, "Wall jump should point away.");
    f.Tick(Actions.Right);
    Check(f.Motor.Velocity.X < 0 && f.State.SteeringLock == 3, "Steering lock did not hold.");
  }

  private sealed record Fixture(SceneInstance Scene, Motor Motor) {
    public Locomotion State => Motor.Locomotion!;

    public void Tick(Actions held = Actions.None, Actions pressed = Actions.None, Actions released = Actions.None) =>
      Scene.TickMovement(Motor, new(), held, pressed, released);
  }
}
