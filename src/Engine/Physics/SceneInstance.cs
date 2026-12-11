using System.Numerics;

namespace KPlat.Engine;

public sealed partial class SceneInstance {
  public SceneDefinition Definition { get; }
  public EnvironmentScene? Environment { get; }
  public PhysicalScene? Physical { get; }
  public IEnumerable<Shape> Geometry => Physical is null ? Terrain : Terrain.Concat(Physical.Geometry());
  internal IEnumerable<Shape> Terrain => Environment is null ? Definition.Geometry :
    Definition.Geometry.Concat(Environment.Objects.Select(o => o.Collider).OfType<Shape>());
  public bool TravelEnabled { get; set; }
  internal Func<SceneInstance, WorldMarker, bool>? WorldInteraction { get; set; }
  public bool TravelInteract { get; internal set; }
  public string? ArrivalId { get; internal set; }
  public int ArrivalFacing { get; internal set; } = 1;
  public Vector2? Arrival { get; internal set; }
  public VehicleScene? Vehicles { get; }
  public CombatScene? Combat { get; private set; }

  public SceneInstance(SceneDefinition definition) {
    Definition = definition;
    if (definition.Physical is { Enabled: true } physical) Physical = new(this, physical);
    if (definition.Environment is { Enabled: true } environment) Environment = new(this, environment);
    if (definition.Vehicles is { } vehicles) Vehicles = new(this, vehicles);
  }

  private bool BlocksRise(Motor actor, Box body, float floor) =>
    GeometryFor(actor).Any(shape => shape.Surface == Surface.Solid &&
      shape.Bounds.OverlapsX(body.X, body.Right) &&
      shape.Bounds.Bottom <= body.Y && shape.Bounds.Bottom > floor - body.Height);

  internal bool CanStand(Motor actor) {
    Box body = actor.Collider;
    var extension = new Box(body.X, actor.Feet.Y - actor.Size.Y, body.Width, actor.Size.Y - body.Height);
    return extension.Y >= Definition.Bounds.Y &&
      !GeometryFor(actor).Any(s => s.Surface == Surface.Solid && s.Bounds.Overlaps(extension));
  }

  internal bool CanTransport(Motor actor, Vector2 delta, string platform, IReadOnlySet<string>? ignored = null) {
    Box start = actor.Collider;
    Box end = EnvironmentSweep.Offset(start, delta);
    Box bounds = Definition.Bounds;
    if (end.X < bounds.X || end.Right > bounds.Right || end.Y < bounds.Y) return false;
    if (Physical?.CanCarryTransport(actor, delta, ignored) == false) return false;
    foreach (Shape shape in GeometryFor(actor)) {
      if (shape.Id == platform || ignored?.Contains(shape.Id) == true) continue;
      if (shape.Surface == Surface.Solid && EnvironmentSweep.Time(start, delta, shape.Bounds) <= 1) return false;
      if (shape.IsSlope && (actor.GravitySign > 0 || delta.Y > 0 && start.Bottom <= shape.Floor(actor.Feet.X)) &&
          actor.Feet.X + delta.X >= shape.Bounds.X && actor.Feet.X + delta.X <= shape.Bounds.Right &&
          end.Bottom > shape.Floor(actor.Feet.X + delta.X) + 0.001f && end.Y < shape.Bounds.Bottom) return false;
      if (shape.Surface != Surface.OneWay || delta.Y <= 0 || actor.IgnoresPlatform(shape.Id)) continue;
      float time = (shape.Bounds.Y - start.Bottom) / delta.Y;
      if (time >= 0 && time < 1 && shape.Bounds.OverlapsX(start.X + delta.X * time, start.Right + delta.X * time))
        return false;
    }
    return true;
  }

  internal Actions CarryContext(Motor actor, Actions pressed) {
    if (!TravelEnabled || Physical?.Carrier != actor || !pressed.HasFlag(Actions.Context) ||
        pressed.HasFlag(Actions.Grab)) return pressed;
    bool exit = Definition.Markers?.Exits.Any(e => e.Activation == "interact" && e.Held != "reject" &&
      (e.Facing == 0 || e.Facing == actor.Facing) && e.Area.Overlaps(actor.Collider)) == true;
    bool marker = WorldInteraction is { } enabled && Definition.Markers?.Progression?.Any(m =>
      m.Activation == "interact" && m.Area.Overlaps(actor.Collider) && enabled(this, m)) == true;
    return exit || marker
      ? (pressed & ~Actions.Context) | Actions.Interact : pressed;
  }

  public void ConfigureArrival(Motor motor, int facing) {
    motor.Look(facing);
    motor.Locomotion?.Exotic.InitializeZone(motor, this);
  }

  private static bool Connected(Shape previous, Shape candidate) {
    if (ReferenceEquals(previous, candidate)) return previous.IsSlope;
    if (!previous.IsSlope && !candidate.IsSlope) return false;
    float edge = previous.Bounds.Right == candidate.Bounds.X ? candidate.Bounds.X : previous.Bounds.X;
    return (previous.Bounds.Right == candidate.Bounds.X || previous.Bounds.X == candidate.Bounds.Right) &&
      previous.Floor(edge) == candidate.Floor(edge);
  }

  internal OneWayDrop Drop(Shape support) {
    if (!Definition.Geometry.Contains(support)) return new(support);
    // Static coplanar tiles form a deck only where their intervals touch or overlap.
    var level = Definition.Geometry.Where(shape => shape.Surface == Surface.OneWay &&
      shape.Bounds.Y == support.Bounds.Y).OrderBy(shape => shape.Bounds.X);
    HashSet<string> deck = new(StringComparer.Ordinal);
    float left = float.PositiveInfinity, right = float.NegativeInfinity;
    foreach (var shape in level) {
      if (shape.Bounds.X > right) {
        if (deck.Contains(support.Id)) break;
        deck.Clear();
        left = shape.Bounds.X;
      }
      right = Math.Max(right, shape.Bounds.Right);
      deck.Add(shape.Id);
    }
    return new(support, deck, left, right);
  }

  public CombatScene EnableCombat(CombatCatalog catalog, CombatRules rules,
    IEnumerable<CombatSpawn> spawns, CombatSpawn player) {
    if (!rules.Enabled || Definition.Combat is null || Combat is not null)
      throw new InvalidOperationException("Combat requires an enabled course and a new scene instance.");
    Combat = new(this, catalog, rules, spawns, player);
    return Combat;
  }

  private IEnumerable<Shape> GeometryFor(Motor actor) =>
    Physical is null ? Terrain : Terrain.Concat(Physical.Geometry(actor));

  private static bool FloorTie(Shape candidate, Shape floor, float x, float dx, Shape? previous) {
    if (candidate.IsSlope != floor.IsSlope) return candidate.IsSlope;
    // At a seam the leading half-open interval owns the center foot.
    bool OwnsCenter(Shape shape) => dx < 0 ? x > shape.Bounds.X && x <= shape.Bounds.Right :
      x >= shape.Bounds.X && x < shape.Bounds.Right;
    bool candidateOwns = OwnsCenter(candidate), floorOwns = OwnsCenter(floor);
    return candidateOwns != floorOwns ? candidateOwns : candidate.Id == previous?.Id;
  }

  private static bool Joined(Shape slope, Shape flat, float edge) =>
    slope.IsSlope && flat.Surface == Surface.Solid &&
    (slope.Bounds.X == edge || slope.Bounds.Right == edge) && slope.Floor(edge) == flat.Bounds.Y;

  public Vector2? GrapplePosition(GrapplePoint point) {
    if (!point.Enabled) return null;
    if (point.Platform is null) return point.Position;
    var platform = Environment?.Objects.FirstOrDefault(o => o.Definition.Placement.Id == point.Platform);
    return platform?.Collider is null ? null : new Vector2(platform.Area.X, platform.Area.Y) + point.Position;
  }

  internal bool GrappleVisible(Motor motor, Vector2 from, Vector2 to) {
    Vector2 delta = to - from;
    return !GeometryFor(motor).Any(shape => shape.Surface == Surface.Solid &&
      ProjectileSweep.Time(from, delta, shape.Bounds, 0) < 0.99999f);
  }

  public void Move(Motor actor, float seconds, float belt = 0) => Move(actor, seconds, belt, true);

  private void Move(Motor actor, float seconds, float belt, bool physicalInput) {
    Vector2 motion = (actor.Velocity + new Vector2(belt, 0)) * seconds;
    physicalInput &= actor.Locomotion?.Exotic.BlocksPhysical != true;
    if (physicalInput) motion.X = Physical?.LimitX(actor, motion.X) ?? motion.X;
    int steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(Math.Abs(motion.X), Math.Abs(motion.Y)) / 4));
    actor.WallNormal = Vector2.Zero;
    actor.CeilingNormal = Vector2.Zero;
    for (int i = 0; i < steps; i++) {
      float dx = actor.WallNormal == Vector2.Zero ? motion.X / steps : 0;
      float dy = actor.CeilingNormal == Vector2.Zero ? motion.Y / steps : 0;
      Vector2 start = actor.Feet;
      if (Physical?.CanCarryTransport(actor, new(dx, 0), null) == false) {
        dx = 0;
        actor.Velocity = actor.Velocity with { X = 0 };
      }
      MoveHorizontal(actor, dx, seconds / steps, physicalInput);
      if (physicalInput) Physical?.Pull(actor, actor.Feet.X - start.X);
      Physical?.MoveAttachment(actor, new(actor.Feet.X - start.X, 0));
      if (Physical?.CanCarryTransport(actor, new(0, dy), null) == false) {
        dy = 0;
        actor.Velocity = actor.Velocity with { Y = 0 };
      }
      MoveVertical(actor, start.X, dy);
      Vector2 vertical = new(0, actor.Feet.Y - start.Y);
      if (Physical?.CanCarryTransport(actor, vertical, null) == false) {
        actor.Feet = actor.Feet with { Y = start.Y };
        actor.LoseSupport();
      }
      else Physical?.MoveAttachment(actor, vertical);
    }
  }

  internal void MoveTraversal(Motor actor, Vector2 velocity) {
    actor.Velocity = velocity;
    Move(actor, (float)FixedStep.Seconds, 0, false);
  }

  private void MoveHorizontal(Motor actor, float dx, float dt, bool physicalInput) {
    if (dx == 0) return;
    Vector2 feet = actor.Feet;
    Box body = actor.Collider;
    float x = feet.X + dx;
    Shape? obstruction = null;
    foreach (Shape shape in GeometryFor(actor)) {
      if (shape.Surface != Surface.Solid || !shape.Bounds.OverlapsY(body.Y, body.Bottom)) continue;
      float edge = dx > 0 ? shape.Bounds.X : shape.Bounds.Right;
      if (actor.Support is Shape support && Joined(support, shape, edge)) continue;
      float lead = dx > 0 ? body.Right : body.X;
      if ((edge - lead) * Math.Sign(dx) >= -0.001f && (edge - lead - dx) * dx < 0) {
        float limit = edge - MathF.CopySign(body.Width / 2, dx);
        if ((limit - x) * dx < 0) {
          x = limit;
          obstruction = shape;
        }
      }
    }
    if (physicalInput && obstruction is not null && Physical?.Push(actor, obstruction, feet.X + dx - x, dt) is float shift && shift != 0)
      x += shift - MathF.CopySign(0.001f, shift);
    actor.Feet = new(x, feet.Y);
    if (x != feet.X + dx) {
      actor.WallNormal = new(-MathF.Sign(dx), 0);
      actor.Velocity = actor.Velocity with { X = 0 };
    }
  }

  private void MoveVertical(Motor actor, float startX, float dy) {
    if (actor.GravitySign < 0) {
      MoveVerticalInverted(actor, dy);
      return;
    }
    Box body = actor.Collider;
    Vector2 feet = actor.Feet;
    Shape? previous = actor.Support;
    float dx = feet.X - startX;
    float target = feet.Y + dy;
    Shape? floor = null;
    if (dy >= 0) {
      Shape? ramp = null;
      foreach (Shape shape in GeometryFor(actor)) {
        if (shape.IsSlope && feet.X >= shape.Bounds.X && feet.X <= shape.Bounds.Right) {
          ramp = shape;
          break;
        }
      }

      foreach (Shape shape in GeometryFor(actor)) {
        Box bounds = shape.Bounds;
        if (actor.IgnoresPlatform(shape.Id)) continue;
        if (shape.IsSlope ? feet.X < bounds.X || feet.X > bounds.Right : !bounds.OverlapsX(body.X, body.Right))
          continue;
        float height = shape.Floor(feet.X);
        if (ramp is not null && !shape.IsSlope &&
            ((feet.X < bounds.X && Joined(ramp, shape, bounds.X)) ||
             (feet.X > bounds.Right && Joined(ramp, shape, bounds.Right))))
          continue;
        bool follow = previous is not null && Connected(previous, shape) &&
          Math.Abs(height - feet.Y) <= Math.Abs(dx) + 0.01f;
        bool crossed = target >= height && (shape.IsSlope
          ? SweepsSlopeTop(shape, startX, feet, dy)
          : feet.Y <= height + 0.001f);
        if (!follow && !crossed) continue;
        // Following or landing on an uphill ramp can lift the body into a separate ceiling.
        if ((follow || shape.IsSlope) && dx != 0 && height < feet.Y && BlocksRise(actor, body, height)) {
          actor.Feet = feet with { X = startX };
          Physical?.MoveAttachment(actor, new(-dx, 0));
          actor.WallNormal = new(-MathF.Sign(dx), 0);
          actor.Velocity = actor.Velocity with { X = 0 };
          MoveVertical(actor, startX, dy);
          return;
        }
        if (floor is null || height < floor.Floor(feet.X) ||
            height == floor.Floor(feet.X) && FloorTie(shape, floor, feet.X, dx, previous))
          floor = shape;
      }
      if (floor is not null) {
        target = floor.Floor(feet.X);
        actor.Velocity = actor.Velocity with { Y = 0 };
      }
    } else {
      Shape? ceiling = null;
      float rise = actor.Velocity.Y;
      foreach (Shape shape in GeometryFor(actor)) {
        if (shape.Surface != Surface.Solid || !shape.Bounds.OverlapsX(body.X, body.Right)) continue;
        float underside = shape.Bounds.Bottom;
        if (body.Y >= underside && target - body.Height < underside) {
          target = underside + body.Height;
          ceiling = shape;
          actor.CeilingNormal = Vector2.UnitY;
          actor.Velocity = actor.Velocity with { Y = 0 };
        }
      }
      if (ceiling is not null) Environment?.Head(actor, ceiling, rise);
    }
    actor.Support = floor;
    actor.Feet = new(feet.X, target);
    actor.ClearDrops(Environment);
  }

  private void MoveVerticalInverted(Motor actor, float dy) {
    Box body = actor.Collider;
    float target = actor.Feet.Y + dy;
    Shape? support = null;
    foreach (Shape shape in GeometryFor(actor)) {
      Box bounds = shape.Bounds;
      if (shape.IsSlope ? actor.Feet.X < bounds.X || actor.Feet.X > bounds.Right :
          !bounds.OverlapsX(body.X, body.Right)) continue;
      if (dy <= 0) {
        if (shape.Surface != Surface.Solid || body.Y < bounds.Bottom - 0.001f ||
            target - body.Height > bounds.Bottom) continue;
        target = bounds.Bottom + body.Height;
        support = Physical?.IsBody(shape.Id) == true ? null : shape;
      } else {
        float top = shape.Floor(actor.Feet.X);
        if (body.Bottom > top + 0.001f || target < top) continue;
        target = top;
        actor.CeilingNormal = shape.Normal;
      }
      actor.Velocity = actor.Velocity with { Y = 0 };
    }
    actor.Support = support;
    actor.Feet = actor.Feet with { Y = target };
  }

  public void BindCharacter(Motor motor, CharacterRun run, PhysicalSettings? physical = null, bool applyRewards = true) {
    run.Loadout?.BindRpg(run.Rpg);
    run.Loadout?.Configure(run.Form);
    motor.Character = run;
    run.Resources.Configure(run.Rpg);
    if (applyRewards) Combat?.RefreshRpg();
    motor.CharacterPhysical = physical;
  }

  internal bool CanChangeForm(Motor motor, Vector2 size, bool forced, out string reason, string? form = null) {
    reason = "Dismount before changing form.";
    bool controlled = Combat is null || Combat.Player.Motor == motor;
    if (controlled && Vehicles?.Occupied is { } vehicle) {
      if (forced || vehicle.Policy.AllowFormChange != true || !vehicle.Policy.Allows(motor.Character, form) ||
          Combat?.CanChangeForm == false) return false;
      var body = vehicle.Motor.Collider;
      reason = "Destination form does not fit the seat.";
      return size.X <= body.Width && vehicle.Seat.Y - size.Y >= body.Y &&
        SafeArrival(vehicle.Seat, size, exceptMotor: vehicle.Motor);
    }
    reason = "Put down the held object or finish the physical interaction.";
    if (Physical?.Carrier == motor || controlled && Physical?.Grip is not null ||
        Physical?.Targets.Any(t => t.SeparatingFrom == motor || t.Id == motor.Support?.Id) == true) return false;
    reason = "Finish the current movement or hitstun.";
    if (!forced && (controlled && Combat?.CanChangeForm == false || motor.GravitySign < 0 ||
        motor.Locomotion?.Mode is not (null or "normal" or "crouch" or "wallSlide" or "swim"))) return false;
    reason = "Destination collider is obstructed.";
    return SafeArrival(motor.Feet, size, exceptMotor: motor);
  }

  internal Motor ChangeForm(Motor motor, FormTarget target, FormPolicy policy) {
    if (Combat is null || Combat.Player.Motor == motor) Physical?.DetachForTravel(motor);
    Motor replacement = Combat is { } combat
      ? combat.ChangeForm(target.Combat!, policy.Iframes, motor)
      : Spawn(target.Size, motor.Feet, target.Traversal);
    replacement.Character = motor.Character;
    motor.Character = null;
    replacement.CharacterPhysical = target.Physical;
    ConfigureArrival(replacement, motor.Facing);
    replacement.Locomotion?.InheritFormLimits(motor.Locomotion, motor.Grounded && replacement.Grounded);
    if (policy.KeepVelocity && replacement.GravitySign == motor.GravitySign && SafeArrivalMotion(replacement, motor.Velocity))
      replacement.Velocity = motor.Velocity;
    if (Combat is { } seated) Vehicles?.Sync(seated.Player);
    TravelOccupancy(Combat?.Player.Motor ?? replacement);
    return replacement;
  }

  public bool TryReposition(Motor actor, Vector2 feet) {
    Vector2 delta = feet - actor.Feet;
    if (actor.Support is not { IsSlope: false } support || !Definition.Geometry.Contains(support) ||
        actor.GravitySign != 1 || actor.IsCrouched || actor.Locomotion?.Mode is not (null or "normal") ||
        Physical?.Carried is not null || Physical?.Grip is not null || Vehicles?.Occupied is not null ||
        delta.Y != 0 || !float.IsFinite(delta.X) || MathF.Abs(delta.X) > 128 ||
        support.Bounds.X > feet.X - actor.Size.X / 2 || support.Bounds.Right < feet.X + actor.Size.X / 2 ||
        !SafeArrivalMotion(actor, delta / (float)FixedStep.Seconds)) return false;
    var allies = Combat?.Party?.Allies(Definition.Id).Select(m => m.Body!.Motor.Collider) ?? [];
    var vehicles = Vehicles?.Vehicles.Where(v => v.Actor.Alive).Select(v => v.Motor.Collider) ?? [];
    if (allies.Concat(vehicles).Any(box => EnvironmentSweep.Time(actor.Collider, delta, box) <= 1)) return false;
    actor.Feet = feet;
    actor.ResetTravelMotion();
    actor.SpecialImpulse(Vector2.Zero);
    actor.Support = support;
    TravelOccupancy(actor);
    return true;
  }

  public bool Safe(Vector2 feet, Vector2 size) {
    var body = new Box(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    return !(Physical?.Geometry().Any(s => s.Bounds.Overlaps(body)) ?? false) &&
      CombatValidation.Safe(Definition, feet, size) &&
      !(Environment?.Objects.Any(o => o.Collider is { } shape &&
      (shape.Surface == Surface.Solid && shape.Bounds.Overlaps(body) ||
       shape.Surface == Surface.OneWay && shape.Bounds.OverlapsX(body.X, body.Right) &&
       body.Y < shape.Bounds.Y && body.Bottom > shape.Bounds.Y)) ?? false);
  }

  internal Actions PendingFormInteraction(Motor motor, Actions pressed) {
    if (motor.Character?.PendingReturn != true) return pressed;
    if (Physical?.Carrier == motor && (pressed & (Actions.Context | Actions.Grab)) != 0 &&
        Physical.CanDrop(Physical.Carried!, motor)) Physical.DropForTravel(motor);
    return pressed & ~(Actions.Context | Actions.Grab);
  }

  internal bool SafeArrivalMotion(Motor motor, Vector2 velocity) {
    Vector2 delta = velocity * (float)FixedStep.Seconds;
    var enemies = Combat?.Spawns.Where(s => s.Actor is { Alive: true })
      .Select(s => s.Actor!.Motor.Collider) ?? [];
    var props = Physical?.Targets.Where(t => t.Present && !t.Held).Select(t => t.Motor.Collider) ?? [];
    var hazards = Environment?.Objects.Where(o => o.Definition.Damage &&
      o.Definition.Spec.Kind is "hazard" or "trap" or "crusher").Select(o => o.Area) ?? [];
    var solids = Terrain.Where(s => s.Surface == Surface.Solid).Select(s => s.Bounds);
    return SafeArrival(motor.Feet + delta, motor.Size, exceptMotor: motor) &&
      !solids.Concat(enemies).Concat(props).Concat(hazards)
        .Any(box => EnvironmentSweep.Time(motor.Collider, delta, box) <= 1);
  }

  public bool SafeArrival(Vector2 feet, Vector2 size, PhysicalTarget? except = null, Motor? exceptMotor = null) {
    Box body = new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    return CombatValidation.Safe(Definition, feet, size) && Vehicles?.Blocks(body, exceptMotor) != true &&
      (Physical?.Targets.All(t => t == except || !t.Present || t.Held || !body.Overlaps(t.Motor.Collider)) ?? true) &&
      (Combat?.Party?.Allies(Definition.Id).All(m => m.Body!.Motor == exceptMotor ||
        !body.Overlaps(m.Body.Motor.Collider)) ?? true) &&
      (Combat?.Spawns.All(s => s.Actor is not { Alive: true } actor ||
        actor == except?.Actor || Physical?.Excluded(actor.Motor) == true || !body.Overlaps(actor.Motor.Collider)) ?? true) &&
      (Environment?.Objects.All(o =>
        !(o.Collider is { } shape && body.Overlaps(shape.Bounds) &&
          (shape.Surface == Surface.Solid || body.Y < shape.Bounds.Y)) &&
        !(o.Definition.Damage && (o.Definition.Spec.Kind is "hazard" or "trap" or "crusher") && body.Overlaps(o.Area))) ?? true);
  }

  internal void TravelOccupancy(Motor? player) {
    if (Environment is not { } environment) return;
    List<EnvironmentBody> bodies = Combat?.Spawns.Where(s => s.Actor is { Alive: true })
      .Select(s => new EnvironmentBody(s.Actor!.Motor, s.Actor.Spec.Team)).ToList() ?? [];
    if (Combat?.Party is { } party)
      bodies.AddRange(party.Allies(Definition.Id).Select(m => {
        var policy = party.Policy(this, m);
        return new EnvironmentBody(m.Body!.Motor, m.Body.Spec.Team, Plate: policy.Plate != false, PlateMass: policy.PlateMass);
      }));
    if (player is not null && Vehicles?.Occupied is null) bodies.Add(new(player, "player"));
    if (Vehicles is { } vehicles)
      bodies.AddRange(vehicles.Vehicles.Where(v => v.Actor.Alive)
        .Select(v => new EnvironmentBody(v.Motor, "player", Plate: v.Policy.Plate != false, PlateMass: v.Policy.PlateMass)));
    Physical?.AddBodies(bodies);
    environment.TravelOccupancy(bodies, motor => Physical?.Excluded(motor) != true);
  }

  public Motor Spawn(Vector2 size) => Spawn(size, Definition.Entry);

  public Motor Spawn(Vector2 size, Vector2 feet, TraversalSettings? traversal = null) {
    Motor actor = new(feet, size, Definition.Traversal?.Enabled == true ? traversal : null);
    actor.Locomotion?.Exotic.Initialize();
    MoveVertical(actor, feet.X, 0);
    return actor;
  }

  private static bool SweepsSlopeTop(Shape slope, float startX, Vector2 feet, float dy) {
    // The end foot is inside the ramp and reaches its surface. Compare the
    // signed height at the beginning of the part of the sweep over the ramp.
    float entryX = Math.Clamp(startX, slope.Bounds.X, slope.Bounds.Right);
    float entryTime = entryX == startX ? 0 : (entryX - startX) / (feet.X - startX);
    return feet.Y + dy * entryTime <= slope.Floor(entryX) + 0.001f;
  }

  internal bool TraversalPath(Motor actor, Vector2 start, Vector2 end) {
    var body = EnvironmentSweep.Offset(actor.Collider, start - actor.Feet);
    var destination = EnvironmentSweep.Offset(body, end - start);
    return destination.X >= Definition.Bounds.X && destination.Right <= Definition.Bounds.Right &&
      destination.Y >= Definition.Bounds.Y &&
      !GeometryFor(actor).Any(s => s.Surface == Surface.Solid &&
        EnvironmentSweep.Time(body, end - start, s.Bounds) <= 1);
  }

  internal bool TraversalWall(Motor actor, int direction) {
    Box body = actor.Collider;
    return Definition.Geometry.Any(s => s.Traversable && s.Surface == Surface.Solid &&
      s.Bounds.OverlapsY(body.Y + 4, body.Bottom - 4) &&
      Math.Abs(direction > 0 ? s.Bounds.X - body.Right : s.Bounds.Right - body.X) < 0.05f);
  }

  internal bool VehiclePath(Motor pilot, Vehicle vehicle) =>
    GrappleVisible(pilot, pilot.Center, vehicle.Seat);

  internal bool VehicleExitPath(Motor pilot, Vehicle vehicle, Vector2 feet) {
    var start = new Box(vehicle.Motor.Feet.X - pilot.Size.X / 2, feet.Y - pilot.Size.Y, pilot.Size.X, pilot.Size.Y);
    Vector2 delta = feet - new Vector2(vehicle.Motor.Feet.X, feet.Y);
    var actors = Combat?.Spawns.Where(s => s.Actor is { Alive: true } actor && Physical?.Excluded(actor.Motor) != true)
      .Select(s => s.Actor!.Motor.Collider) ?? [];
    var vehicles = Vehicles?.Vehicles.Where(v => v != vehicle && v.Actor.Alive).Select(v => v.Motor.Collider) ?? [];
    return GrappleVisible(pilot, vehicle.Seat, feet - new Vector2(0, pilot.Size.Y / 2)) &&
      !GeometryFor(pilot).Where(s => s.Surface == Surface.Solid).Select(s => s.Bounds)
        .Concat(actors).Concat(vehicles).Any(box => EnvironmentSweep.Time(start, delta, box) <= 1);
  }

  public void TickVacant(Vector2 feet, Vector2 size) {
    Box reserve = new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    Physical?.BeginVacant(reserve);
    if (Environment is { } environment) {
      List<EnvironmentBody> bodies = Combat?.Spawns.Where(s => s.Actor is { Alive: true } &&
          Physical?.Excluded(s.Actor.Motor) != true)
        .Select(s => new EnvironmentBody(s.Actor!.Motor, s.Actor.Spec.Team)).ToList() ?? [];
      if (Vehicles is { } vehicles)
        bodies.AddRange(vehicles.Vehicles.Where(v => v.Actor.Alive)
          .Select(v => new EnvironmentBody(v.Motor, v.Actor.Spec.Team, Plate: v.Policy.Plate != false,
            PlateMass: v.Policy.PlateMass)));
      Physical?.AddBodies(bodies);
      environment.Begin(bodies.ToArray(), null);
      Physical?.Tick();
      environment.TravelOccupancy(bodies, motor => Physical?.Excluded(motor) != true);
    } else Physical?.Tick();
  }

  public void TickMovement(Motor actor, Tuning tuning, Actions held, Actions pressed, Actions released = Actions.None) {
    pressed = PendingFormInteraction(actor, pressed);
    Vector2 size = actor.Size;
    Vector2 entry = Arrival ?? Definition.Entry;
    Box reserve = new(entry.X - size.X / 2, entry.Y - size.Y, size.X, size.Y);
    Physical?.Begin(actor, actor.CharacterPhysical, "player", reserve);
    if (Environment is { } environment) {
      List<EnvironmentBody> bodies = [new(actor, "player")];
      Physical?.AddBodies(bodies);
      environment.Begin(bodies.ToArray(), reserve);
    }
    pressed = CarryContext(actor, pressed);
    pressed = Physical?.Input(actor, held, pressed, false) ?? (pressed.HasFlag(Actions.Context) ? pressed | Actions.Interact : pressed);
    actor.Tick(this, Physical?.Tune(actor, tuning) ?? tuning, held, pressed, released);
    if (actor.Locomotion is { SlamLanding: { } landed } locomotion)
      Environment?.Slam(actor, landed, locomotion.Settings.SlamDamage);
    Physical?.Tick();
    Environment?.TickSurfaces(Alive);
    Environment?.HitProps();
    if (!actor.Beyond(Definition.Bounds) && actor.Character is { Loadout: { } loadout } run &&
        Environment is { } rewards)
      foreach (var obj in rewards.Objects)
        if (obj.Definition.Spec.RewardPickup is { } pickup && obj.Drop is { } drop &&
            drop.Overlaps(actor.Collider) && loadout.Take(run, null, Definition.Id,
              new(obj.Definition.Placement.Id, drop, pickup, Origin: "reward"))) rewards.CollectReward(obj);
    TravelInteract = Environment?.Finish(actor, pressed, Alive) ?? pressed.HasFlag(Actions.Interact);
    Physical?.Finish(actor);

    bool Alive(Motor motor) => Physical?.Excluded(motor) != true;
  }
}
