using KPlat.Engine;
using System.Numerics;

(string Name, Action Run)[] checks = [
  ("fixed step and render-frame input edges", FixedInput),
  ("pause/reset suppression", Suppress),
  ("tap vs held jump and air control", VariableJump),
  ("jump buffer and coyote boundaries", Timing),
  ("stable landing and wall/ceiling contacts", Solids),
  ("high-speed thin obstacles and corner", HighSpeed),
  ("one-way crossing, stacked support and drop", OneWay),
  ("both slopes, all flat seams, both travel directions", Slopes),
  ("ramp stops at an obstructing ceiling", SlopeCeiling),
  ("airborne uphill landings across both ramp faces", () => AirborneSlopes(uphill: true)),
  ("airborne downhill landings across both ramp faces", () => AirborneSlopes(uphill: false)),
  ("airborne slopes allow passage from below", SlopeUnderside),
  ("airborne slope landings check entry edges and ceilings", SlopeLandingClearance),
  ("camera dead zones, clamp and letterbox", Camera),
  ("rule precedence, explicit false/zero and scope isolation", Rules),
  ("invalid content and range diagnostics", Invalid),
  .. CombatChecks.All,
  .. EnvironmentChecks.All,
  .. PhysicalChecks.All,
  .. TraversalChecks.All,
  .. ExoticChecks.All,
  .. TiledChecks.All,
  .. TravelChecks.All,
  .. CharacterChecks.All,
  .. LoadoutChecks.All,
  .. VehicleChecks.All,
  .. PartyChecks.All,
  .. WorldChecks.All,
  .. RpgChecks.All,
  .. SaveChecks.All,
  .. AdventureSaveChecks.All,
  .. DialogueChecks.All,
  .. AdventureChecks.All,
  .. EventChecks.All,
  .. WorkbenchChecks.All
];
int failed = 0;
foreach (var test in checks) {
  try {
    test.Run();
    Console.WriteLine($"PASS {test.Name}");
  } catch (Exception error) {
    failed++;
    Console.Error.WriteLine($"FAIL {test.Name}: {error}");
  }
}
Console.WriteLine($"{checks.Length - failed}/{checks.Length} checks passed.");
return failed == 0 ? 0 : 1;

static void Camera() {
  TrackingCamera camera = new();
  Box bounds = new(0, 0, 4000, 3000);
  camera.Update(bounds, new(10, 20), 0, new(), true);
  Equal(camera.Center, new Vector2(960, 540));
  camera.Update(bounds, new(3990, 2980), 300, new(), true);
  Equal(camera.Center, new Vector2(3040, 2460));
  camera.Update(bounds, camera.Center - new Vector2(100, 50), 0, new());
  Equal(camera.Center, new Vector2(3040, 2460));
  camera.Update(bounds, new(1800, 1700), 0, new());
  Equal(camera.Center, new Vector2(2020, 1830));
  camera.Update(new(64, 128, 100, 200), Vector2.Zero, 0, new(2), true);
  Equal(camera.Center, new Vector2(114, 228));
  Equal(TrackingCamera.Letterbox(1000, 1000), new Box(0, 218.75f, 1000, 562.5f));
}

static void Equal<T>(T actual, T expected) {
  if (!EqualityComparer<T>.Default.Equals(actual, expected))
    throw new Exception($"Expected {expected}, got {actual}.");
}

static void Expect(bool condition, string message) {
  if (!condition) throw new Exception(message);
}

static void FixedInput() {
  FixedStep step = new();
  ActionBuffer input = new();
  int jumps = 0;
  int held = 0;
  void Tick() {
    var state = input.Consume();
    if (state.Pressed.HasFlag(Actions.Jump)) jumps++;
    if (state.Held.HasFlag(Actions.Jump)) held++;
  }
  input.Sample(Actions.Jump);
  Equal(step.Advance(0.004, Tick), 0);
  input.Sample(Actions.None);
  Equal(step.Advance(0.046, Tick), 3);
  Equal(jumps, 1);
  Equal(held, 0);
  input.Sample(Actions.None, Actions.Jump);
  Equal(step.Advance(FixedStep.Seconds, Tick), 1);
  Equal(jumps, 2);
  Equal(step.Advance(12, Tick), 15);
}

static Shape Floor(float x = -1000, float width = 3000, float y = 400) => new("floor", new(x, y, width, 5));

static void HighSpeed() {
  Tuning fast = new(Acceleration: 24000, WalkSpeed: 2400, RunSpeed: 2400,
    Gravity: 16000, JumpSpeed: 2400, FallSpeed: 2400, AirControl: 1);
  Shape floor = Floor();
  var world = World(floor, new("wall", new(280, -200, 1, 600)), new("roof", new(-100, 225, 1000, 1)));
  var a = new Motor(new(0, 400), new(40, 80));
  a.Tick(world, fast, 0, 0);
  bool hitRoof = false;
  bool hitWall = false;
  for (int i = 0; i < 30; i++) {
    a.Tick(world, fast, Actions.Right | Actions.Jump, i == 0 ? Actions.Jump : 0);
    hitRoof |= a.CeilingNormal != Vector2.Zero;
    hitWall |= a.WallNormal != Vector2.Zero;
    Expect(a.Collider.Right <= 280 && a.Collider.Y >= 226 && a.Feet.Y <= 400, "Thin obstacle penetrated.");
  }
  Expect(hitWall && hitRoof && a.Grounded, "Expected all corner contacts.");
  var falling = new Motor(new(0, -500), new(40, 80));
  Repeat(falling, World(floor), fast, 60);
  Equal(falling.Feet.Y, 400f);
}

static void Invalid() {
  string file = Path.GetTempFileName();
  try {
    foreach (string json in new[] { "{", "{\"showHud\":null}", "{\"unknown\":1}",
      "{\"showHud\":0}", "{\"showHud\":true,\"showHud\":false}" }) {
      File.WriteAllText(file, json);
      Reject(() => ContentJson.Read<SceneRules>(file), file);
    }
    File.WriteAllText(file, """{"showHud":false,"movement":{"coyote":0}}""");
    var parsed = ContentJson.Read<SceneRules>(file);
    Equal(parsed.ShowHud, false);
    Equal(parsed.Movement?.Coyote, 0f);
  } finally {
    File.Delete(file);
  }
  Reject(() => RuleResolver.Resolve(new(Movement: new(Gravity: -1)), new(), new(Gravity: 500), new()), "game.gravity");
  Reject(() => RuleResolver.Resolve(new(), new(), new(), new(RunSpeed: 1)), "runSpeed");
  Reject(() => RuleResolver.Resolve(new(), new(Camera: new(Zoom: 0)), new(), new()), "scene.zoom");
}

static void OneWay() {
  var world = World(Floor(), new("upper", new(-100, 245, 200, 16), Surface.OneWay),
    new("lower", new(-100, 330, 200, 16), Surface.OneWay));
  Motor a = new(new(0, 400), new(40, 80));
  Tuning t = new();
  a.Tick(world, t, 0, 0);
  a.Tick(world, t, Actions.Jump, Actions.Jump);
  Repeat(a, world, t, 75, Actions.Jump);
  Equal(a.Support?.Id, "upper");
  a.Tick(world, t, Actions.Down | Actions.Jump, Actions.Jump);
  Repeat(a, world, t, 35);
  Equal(a.Support?.Id, "lower");
  var below = new Motor(new(0, 280), new(40, 80));
  Repeat(below, world, t, 30);
  Equal(below.Support?.Id, "lower");
}

static void Reject(Action action, string diagnostic) {
  try {
    action();
    throw new Exception("Expected validation error.");
  } catch (InvalidDataException error) {
    Expect(error.Message.Contains(diagnostic, StringComparison.Ordinal), error.Message);
  }
}

static void Repeat(Motor a, SceneInstance world, Tuning tuning, int ticks, Actions held = 0) {
  for (int i = 0; i < ticks; i++) a.Tick(world, tuning, held, 0);
}

static void Rules() {
  SceneRules game = new(true, new(Zoom: 1.25f), new(Gravity: 2000, Coyote: 0.1f));
  SceneRules scene = new(false, new(DeadX: 0), new(Gravity: 1900, Buffer: 0));
  TuningPatch archetype = new(Gravity: 1800, Coyote: 0);
  var result = RuleResolver.Resolve(game, scene, archetype, new(Gravity: 1700));
  Equal(result.ShowHud, false);
  Equal(result.Camera.Zoom, 1.25f);
  Equal(result.Camera.DeadX, 0f);
  Equal(result.Movement.Gravity, 1700f);
  Equal(result.Movement.Buffer, 0f);
  Equal(result.Movement.Coyote, 0f);
  Equal(result.Sources["gravity"], "placement");
  Equal(result.Sources["coyote"], "archetype");
  Equal(result.Sources["buffer"], "scene");
  Equal(result.Sources["zoom"], "game");
  Equal(RuleResolver.Resolve(game, scene, archetype, new()).Movement.Gravity, 1800f);
  Equal(RuleResolver.Resolve(game, scene, new(), new()).Movement.Gravity, 1900f);
  var other = RuleResolver.Resolve(game, new(), new(), new());
  Equal(other.Movement.Gravity, 2000f);
  Equal(other.ShowHud, true);
  Equal(RuleResolver.Resolve(game, scene, archetype, new(), new(Gravity: 1900)).Sources["gravity"], "session");
}

static void Slopes() {
  Shape[] shapes = [
    Floor(-200, 264),
    new("rise", new(64, 272, 128, 128), Surface.RiseRight),
    new("top", new(192, 272, 128, 128)),
    new("fall", new(320, 272, 128, 128), Surface.RiseLeft),
    new("end", new(448, 400, 400, 64))
  ];
  var world = World(shapes);
  foreach (int direction in new[] { 1, -1 }) {
    Motor a = new(new(direction > 0 ? 0 : 520, 400), new(44, 104));
    Tuning t = new();
    Actions input = direction > 0 ? Actions.Right : Actions.Left;
    HashSet<string> supports = [];
    for (int i = 0; i < 108; i++) {
      a.Tick(world, t, input, 0);
      Expect(a.Grounded && a.Velocity.Y == 0, $"Unexpected flight at {a.Feet}.");
      supports.Add(a.Support!.Id);
      if (a.Support.IsSlope) Equal(a.Feet.Y, a.Support.Floor(a.Feet.X));
    }
    Expect(supports.SetEquals(shapes.Select(shape => shape.Id)), "Missing ramp transition.");
  }
}

static void AirborneSlopes(bool uphill) {
  const float dt = (float)FixedStep.Seconds;
  List<string> missed = [];
  var course = KPlat.Sandbox.Course.Build("course");
  foreach (var ramp in course.Geometry.Where(shape => shape.IsSlope)) {
    var world = new SceneInstance(new("test", course.Bounds, [ramp], course.Entry));
    int ascent = ramp.Surface == Surface.RiseRight ? 1 : -1;
    int direction = uphill ? ascent : -ascent;
    foreach (float speed in new[] { 360f, 650f, 720f })
      foreach (float offset in new[] { 24f, 56f, 88f })
        foreach (float descent in new[] { 120f, 480f, 780f, 900f }) {
          float x = ramp.Bounds.X + offset;
          float dx = direction * speed * dt;
          float dy = descent * dt;
          // With the horizontal substep alone, the uphill foot passes below the new surface.
          // Downhill landings need enough descent to catch the receding surface.
          if (!uphill && dy <= Math.Abs(dx)) continue;
          float gap = uphill ? 0.25f : (dy - Math.Abs(dx)) / 2;
          Vector2 start = new(x, ramp.Floor(x) - gap);
          if (uphill) Expect(start.Y > ramp.Floor(x + dx), "Fixture must cross horizontally.");
          Motor actor = new(start, new(44, 104)) { Velocity = new(direction * speed, descent) };
          world.Move(actor, dt);
          if (actor.Support != ramp || actor.Velocity.Y != 0 || actor.Feet.Y != ramp.Floor(actor.Feet.X) ||
              Math.Abs(actor.Feet.X - (x + dx)) > 0.001f)
            missed.Add($"{ramp.Surface} at {offset} with velocity ({direction * speed}, {descent})");
        }
  }
  Expect(missed.Count == 0, $"{missed.Count} missed landings. First: {missed.FirstOrDefault()}.");
}

static void SlopeLandingClearance() {
  const float dt = (float)FixedStep.Seconds;
  var course = KPlat.Sandbox.Course.Build("course");
  foreach (var ramp in course.Geometry.Where(shape => shape.IsSlope)) {
    int uphill = ramp.Surface == Surface.RiseRight ? 1 : -1;
    float highEdge = uphill > 0 ? ramp.Bounds.Right : ramp.Bounds.X;
    var world = new SceneInstance(new("test", course.Bounds, [ramp], course.Entry));
    foreach (float gap in new[] { 0.5f, 2f }) {
      Motor actor = new(new(highEdge + uphill, ramp.Floor(highEdge) - gap), new(44, 104)) {
        Velocity = new(-uphill * 360, 540)
      };
      world.Move(actor, dt);
      Equal(actor.Grounded, gap == 2f);
      if (actor.Grounded) Equal(actor.Feet.Y, ramp.Floor(actor.Feet.X));
      else Expect(actor.Feet.Y > ramp.Floor(actor.Feet.X), "Entering the ramp from below its edge must pass through.");
    }

    float x = ramp.Bounds.X + 64;
    float startY = ramp.Floor(x) - 0.25f;
    var roof = new Shape("roof", new(x - 64, startY - 114.5f, 128, 10));
    var obstructed = new SceneInstance(new("test", course.Bounds, [ramp, roof], course.Entry));
    Motor rising = new(new(x, startY), new(44, 104)) { Velocity = new(uphill * 650, 120) };
    obstructed.Move(rising, dt);
    Expect(rising.Grounded && rising.Feet.X == x && !rising.Collider.Overlaps(roof.Bounds),
      "An uphill landing must stop horizontal movement when the ramp would lift the body into a roof.");
  }
}

static void SlopeUnderside() {
  var course = KPlat.Sandbox.Course.Build("course");
  foreach (var ramp in course.Geometry.Where(shape => shape.IsSlope)) {
    var world = new SceneInstance(new("test", course.Bounds, [ramp], course.Entry));
    float x = ramp.Bounds.X + 64;
    Motor rising = new(new(x, ramp.Floor(x) + 2), new(44, 104)) { Velocity = new(0, -300) };
    world.Move(rising, (float)FixedStep.Seconds);
    Expect(!rising.Grounded && rising.Feet.Y < ramp.Floor(x) && rising.Velocity.Y == -300,
      "Upward movement must pass through the ramp.");
    int uphill = ramp.Surface == Surface.RiseRight ? 1 : -1;
    Motor falling = new(new(x, ramp.Floor(x) + 0.25f), new(44, 104)) { Velocity = new(uphill * 650, 120) };
    world.Move(falling, (float)FixedStep.Seconds);
    Expect(!falling.Grounded && falling.Feet.Y > ramp.Floor(falling.Feet.X) && falling.Velocity.Y == 120,
      "A foot that starts below the ramp must not land on it.");
  }
}

static void SlopeCeiling() {
  var world = World(Floor(-100, 164),
    new("ramp", new(64, 272, 128, 128), Surface.RiseRight),
    new("roof", new(32, 218, 300, 10)));
  Motor a = new(new(0, 400), new(44, 104));
  Repeat(a, world, new(), 90, Actions.Right);
  Expect(a.Grounded && a.WallNormal.X < 0, "Expected the uphill move to stop.");
  Expect(a.Collider.Y >= 228 && a.Feet.X > 64, "Unexpected ceiling penetration or ramp entry.");
}

static void Solids() {
  var world = World(Floor(), new("wall", new(100, 100, 16, 300)), new("ceiling", new(-100, 260, 200, 8)));
  var a = new Motor(new(0, 350), new(40, 80));
  Tuning t = new();
  Repeat(a, world, t, 120);
  Equal(a.Feet.Y, 400f);
  Equal(a.Support?.Id, "floor");
  Repeat(a, world, t, 60, Actions.Right);
  Equal(a.Feet.X, 80f);
  a.Tick(world, t, Actions.Jump | Actions.Right, Actions.Jump);
  bool ceiling = false;
  for (int i = 0; i < 60; i++) {
    a.Tick(world, t, Actions.Jump | Actions.Right, 0);
    ceiling |= a.CeilingNormal.Y > 0;
  }
  Expect(ceiling && a.Grounded, "Expected ceiling contact followed by stable landing without auto-jump.");
}

static void Suppress() {
  ActionBuffer buffer = new();
  buffer.Sample(Actions.Jump | Actions.Right);
  buffer.SuppressHeld();
  buffer.Sample(Actions.Jump | Actions.Right, Actions.Jump);
  Equal(buffer.Consume(), (Actions.None, Actions.None));
  buffer.Sample(Actions.None);
  buffer.Sample(Actions.Jump);
  Equal(buffer.Consume(), (Actions.Jump, Actions.Jump));
}

static void Timing() {
  Tuning t = new(Coyote: 3 / 60f, Buffer: 3 / 60f);
  var gap = World(Floor(-100, 100));
  foreach (int delay in new[] { 2, 3 }) {
    Motor a = new(new(0, 400), new(4, 80));
    a.Tick(gap, t, 0, 0);
    while (a.Grounded) a.Tick(gap, t, Actions.Right, 0);
    Repeat(a, gap, t, delay, Actions.Right);
    a.Tick(gap, t, Actions.Jump | Actions.Right, Actions.Jump);
    Equal(a.Velocity.Y < 0, delay == 2);
  }
  var floor = World(Floor());
  foreach (int delay in new[] { 2, 3 }) {
    // At 600 units/s, these starts land two or three ticks after the press.
    Motor a = new(new(0, delay == 2 ? 371 : 361), new(40, 80));
    Tuning buffered = t with { Gravity = 16000, FallSpeed = 600 };
    a.Tick(floor, buffered, 0, 0);
    a.Tick(floor, buffered, Actions.Jump, Actions.Jump);
    Repeat(a, floor, buffered, delay + 1, Actions.Jump);
    Equal(a.Velocity.Y < 0, delay == 2);
  }
  var immediate = new Motor(new(0, 400), new(40, 80));
  immediate.Tick(floor, t, 0, 0);
  immediate.Tick(floor, t with { Buffer = 0 }, Actions.Jump, Actions.Jump);
  Expect(immediate.Velocity.Y < 0, "Zero buffer should still allow a fresh grounded jump.");
}

static void VariableJump() {
  var world = World(Floor());
  Tuning t = new();
  float Peak(Actions hold) {
    Motor a = new(new(0, 400), new(40, 80));
    a.Tick(world, t, 0, 0);
    a.Tick(world, t, hold, Actions.Jump);
    float peak = a.Feet.Y;
    for (int i = 0; i < 70; i++) {
      a.Tick(world, t, hold, 0);
      peak = Math.Min(peak, a.Feet.Y);
    }
    return peak;
  }
  Expect(Peak(Actions.Jump) + 100 < Peak(0), "Held jump should travel substantially higher.");
  Motor noAir = new(new(0, 0), new(40, 80));
  Repeat(noAir, world, t with { AirControl = 0 }, 10, Actions.Right);
  Equal(noAir.Feet.X, 0f);
  Repeat(noAir, world, t, 10, Actions.Right);
  Expect(noAir.Feet.X > 0, "Expected air control.");
}

static SceneInstance World(params Shape[] shapes) => new(new("test", new(-2000, -2000, 4000, 4000), shapes, Vector2.Zero));
