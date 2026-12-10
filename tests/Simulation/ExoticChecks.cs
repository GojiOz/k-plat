using System.Numerics;
using KPlat.Engine;

internal static class ExoticChecks {
  public static (string, Action)[] All => [
    ("exotic optional rules, explicit overrides and invalid placements", Rules),
    ("grapple directional ordering, range, tag and solid occlusion", Aim),
    ("pull reaches stop distance and sweeps body against thin solids", Pull),
    ("swing finite unilateral rope, pumping, reel limits and release momentum", Swing),
    ("swing rope correction cannot move the body through solid walls", RopeClearance),
    ("moving anchor and dynamic gate occlusion", MovingAnchor),
    ("grapple input suppression, timeout, cooldown and support-cycle uses", GrappleClock),
    ("inverted jump, support, one-way and slope crossing, and bounds", Inversion),
    ("inverted coyote and jump buffer", InvertedTiming),
    ("flip momentum policies, crouch clearance and normal drop priority", FlipClearance),
    ("combined grapple profile explicitly selects pull or swing", ModeSelection),
    ("moving solid underside support transports once", MovingCeiling),
    ("gravity zones apply priority, return and retain", Zones),
    ("surface crawl connected inside corners, cooldown and jump detach", Crawl),
    ("surface attachment rejects blocked and ineligible faces", BlockedCrawl),
    ("carry refuses exotic entry and keeps ordinary throw release", Carry),
    ("grapple combat, hit-stop, hazard detach and death restore", Combat)
  ];

  private static readonly Box Bounds = new(0, 0, 1000, 700);
  private static readonly Vector2 Size = new(40, 100);
  private static readonly Shape Floor = new("floor", new(0, 550, 1000, 50));
  private static readonly Shape Roof = new("roof", new(0, 140, 850, 30));
  private static readonly GrapplePoint Point = new("anchor", 280, 180);
  private static readonly TraversalRules Gate = new(true, true);

  private static void Aim() {
    Shape blocker = new("blocker", new(190, 375, 43, 60));
    var f = Create(new() { GrapplePull = true, GrappleTag = "amber" }, [Floor, blocker], new(100, 550),
      [new("blocked", 320, 280), new("too-far", 992, 5), new("a-wrong-tag", 180, 340, Tag: "blue"),
       new("b-visible", 152, 376, Tag: "amber"), new("c-tie", 152, 376), new("wrong-aim", 200, 505)]);
    f.Tick(Actions.Up | Actions.Right, Actions.Grapple);
    Check(f.Exotic.Anchor?.Id == "b-visible" && f.Exotic.Occluded?.Id == "blocked",
      "The best occluded point must yield to the visible point; exact ties use ordinal IDs.");
    Check(f.Exotic.BlocksPhysical, "An attachment must block physical grab.");
    var none = Create(new() { GrapplePull = true, GrappleRange = 140 }, [Floor, blocker], new(100, 550),
      [new("far", 470, 200), new("behind", 20, 500)]);
    none.Tick(Actions.Right, Actions.Grapple);
    Check(none.Exotic.Anchor is null && none.Exotic.GrappleUsed == 0, "A rejected target spent a use.");
  }

  private static void BlockedCrawl() {
    Shape wall = new("wall", new(522, 170, 20, 380));
    Shape barrier = new("barrier", new(514, 335, 1, 70), Traversable: false);
    var f = Create(new() { SurfaceCrawl = true, SurfaceReach = 40 }, [Floor, wall, barrier], new(490, 420));
    f.Tick(Actions.None, Actions.Traversal);
    Check(f.Exotic.Face is null && f.Exotic.SurfacesUsed == 0, "Crawl attached through an ineligible solid.");
    var edge = Create(new() { SurfaceCrawl = true, SurfaceReach = 20 },
      [Floor, new("short", new(510, 310, 20, 140))], new(490, 420));
    edge.Tick(Actions.None, Actions.Traversal);
    for (int i = 0; i < 30 && edge.Exotic.Face is not null; i++) edge.Tick(Actions.Up);
    Check(edge.Exotic.Face is null && edge.Exotic.SurfacesUsed == 1 && !edge.Motor.Grounded,
      "An isolated ledge should release without grounded recharge.");
  }

  private static void Carry() {
    var props = new PhysicalDefinition(new(true, true, Player: new(Strength: 5, Range: 50)), null,
      new Dictionary<string, PhysicalSpec> { ["crate"] = new("crate", 30, 36, Rules: new(Lift: true, Mass: 1)) },
      [new("crate", "crate", 153, 550)], false);
    var f = Create(new() { GrapplePull = true, GravityFlip = true, SurfaceCrawl = true }, [Floor], new(100, 550),
      [Point], physical: props);
    f.Tick(Actions.Right, Actions.Grab);
    Check(f.Scene.Physical?.Carried is not null, "Fixture failed to lift.");
    f.Tick(Actions.Up, Actions.Grapple | Actions.GravityFlip | Actions.Traversal);
    Check(f.Exotic.Anchor is null && f.Motor.GravitySign == 1 && f.Scene.Physical!.Carried is not null,
      "Exotic entry altered carry ownership or orientation.");
    f.Tick(Actions.Right, Actions.Grab);
    var target = f.Scene.Physical!.Targets.Single();
    Check(f.Scene.Physical.Carried is null && target.Motor.Velocity.X > 0, "Normal throw failed after refused entry.");
  }

  private static void Combat() {
    Vector2 entry = new(160, 550);
    var trap = new EnvironmentSpec("trap", "trap", Warning: 11, Active: 5, Recovery: 90, Damage: 1,
      Teams: ["player"], KnockX: 120, KnockY: 160);
    var environment = new EnvironmentDefinition(new(true, true), null,
      new Dictionary<string, EnvironmentSpec> { ["trap"] = trap },
      [new("trap", "trap", new(180, 175, 230, 365))], Bounds);
    var definition = new TraversalDefinition(Gate, null, [], Bounds, [new("anchor", 250, 140)]);
    var scene = new SceneInstance(new("test", Bounds, [Floor], entry, new([]), environment, traversal: definition));
    var catalog = new CombatCatalog([], new() {
      ["shot"] = new(Projectile: "bolt", Recovery: 0), ["melee"] = new(Volume: new(0, -100, 100, 100), HitStop: 4)
    }, new() { ["bolt"] = new(Aim: "eightWay") });
    var player = new CombatSpawn("player", entry, new(Team: "player", Width: 40, Height: 100,
      Shot: "shot", Melee: "melee", MuzzleX: 0, MuzzleY: -50),
      CombatRuleResolver.Actor(true, new(Hp: 3, Iframes: 0), null), new(), Traversal:
      TraversalSettings.Resolve(("profile", new() {
        GrapplePull = true, GrappleAttack = true, GravityFlip = true, GrappleNeutralUp = true
      })));
    var target = new CombatSpawn("target", new(234, 550), new(Art: "target", Width: 25, Height: 130),
      CombatRuleResolver.Actor(false, new(Hp: 7), null), new());
    var combat = scene.EnableCombat(catalog, CombatRuleResolver.Scene(new(Enabled: true), null), [target], player);
    void Tick(Actions held = Actions.None, Actions pressed = Actions.None) => combat.Tick(new(), held, pressed, () => Bounds);
    Tick(Actions.Up | Actions.Right, Actions.Grapple | Actions.Special);
    var motor = combat.Player.Motor;
    var state = motor.Locomotion!.Exotic;
    Check(state.Anchor is not null && combat.Projectiles.Count == 1, "Attached shot did not use shared combat.");
    Tick(Actions.Right, Actions.Primary);
    Check(combat.Freeze == 4, "Attached attack did not trigger shared hit-stop.");
    int duration = state.AttachedTicks;
    Vector2 feet = motor.Feet;
    for (int i = 0; i < 4; i++) Tick(Actions.Jump, Actions.Jump | Actions.Grapple);
    Check(state.AttachedTicks == duration && motor.Feet == feet && state.Anchor is not null,
      "Hit-stop advanced rope motion or applied an edge.");
    for (int i = 0; i < 35 && combat.Player.Hp == 3; i++) Tick(Actions.Right);
    Check(combat.Player.Hp < 3 && state.Anchor is null && motor.Velocity.Y < 0,
      "Hazard damage failed to detach or apply knockback.");
    Check(combat.SwitchPlayer(player), "Open-space profile replacement failed.");
    Check(combat.Player.Motor != motor && combat.Player.Motor.Locomotion!.Exotic.GrappleUsed == 0,
      "Profile change retained the old attachment or spent budget.");
    for (int i = 0; i < 20; i++) Tick(Actions.Left);
    Tick(Actions.None, Actions.GravityFlip);
    for (int i = 0; i < 95 && combat.Deaths == 0; i++) Tick(Actions.Left);
    Check(combat.Deaths == 1 && combat.Player.Motor.GravitySign == 1,
      "Upper boundary did not use ordinary death and restore default orientation.");
  }

  private static void Crawl() {
    Shape right = new("right-wall", new(490, 170, 34, 380));
    Shape left = new("left-wall", new(190, 170, 34, 380));
    Shape roof = new("crawl-roof", new(190, 135, 334, 35));
    var f = Create(new() { SurfaceCrawl = true, SurfaceCooldown = 8, SurfaceUses = 1 },
      [Floor, right, left, roof], new(459, 420));
    f.Tick(Actions.None, Actions.Traversal);
    Check(f.Exotic.Face == right && f.Motor.SupportNormal == -Vector2.UnitX && !f.Motor.Grounded,
      "Deliberate attach missed the wall.");
    for (int i = 0; i < 50 && f.Exotic.Face == right; i++) f.Tick(Actions.Up);
    Check(f.Exotic.Face == roof && f.Exotic.Corner is not null, "Wall-to-roof turn failed.");
    for (int i = 0; i < 60 && f.Exotic.Face == roof; i++) f.Tick(Actions.Left);
    Check(f.Exotic.Face == left && f.Motor.SupportNormal == Vector2.UnitX, "Roof-to-wall turn failed.");
    f.Tick(Actions.Down);
    f.Tick(Actions.Jump, Actions.Jump);
    Check(f.Exotic.Face is null && f.Exotic.SurfaceLock == 10 && f.Motor.Velocity.X == 560,
      "Crawl jump did not launch outward.");
    for (int i = 0; i < 10; i++) f.Tick(Actions.Traversal, Actions.Traversal);
    Check(f.Exotic.Face is null && f.Exotic.SurfacesUsed == 1, "Corner or jump replenished the use in air.");
  }

  private static Fixture Create(TraversalPatch patch, Shape[] geometry, Vector2 feet,
    GrapplePoint[]? points = null, GravityZone[]? zones = null,
    EnvironmentDefinition? environment = null, PhysicalDefinition? physical = null) {
    var definition = new TraversalDefinition(Gate, null, [], Bounds, points, zones);
    var scene = new SceneInstance(new("test", Bounds, geometry, feet, environment: environment, physical: physical, traversal: definition));
    return new(scene, scene.Spawn(Size, feet, definition.Resolve(true, patch)));
  }

  private static void Check(bool condition, string message) {
    if (!condition) throw new InvalidOperationException(message);
  }

  private static void FlipClearance() {
    Shape tunnel = new("tunnel", new(325, 400, 235, 68));
    var f = Create(new() { GravityFlip = true, CrouchHeight = 55 }, [Floor, tunnel], new(280, 550));
    for (int i = 0; i < 120 && f.Motor.Feet.X < 436; i++) f.Tick(Actions.Right | Actions.Down);
    Check(f.Motor.Feet.X >= 436 && f.Motor.IsCrouched, "Fixture should crouch beneath the roof.");
    f.Tick(Actions.None, Actions.GravityFlip);
    Check(f.Motor.IsCrouched && f.Motor.GravitySign == 1 && f.Exotic.FlipsUsed == 0,
      "Flip expanded a crouched actor into terrain.");
    for (int i = 0; i < 105 && f.Motor.Feet.X < 600; i++) f.Tick(Actions.Right | Actions.Down);
    f.Tick(Actions.None, Actions.GravityFlip);
    Check(!f.Motor.IsCrouched && f.Motor.GravitySign == -1, "Safe flip did not restore the standing collider.");

    var platform = new Shape("drop", new(0, 430, 600, 16), Surface.OneWay);
    var drop = Create(new() { GravityFlip = true }, [Floor, platform], new(150, 430));
    drop.Tick(Actions.Down | Actions.Jump, Actions.Jump | Actions.GravityFlip);
    Check(drop.Motor.GravitySign == 1 && drop.Motor.Feet.Y > 430,
      "Manual flip stole the ordinary one-way drop.");
    foreach (string policy in new[] { "preserve", "reflect", "clear" }) {
      var motion = Create(new() { GravityFlip = true, FlipVelocity = policy }, [], new(150, 380));
      for (int i = 0; i < 10; i++) motion.Tick();
      float prior = motion.Motor.Velocity.Y;
      motion.Tick(Actions.None, Actions.GravityFlip);
      float expected = (policy == "preserve" ? prior : policy == "reflect" ? -prior : 0) - 2200f / 60;
      Check(Math.Abs(motion.Motor.Velocity.Y - expected) < 0.002f, $"Incorrect {policy} momentum.");
    }
  }

  private static void GrappleClock() {
    var f = Create(new() { GrappleSwing = true, GrappleNeutralUp = true, GrappleTicks = 3,
      GrappleCooldown = 5, GrappleUses = 1, GrappleRecharge = false }, [Floor], new(250, 470), [Point]);
    ActionBuffer input = new();
    input.Sample(Actions.Grapple);
    input.SuppressHeld();
    var suppressed = input.ConsumeEdges();
    f.Tick(suppressed.Held, suppressed.Pressed);
    Check(f.Exotic.Anchor is null && f.Exotic.GrappleUsed == 0, "A suppressed grapple edge attached.");
    input.Sample(Actions.None);
    input.Sample(Actions.Grapple);
    var fresh = input.ConsumeEdges();
    f.Tick(fresh.Held, fresh.Pressed);
    Check(f.Exotic.Anchor == Point && f.Exotic.AttachedTicks == 1, "A fresh grapple did not start.");
    f.Tick();
    f.Tick();
    f.Tick();
    Check(f.Exotic.Anchor is null && f.Exotic.GrappleCooldown > 0, "Duration expired without initiating cooldown.");
    for (int i = 0; i < 80; i++) f.Tick();
    f.Tick(Actions.Up, Actions.Grapple);
    Check(f.Exotic.Anchor is null && f.Exotic.GrappleUsed == 1 && f.Exotic.GrappleCooldown == 0,
      "Lifetime-limited grapple recovered a use after landing.");
  }

  private static void Inversion() {
    Shape deck = new("deck", new(0, 315, 330, 14), Surface.OneWay);
    Shape slope = new("ramp", new(90, 215, 110, 110), Surface.RiseRight);
    var f = Create(new() { GravityFlip = true, AirJumps = 2, Slam = true, CrouchHeight = 60 },
      [Floor, Roof, deck, slope], new(120, 550));
    Box before = f.Motor.Collider;
    f.Tick(Actions.Jump, Actions.GravityFlip | Actions.Jump);
    Check(f.Motor.GravitySign == -1 && f.Motor.Collider.Height == before.Height &&
      Math.Abs(f.Motor.Feet.Y - before.Bottom) < 1 && f.Motor.Velocity.Y < 0, "Flip moved the actor or used a pending jump.");
    f.Tick(Actions.None, Actions.GravityFlip);
    Check(f.Motor.GravitySign == -1, "A second flip evaded cooldown/use limit.");
    for (int i = 0; i < 60 && !f.Motor.Grounded; i++) f.Tick();
    Check(f.Motor.Support == Roof && f.Motor.Collider.Y == Roof.Bounds.Bottom && f.Motor.SupportNormal == Vector2.UnitY,
      "Ceiling must supply upward-gravity support, while one-ways and slopes are pass-through.");
    f.Tick(Actions.Down | Actions.Jump, Actions.Jump | Actions.Traversal);
    Check(!f.Motor.Grounded && f.Motor.Velocity.Y > 700 && f.Motor.Locomotion!.Jumps == 2,
      "Inverted Jump should move away from the roof without engaging downward slam.");
    f.Tick();
    Check(f.Motor.Velocity.Y <= 340, "Inverted release did not cut held jump speed.");
    var pit = Create(new() { GravityFlip = true, GravityStartsUp = true }, [Floor], new(960, 550));
    for (int i = 0; i < 90 && !pit.Motor.Beyond(Bounds); i++) pit.Tick();
    Check(pit.Motor.Beyond(Bounds), "Open upper boundary never produced a pit condition.");
  }

  private static void InvertedTiming() {
    Shape lip = new("lip", new(0, 140, 125, 30));
    var f = Create(new() { GravityFlip = true, GravityStartsUp = true }, [Floor, lip], new(115, 270));
    for (int i = 0; i < 20 && f.Motor.Grounded; i++) f.Tick(Actions.Right | Actions.Run);
    Check(!f.Motor.Grounded, "Fixture did not clear the inverted lip.");
    f.Tick(Actions.Jump, Actions.Jump);
    Check(f.Motor.Velocity.Y > 700, "Inverted coyote jump was lost.");
    var buffered = Create(new() { GravityFlip = true, GravityStartsUp = true }, [Floor, Roof], new(115, 271));
    buffered.Tick(Actions.Jump, Actions.Jump);
    for (int i = 0; i < 3; i++) buffered.Tick(Actions.Jump);
    Check(buffered.Motor.Velocity.Y > 700, "Buffered inverted jump was not consumed on landing.");
  }

  private static void ModeSelection() {
    var patch = new TraversalPatch { GrapplePull = true, GrappleSwing = true, GrappleNeutralUp = true };
    GrapplePoint pull = new("pull", 290, 210, Mode: "pull");
    GrapplePoint swing = new("swing", 270, 230, Mode: "swing");
    var f = Create(patch, [Floor], new(250, 550), [pull, swing]);
    f.Tick(Actions.Grapple, Actions.Grapple);
    Check(f.Exotic.Anchor == swing && f.Exotic.Swinging, "Dual profile requires a modifier to select pull.");
    var g = Create(patch, [Floor], new(250, 550), [pull, swing]);
    g.Tick(Actions.Grapple | Actions.Run, Actions.Grapple);
    Check(g.Exotic.Anchor == pull && !g.Exotic.Swinging, "Run + Grapple did not select pull.");
  }

  private static void MovingAnchor() {
    var environment = new EnvironmentDefinition(new(true, true), null,
      new Dictionary<string, EnvironmentSpec> {
        ["deck"] = new("platform", "deck", Speed: 180),
        ["switch"] = new("switch", "switch", Mode: "toggle"),
        ["gate"] = new("gate", "gate")
      },
      [new("deck", "deck", new(302, 180, 92, 22), [new(302, 180), new(500, 180)]),
       new("switch", "switch", new(200, 240, 140, 294), Signal: "gate"),
       new("gate", "gate", new(306, 242, 12, 150), Signal: "gate")], Bounds);
    GrapplePoint moving = new("moving", 45, 36, "deck");
    var f = Create(new() { GrappleSwing = true, GrappleNeutralUp = true, RopeGravity = 0 }, [Floor], new(280, 455),
      [moving], environment: environment);
    f.Tick(Actions.Up | Actions.Right, Actions.Grapple | Actions.Interact);
    Check(f.Exotic.Anchor is null, "Closed gate should occlude platform anchor.");
    f.Tick(Actions.Up, Actions.Grapple);
    Check(f.Exotic.Anchor == moving, "Opened gate did not reveal moving anchor.");
    f.Tick();
    var deck = f.Scene.Environment!.Objects.Single(o => o.Definition.Placement.Id == "deck");
    Check(f.Exotic.AnchorPosition == new Vector2(deck.Area.X + 45, deck.Area.Y + 36) &&
      f.Exotic.AnchorDelta == deck.Displacement && deck.Displacement.X == 3,
      "Rope did not use the platform's accepted displacement.");
    f.Tick(Actions.None, Actions.Interact);
    f.Tick();
    Check(f.Exotic.Anchor is null, "Gate closing did not detach an occluded rope.");
  }

  private static void MovingCeiling() {
    var environment = new EnvironmentDefinition(new EnvironmentRulesPatch(true, true), null,
      new Dictionary<string, EnvironmentSpec> { ["deck"] = new("platform", "deck", Speed: 120) },
      [new("deck", "deck", new(45, 210, 240, 25), [new(45, 210), new(300, 210)])], Bounds);
    var f = Create(new() { GravityFlip = true, GravityStartsUp = true }, [Floor], new(150, 335), environment: environment);
    f.Tick();
    Check(f.Motor.Support?.Id == "deck" && f.Motor.Feet == new Vector2(152, 335),
      "Inverted rider did not follow moving roof exactly once.");
    f.Tick(Actions.Jump, Actions.Jump);
    Check(!f.Motor.Grounded && f.Motor.Velocity.Y > 0, "Ceiling transport held on after jumping.");
  }


  private static void Pull() {
    var f = Create(new() { GrapplePull = true, PullStop = 60 }, [Floor], new(100, 550), [Point]);
    f.Tick(Actions.Up | Actions.Right, Actions.Grapple);
    for (int i = 0; i < 100 && f.Exotic.Anchor is not null; i++) f.Tick();
    Check(f.Exotic.Anchor is null && Math.Abs(Vector2.Distance(Point.Position, f.Motor.Center) - 60) < 0.02,
      "Retracting pull should stop at the configured stand-off distance.");

    var wall = new Shape("thin-post", new(175, 367, 1, 80));
    var blocked = Create(new() { GrapplePull = true, PullSpeed = 2400, PullAcceleration = 24000 },
      [Floor, wall], new(100, 430), [new("point", 390, 247)]);
    blocked.Tick(Actions.Up | Actions.Right, Actions.Grapple);
    Check(blocked.Exotic.Anchor is not null, "Fixture should allow LOS while blocking the swept body.");
    for (int i = 0; i < 50 && blocked.Exotic.Anchor is not null; i++) {
      blocked.Tick();
      Check(!blocked.Motor.Collider.Overlaps(wall.Bounds), "A pull crossed a thin wall.");
    }
    Check(blocked.Exotic.Rejected == "Pull obstruction", "Body obstruction did not terminate the pull.");
  }

  private static void RopeClearance() {
    var post = new Shape("post", new(345, 360, 2, 180));
    var f = Create(new() { GrappleSwing = true, RopeMin = 50, RopeMax = 400, RopePump = 6000, RopeReelSpeed = 1200 },
      [Floor, post], new(250, 415), [Point]);
    f.Tick(Actions.Up, Actions.Grapple);
    for (int i = 0; i < 90 && f.Exotic.Anchor is not null; i++) {
      f.Tick(Actions.Right | (i > 8 ? Actions.Up : Actions.None));
      Check(!f.Motor.Collider.Overlaps(post.Bounds), "Rope correction bypassed a solid.");
    }
    Check(f.Exotic.Anchor is null || f.Exotic.Slack >= -0.01f, "Solver kept an unsatisfied rope.");
  }

  private static void Rules() {
    var settings = TraversalSettings.Resolve(("game", new() { GravityFlip = true, GrappleUses = 3 }),
      ("placement", new() { GravityFlip = false, GrappleUses = 0 }));
    Check(!settings.GravityFlip && settings.GrappleUses == 0 && settings.Sources.Contains("placement"),
      "Explicit false and zero must survive typed precedence.");
    Reject(() => TraversalSettings.Resolve(("game", new() { RopeGravity = float.NaN }), ("placement", new() { RopeGravity = 1 })));
    Reject(() => TraversalSettings.Resolve(("game", new() { RopeInitial = 60 })));
    Reject(() => TraversalSettings.Resolve(("game", new() { FlipVelocity = "toggle" })));
    Reject(() => new TraversalDefinition(null, null, [], Bounds, [Point]));
    Reject(() => new SceneDefinition("test", Bounds, [Floor], new(160, 550),
      traversal: new(Gate, null, [], Bounds, [new("unresolved", 6, 10, "missing")])));
    var disabled = new TraversalDefinition(Gate, new(Enabled: false), [], Bounds, [Point]);
    Check(disabled.Resolve(true, new() { GravityFlip = true }) is null, "Disabled traversal returned active settings.");
    var disabledScene = new SceneInstance(new("disabled", Bounds, [Floor], new(150, 550), traversal: disabled));
    var supplied = TraversalSettings.Resolve(("actor", new() { GravityFlip = true, GravityStartsUp = true }));
    var motor = new Motor(new(150, 550), Size, supplied);
    motor.Tick(disabledScene, new(), Actions.None, Actions.GravityFlip);
    Check(motor.GravitySign == 1 && motor.Grounded, "A direct motor bypassed the scene activation gate.");
  }

  private static void Reject(Action operation) {
    try { operation(); }
    catch (InvalidDataException) { return; }
    throw new InvalidOperationException("Expected an invalid traversal definition.");
  }

  private static void Swing() {
    var f = Create(new() { GrappleSwing = true, RopeMin = 100, RopeMax = 300, RopeInitial = 225,
      RopeGravity = 0.18f, RopePump = 1480, RopeReelSpeed = 240 }, [], new(350, 420), [Point]);
    f.Tick(Actions.Up | Actions.Left, Actions.Grapple);
    for (int i = 0; i < 480; i++) {
      Actions reel = i < 50 ? Actions.Down : i < 130 ? Actions.Up : Actions.None;
      f.Tick(reel | (i % 180 < 90 ? Actions.Right : Actions.Left));
      Check(f.Exotic.Anchor == Point && f.Exotic.Slack >= -0.004f &&
        float.IsFinite(f.Motor.Velocity.LengthSquared()), "Rope constraint diverged.");
      if (i == 49) Check(f.Exotic.RopeLength == 300, "Reel out exceeded limit.");
      if (i == 129) Check(f.Exotic.RopeLength == 100, "Reel in exceeded limit.");
    }
    Vector2 velocity = f.Motor.Velocity;
    Check(velocity.Length() > 10, "Pump should produce meaningful momentum.");
    f.Tick(Actions.Jump, Actions.Jump);
    Check(f.Exotic.Anchor is null && f.Motor.Velocity == velocity, "Releasing replaced tangential momentum.");
  }

  private static void Zones() {
    var f = Create(new() { GravityZones = true }, [Floor, Roof], new(100, 550), zones: [
      new("low", new(240, 150, 220, 400), false),
      new("high", new(160, 150, 220, 400), true, Priority: 4),
      new("retain", new(610, 150, 110, 400), true, ReturnOnExit: false)
    ]);
    for (int i = 0; i < 70 && f.Motor.Feet.X < 310; i++) f.Tick(Actions.Right);
    Check(f.Exotic.Zone?.Id == "high" && f.Motor.GravitySign == -1, "Zone priority incorrectly changed gravity.");
    for (int i = 0; i < 90 && f.Motor.Feet.X < 500; i++) f.Tick(Actions.Right);
    Check(f.Exotic.Zone is null && f.Motor.GravitySign == 1, "Leaving a returning zone retained reversed gravity.");
    for (int i = 0; i < 100 && f.Motor.Feet.X < 775; i++) f.Tick(Actions.Right);
    Check(f.Exotic.Zone is null && f.Motor.GravitySign == -1, "Retaining zone lost the assigned direction.");
  }

  private sealed record Fixture(SceneInstance Scene, Motor Motor) {
    public ExoticMotion Exotic => Motor.Locomotion!.Exotic;

    public void Tick(Actions held = Actions.None, Actions pressed = Actions.None) =>
      Scene.TickMovement(Motor, new(), held, pressed);
  }
}
