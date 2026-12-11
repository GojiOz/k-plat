using System.Numerics;

namespace KPlat.Engine;

public sealed class PhysicalScene {
  public PhysicalDefinition Definition { get; }
  public IEnumerable<PhysicalTarget> Targets => props.Concat(actors.Values.OrderBy(t => t.Id, StringComparer.Ordinal));
  public PhysicalTarget? Carried { get; private set; }
  public PhysicalTarget? Grip { get; private set; }
  public Motor? Carrier { get; private set; }
  public string Prompt { get; private set; } = "";
  public PhysicalSettings PlayerSettings => playerSettings;
  public int TickIndex { get; private set; }
  private readonly SceneInstance scene;
  private readonly List<PhysicalTarget> props;
  private readonly Dictionary<Motor, PhysicalTarget> actors = [];
  private readonly Dictionary<string, int> lifetimes = new(StringComparer.Ordinal);
  private Motor? player;
  private PhysicalSettings playerSettings;
  private string playerTeam = "player";
  private Box reserve;
  private int moveDirection;
  private bool grabDown;
  private const float Dt = (float)FixedStep.Seconds;

  internal PhysicalScene(SceneInstance scene, PhysicalDefinition definition) {
    this.scene = scene;
    Definition = definition;
    playerSettings = Definition.Player;
    props = definition.Props.Where(p => p.Settings.Values.Enabled == true).Select(p => new PhysicalTarget(p) { Origin = scene.Definition.Id }).ToList();
  }

  public void SpawnChecked(PhysicalPlacement placement, Motor controller) {
    var prop = Definition.ResolveProp(placement);
    var feet = new Vector2(placement.X, placement.Y);
    if (prop.Settings.Values.Enabled != true || Targets.Any(t => t.Id == placement.Id) ||
        !scene.CanAddBody(feet, new(prop.Spec.Width, prop.Spec.Height), controller))
      throw new InvalidDataException("This prop is disabled or the spawn is obstructed.");
    props.Add(new(prop) { Origin = scene.Definition.Id });
  }

  internal void AcceptProp(PhysicalTarget target, Motor carrier, Vector2 anchor, PhysicalSettings? settings) {
    props.Add(target);
    target.Travelled = true;
    player = Carrier = carrier;
    playerSettings = settings ?? Definition.Player;
    Carried = target;
    target.Motor.Feet = anchor;
    target.Motor.Impulse(Vector2.Zero);
    target.SeparatingFrom = null;
    target.Registry.Clear();
    target.Previous = target.Motor.Collider;
  }

  internal Vector2? Attachment(Motor carrier, PhysicalTarget target, PhysicalSettings? settings) {
    var policy = Strength(carrier, settings ?? Definition.Player);
    if (target.Prop is null || !Definition.Accepts(target.Prop) ||
        policy.Values.Enabled != true || policy.Values.CanLift != true ||
        policy.Values.Strength < target.Settings.Values.Mass ||
        policy.Values.Classes is { } classes && !classes.Contains(target.Settings.Values.WeightClass!) ||
        carrier.Locomotion?.Exotic.BlocksPhysical == true ||
        Targets.Any(t => t.Id == target.Id) || scene.Terrain.Any(s => s.Id == target.Id)) return null;
    Vector2 anchor = Anchor(carrier, target, carrier.Facing, policy);
    Vector2 size = target.Motor.Size;
    Box body = new(anchor.X - size.X / 2, anchor.Y - size.Y, size.X, size.Y);
    return !body.Overlaps(carrier.Collider) && scene.SafeArrival(anchor, size) ? anchor : null;
  }

  internal bool CanDrop(PhysicalTarget target, Motor carrier) =>
    !target.Motor.Collider.Overlaps(carrier.Collider) && scene.SafeArrival(target.Motor.Feet, target.Motor.Size, target);

  internal void DropForTravel(Motor motor) => Release(motor, Actions.Down, adjacent: false);

  internal void DetachForTravel(Motor motor) {
    Grip = null;
    if (player == motor) player = null;
    foreach (var target in Targets)
      if (target.SeparatingFrom == motor) target.SeparatingFrom = null;
  }

  internal void RemoveProp(PhysicalTarget target) {
    props.Remove(target);
    if (Carried == target) { Carried = null; Carrier = null; }
    InvalidateSupport(target.Id);
  }

  internal void RestoreProp(PhysicalTarget target) {
    props.RemoveAll(prop => prop.Id == target.Id);
    props.Add(target);
  }

  private IEnumerable<(PhysicalTarget Target, float Time)> ActorHits(PhysicalTarget target, Box from,
    Vector2 delta, bool relative, float limit) {
    var rule = target.Settings.Values;
    string team = target.Thrown ? target.ThrowTeam! : target.Team;
    return actors.Values.Where(a => a != target && a.Present && !a.Held && a.Actor!.Alive &&
        a.Id != target.Thrower && !target.Registry.Contains(a.HitId) &&
        (rule.Targets == "all" || (rule.Targets == "allies") == (a.Team == team)))
      .Select(a => {
        var actor = a.Actor!;
        Box previous = relative ? actor.PreviousHurtbox : actor.Hurtbox;
        Vector2 movement = EnvironmentSweep.Delta(previous, actor.Hurtbox);
        return (Target: a, Time: EnvironmentSweep.Time(from, delta - movement, previous));
      })
      .Where(h => h.Time <= 1 && h.Time < limit).OrderBy(h => h.Time)
      .ThenBy(h => h.Target.Id, StringComparer.Ordinal);
  }

  internal void AddActor(CombatActor actor) {
    var settings = actor.Spawn.Physical ?? Definition.Actor(false, actor.Spec.Physical, null);
    if (settings.Values.Enabled != true) return;
    int number = lifetimes.GetValueOrDefault(actor.Spawn.Id) + 1;
    lifetimes[actor.Spawn.Id] = number;
    actors.Add(actor.Motor, new(actor, settings, number));
  }

  internal void AddBodies(List<EnvironmentBody> bodies) {
    foreach (var t in props.Where(p => p.Present && !p.Held))
      bodies.Add(new(t.Motor, t.Team, t));
  }

  private Vector2 Anchor(Motor motor, PhysicalTarget target, int facing, PhysicalSettings? settings = null) {
    var policy = (settings ?? playerSettings).Values;
    float x = policy.OffsetX!.Value * facing;
    float y = -policy.OffsetY!.Value;
    if (policy.Anchor == "front") {
      x += facing * (motor.Size.X + target.Motor.Size.X) / 2;
      y -= (motor.Size.Y - target.Motor.Size.Y) / 2;
    } else y -= motor.Size.Y;
    return motor.Feet + new Vector2(x, y);
  }

  internal void Begin(Motor motor, PhysicalSettings? settings, string team, Box respawn) {
    player = motor;
    playerSettings = settings ?? Definition.Player;
    playerSettings = Strength(motor, playerSettings);
    playerTeam = team;
    BeginTick(motor, respawn);
  }

  private static PhysicalSettings Strength(Motor motor, PhysicalSettings settings) =>
    motor.Character?.Rpg is { Enabled: true, Catalog.Attributes: true } rpg
      ? settings.WithStrength(rpg.Resolve("lift", settings.Values.Strength!.Value, 0, 10000))
      : settings;

  internal void BeginVacant(Box respawn) {
    player = null;
    BeginTick(null, respawn);
  }

  private void BeginTick(Motor? motor, Box respawn) {
    reserve = respawn;
    TickIndex++;
    foreach (var t in Targets) {
      if (t.SeparatingFrom != motor) t.SeparatingFrom = null;
      t.WasThrown = t.Thrown;
      t.Previous = t.Motor.Collider;
      if (!t.Held) t.Rearm = Math.Max(0, t.Rearm - 1);
      t.Recovery = Math.Max(0, t.Recovery - 1);
    }
    foreach (var p in props.Where(p => p.ResetPending && p.Recovery == 0 && p.Origin == scene.Definition.Id)) {
      var placement = p.Prop!.Placement;
      var feet = new Vector2(placement.X, placement.Y);
      Box box = p.Motor.Collider with { X = feet.X - p.Motor.Size.X / 2, Y = feet.Y - p.Motor.Size.Y };
      if (p.Held || p.Present && (Riders(p.Motor, p.Id).Skip(1).Any() || p.Thrown) ||
          box.Overlaps(reserve) || !Clear(p, box, Vector2.Zero)) continue;
      p.Motor.Feet = feet;
      p.Motor.Impulse(Vector2.Zero);
      p.Present = true;
      p.Rooted = p.Prop.Spec.Rooted;
      p.ResetPending = false;
      p.Hp = p.Prop.Spec.Hp;
      p.Thrower = p.ThrowTeam = null;
      p.ThrowCredit = null;
      p.SeparatingFrom = null;
      p.Rearm = p.Flight = 0;
      p.FallingAttack = false;
      p.Registry.Clear();
      p.Lifetime++;
    }
  }

  private static bool BlocksSlope(Shape slope, Box from, Box to, Vector2 delta) {
    float x = to.X + to.Width / 2;
    float fromX = from.X + from.Width / 2;
    if (x < slope.Bounds.X || x > slope.Bounds.Right || to.Y >= slope.Bounds.Bottom ||
        to.Bottom <= slope.Floor(x) + 0.001f) return false;
    return delta.Y >= 0 || fromX < slope.Bounds.X || fromX > slope.Bounds.Right ||
      from.Bottom <= slope.Floor(fromX);
  }

  internal bool IsBody(string id) => Targets.Any(t => t.Id == id);

  internal bool CanCarryTransport(Motor motor, Vector2 delta, IReadOnlySet<string>? ignored) =>
    motor != Carrier || Carried is not { } target || Clear(target, target.Motor.Collider, delta, ignored);

  internal bool CanPlace(Box box, Motor? except = null) =>
    !Targets.Any(t => t.Motor != except && t.Present && t.Actor?.Alive != false && t.Motor.Collider.Overlaps(box));

  private PhysicalTarget? Candidate(Motor motor, int facing, out string reason) {
    reason = "No target in reach";
    var policy = playerSettings.Values;
    if (policy.Enabled != true) {
      reason = "Physical interactions disabled for this profile";
      return null;
    }
    if (motor.Locomotion?.Exotic.BlocksPhysical == true) {
      reason = "Grab requires ordinary orientation and free movement";
      return null;
    }
    Box body = motor.Collider;
    Vector2 origin = Center(body);
    var options = Targets.Where(t => t.Present && !t.Held && !t.Settling && t.Rearm == 0 &&
        t.Actor?.Alive != false && t.Motor.Locomotion?.Exotic.BlocksPhysical != true && (policy.CanLift == true && t.Settings.Values.Lift == true || policy.CanPull == true && t.Settings.Values.Pull == true))
      .Select(t => (Target: t, Point: Closest(t.Motor.Collider, origin),
        Distance: Gap(body, t.Motor.Collider).LengthSquared()))
      .Where(x => x.Distance <= policy.Range!.Value * policy.Range.Value)
      .OrderBy(x => x.Distance).ThenBy(x => x.Target.Id, StringComparer.Ordinal);
    foreach (var (target, point, _) in options) {
      var rule = target.Settings.Values;
      Box box = target.Motor.Collider;
      bool aligned = body.OverlapsX(box.X, box.Right);
      if (target.Rooted ? !aligned || !motor.Grounded || motor.Feet.Y > box.Bottom :
          !aligned && (point.X - origin.X) * facing < 0) {
        reason = target.Rooted ? "Stand over the rooted item" : "Face the target";
        continue;
      }
      if (policy.Strength < rule.Mass || policy.Classes is { } classes && !classes.Contains(rule.WeightClass!)) {
        reason = $"Too heavy or disallowed: {target.Id}";
        continue;
      }
      if (scene.Geometry.Any(s => s.Id != target.Id && s.Surface == Surface.Solid &&
          ProjectileSweep.Time(origin, point - origin, s.Bounds, 0) < 0.9999f)) {
        reason = $"Obstructed: {target.Id}";
        continue;
      }
      if (policy.CanLift == true && rule.Lift == true && Clear(target, box, Anchor(motor, target, facing) - target.Motor.Feet, ignorePlayer: true))
        return target;
      if (policy.CanPull == true && rule.Pull == true && motor.Grounded && target.Motor.Grounded && !aligned) return target;
      reason = $"No attachment clearance: {target.Id}";
    }
    return null;
  }

  private static Vector2 Center(Box b) => new(b.X + b.Width / 2, b.Y + b.Height / 2);

  private bool Clear(PhysicalTarget target, Box from, Vector2 delta, IReadOnlySet<string>? ignored = null,
    bool ignorePlayer = false) {
    Box to = EnvironmentSweep.Offset(from, delta);
    var bounds = scene.Definition.Bounds;
    if (to.X < bounds.X || to.Right > bounds.Right || to.Y < bounds.Y) return false;
    if (scene.Terrain.Any(s => ignored?.Contains(s.Id) != true &&
        (s.Surface == Surface.Solid && EnvironmentSweep.Time(from, delta, s.Bounds) <= 1 ||
         s.IsSlope && BlocksSlope(s, from, to, delta)))) return false;
    if (!ignorePlayer && player is { } motor && !target.Held && target.SeparatingFrom != motor &&
        EnvironmentSweep.Time(from, delta, motor.Collider) <= 1) return false;
    return !Targets.Any(t => t != target && t.Present && t.Actor?.Alive != false &&
      ignored?.Contains(t.Id) != true && EnvironmentSweep.Time(from, delta, t.Motor.Collider) <= 1);
  }

  private static Vector2 Closest(Box box, Vector2 p) =>
    new(Math.Clamp(p.X, box.X, box.Right), Math.Clamp(p.Y, box.Y, box.Bottom));

  internal void DamageProp(PhysicalTarget target, float power, bool lethal = false) {
    if (!target.Present || target.Held || target.Hp is not float hp || power <= 0 && !lethal) return;
    target.Hp = lethal ? 0 : Math.Max(0, hp - power);
    if (target.Hp == 0) Remove(target, target.Settings.Values.Recover == true);
  }

  private static int Direction(Actions held) =>
    (held.HasFlag(Actions.Right) ? 1 : 0) - (held.HasFlag(Actions.Left) ? 1 : 0);

  public void Drop(Motor motor, float minimumWidth = 0) {
    Grip = null;
    if (motor == Carrier) Release(motor, Actions.Down, minimumWidth);
  }

  internal bool Excluded(Motor motor) => Target(motor) is { } t && (!t.Present || t.Held);

  private void FallImpact(PhysicalTarget target, Func<PhysicalTarget, CombatActor, float, bool> damage) {
    Motor motor = target.Motor;
    Vector2 delta = motor.Velocity * Dt;
    Box from = motor.Collider;
    float wall = SweepGeometry(motor, true)
      .Select(s => ImpactTime(from, delta - s.Delta, s.Previous, s.Shape.Surface))
      .DefaultIfEmpty(float.PositiveInfinity).Min();
    foreach (var hit in ActorHits(target, from, delta, true, wall)) {
      target.Registry.Add(hit.Target.HitId);
      damage(target, hit.Target.Actor!, target.Prop!.Spec.FallDamage);
    }
    scene.Move(motor, Dt);
  }

  internal void Finish(Motor motor) {
    Prompt = Carried is { } held ? $"Holding {held.Id}  •  Grab to throw  •  Down + Grab to drop" :
      Grip is { } grip ? $"Gripping {grip.Id}  •  Hold Grab and move away" :
      Candidate(motor, motor.Facing, out string reason) is { } candidate ?
        $"Grab {candidate.Id}" : reason;
  }

  private static Vector2 Gap(Box a, Box b) =>
    new(Math.Max(0, Math.Max(a.X - b.Right, b.X - a.Right)), Math.Max(0, Math.Max(a.Y - b.Bottom, b.Y - a.Bottom)));

  internal IEnumerable<Shape> Geometry(Motor? motor = null) {
    if (motor is not null && RiderClearance(motor) is { } rider) yield return rider;
    foreach (var target in Targets) {
      if (target.Motor == motor || motor is not null && target.SeparatingFrom == motor ||
          target.Collider is not { } shape) continue;
      if (target.Actor is not null && (motor != player || playerSettings.Values.Ride != true)) continue;
      yield return shape;
    }
  }

  private static float ImpactTime(Box from, Vector2 delta, Box to, Surface surface) {
    if (surface == Surface.Solid) return EnvironmentSweep.Time(from, delta, to);
    if (delta.Y <= 0 || from.Bottom > to.Y) return float.PositiveInfinity;
    float time = (to.Y - from.Bottom) / delta.Y;
    return time <= 1 && to.OverlapsX(from.X + delta.X * time, from.Right + delta.X * time) ?
      time : float.PositiveInfinity;
  }

  internal bool IgnoresReleasePair(Motor a, Motor b) =>
    Target(a)?.SeparatingFrom == b || Target(b)?.SeparatingFrom == a;

  internal Actions Input(Motor motor, Actions held, Actions pressed, bool stunned) {
    grabDown = !stunned && (held & (Actions.Grab | Actions.Context)) != 0;
    moveDirection = stunned ? 0 : Direction(held);
    if (!grabDown || Grip is { } gripped && (!gripped.Present || !motor.Grounded ||
        Gap(motor.Collider, gripped.Motor.Collider).Length() > playerSettings.Values.Range!.Value)) Grip = null;
    if (stunned) return pressed & ~(Actions.Grab | Actions.Context);
    bool direct = pressed.HasFlag(Actions.Grab);
    bool context = pressed.HasFlag(Actions.Context);
    if (!direct && !context) return pressed;
    if (Carried is not null) Release(motor, held);
    else {
      if (motor.IsCrouched || motor.Locomotion?.Exotic.BlocksPhysical == true || motor.Locomotion?.Mode is "hang" or "mantle" or "dash" or "slide" or "slam" or
          "charge" or "flight" or "hover" or "glide" ||
          motor.Locomotion is { Mode: "climb", Settings.ClimbCarry: false } or { Mode: "swim", Settings.SwimCarry: false })
        return context ? pressed | Actions.Interact : pressed;
      var target = Candidate(motor, moveDirection == 0 ? motor.Facing : moveDirection, out _);
      if (target is null) return context ? pressed | Actions.Interact : pressed;
      int facing = moveDirection == 0 ? motor.Facing : moveDirection;
      Vector2 anchor = Anchor(motor, target, facing);
      if (playerSettings.Values.CanLift == true && target.Settings.Values.Lift == true &&
          Clear(target, target.Motor.Collider, anchor - target.Motor.Feet, ignorePlayer: true) &&
          !EnvironmentSweep.Offset(target.Motor.Collider, anchor - target.Motor.Feet).Overlaps(motor.Collider)) {
        InvalidateSupport(target.Id);
        Carrier = motor;
        Carried = target;
        target.Held = true;
        target.Rooted = false;
        target.Motor.Impulse(Vector2.Zero);
        target.Motor.Feet = anchor;
        if (target.Actor is { } actor) {
          actor.Attack = null;
          actor.Charge = 0;
        }
      } else if (playerSettings.Values.CanPull == true && target.Settings.Values.Pull == true) Grip = target;
    }
    return pressed & ~Actions.Interact;
  }

  internal void InvalidateSupport(string id) {
    foreach (Motor motor in Motors())
      if (motor.Support?.Id == id) motor.LoseSupport();
  }

  internal float LimitX(Motor motor, float dx) =>
    motor == player && Grip is { } grip && grabDown && motor.Grounded &&
    Math.Sign(dx) == Math.Sign(motor.Feet.X - grip.Motor.Feet.X)
      ? MathF.CopySign(Math.Min(Math.Abs(dx), Speed(grip) * Dt), dx) : dx;

  private IEnumerable<Motor> Motors() => player is null ?
    Targets.Select(t => t.Motor) : Targets.Select(t => t.Motor).Prepend(player);

  internal void MoveAttachment(Motor motor, Vector2 delta) {
    if (motor == Carrier && Carried is { } target) target.Motor.Feet += delta;
  }

  internal void Pull(Motor motor, float dx) {
    if (motor != player || !motor.Grounded || !grabDown || dx == 0 || Grip is not { } target ||
        Math.Sign(motor.Feet.X - target.Motor.Feet.X) != Math.Sign(dx)) return;
    if (!Shift(target, dx)) {
      motor.Feet -= new Vector2(dx, 0);
      motor.Velocity = motor.Velocity with { X = 0 };
    }
  }

  internal float Push(Motor motor, Shape shape, float distance, float dt) {
    var policy = playerSettings.Values;
    if (motor != player || !motor.Grounded || Carried is not null || policy.Enabled != true ||
        policy.CanPush != true || Math.Sign(distance) != moveDirection) return 0;
    var target = props.FirstOrDefault(p => p.Id == shape.Id);
    if (target is not { Present: true, Rooted: false, Thrown: false } ||
        !target.Motor.Grounded || target.Settings.Values.Push != true ||
        target.Settings.Values.GripPush == true && !grabDown || policy.Strength < target.Settings.Values.Mass ||
        policy.Classes is { } classes && !classes.Contains(target.Settings.Values.WeightClass!)) return 0;
    float delta = MathF.CopySign(Math.Min(Math.Abs(distance), Speed(target) * dt), distance);
    if (delta == 0 || !Shift(target, delta)) return 0;
    if (target.Prop!.Spec.Rolling) target.Motor.Velocity = target.Motor.Velocity with { X = delta / dt };
    return delta;
  }

  private void Release(Motor carrier, Actions held, float minimumWidth = 0, bool adjacent = true) {
    var target = Carried!;
    Carried = null;
    Carrier = null;
    int x = Direction(held);
    bool down = held.HasFlag(Actions.Down);
    int y = (down ? 1 : 0) - (held.HasFlag(Actions.Up) ? 1 : 0);
    bool straightDown = down && x == 0 && y > 0;
    bool drop = straightDown && !held.HasFlag(Actions.Run);
    // Downward throws start clear of the carrier's top when an adjacent position is available.
    if (adjacent && y > 0 && (!drop || target.Settings.Values.Drop == "adjacent") &&
        carrier.Feet.Y <= scene.Definition.Bounds.Bottom) {
      int firstSide = x == 0 ? carrier.Facing : x;
      foreach (int side in new[] { firstSide, -firstSide }) {
        float offset = side * ((Math.Max(minimumWidth, carrier.Size.X) + target.Motor.Size.X) / 2 + 3);
        Vector2 delta = new(carrier.Feet.X + offset - target.Motor.Feet.X, 0);
        if (!Clear(target, target.Motor.Collider, delta) ||
            EnvironmentSweep.Time(target.Motor.Collider, delta, carrier.Collider) <= 1) continue;
        target.Motor.Feet += delta;
        break;
      }
    }
    target.Held = false;
    if (x == 0 && y == 0) x = carrier.Facing;
    var rule = target.Settings.Values;
    var policy = playerSettings.Values;
    target.Thrower = target.ThrowTeam = null;
    target.ThrowCredit = drop ? null : carrier.Character;
    target.Registry.Clear();
    target.Rearm = rule.Rearm!.Value;
    target.Flight = drop ? 0 : rule.ThrowTicks!.Value;
    target.Settling = true;
    target.FallingAttack = false;
    target.Thrown = !drop && target.Flight > 0;
    target.SeparatingFrom = drop ? null : carrier;
    Vector2 velocity = drop ? Vector2.Zero :
      Vector2.Normalize(new(x, y)) * new Vector2(policy.ThrowX!.Value, policy.ThrowY!.Value) +
      carrier.Velocity * policy.Inherit!.Value;
    if (!drop) {
      target.Thrower = "player";
      target.ThrowTeam = playerTeam;
    }
    target.Motor.Impulse(velocity);
    if (target.Actor is { } actor) actor.Hitstun = Math.Max(actor.Hitstun, rule.ReleaseStun!.Value);
  }

  internal void Remove(PhysicalTarget target, bool recover) {
    if (target == Carried) { Carrier = null; Carried = null; }
    if (target == Grip) Grip = null;
    target.Held = target.Present = target.Thrown = target.Settling = false;
    target.SeparatingFrom = null;
    target.ResetPending = recover;
    target.Recovery = recover ? target.Settings.Values.RecoveryTicks!.Value : 0;
    target.Motor.Impulse(Vector2.Zero);
    InvalidateSupport(target.Id);
    if (target.Prop is not null && target.Origin != scene.Definition.Id) props.Remove(target);
  }

  internal void RemoveActor(CombatActor actor) {
    if (actors.Remove(actor.Motor, out var target)) Remove(target, false);
  }

  public void RequestReset() {
    if (player is not null) Drop(player);
    foreach (var target in props.ToArray())
      if (target.Settings.Values.Reset == true) {
        if (target.Origin != scene.Definition.Id) {
          Remove(target, true);
          continue;
        }
        target.Settling = target.Thrown = false;
        target.SeparatingFrom = null;
        target.ResetPending = true;
        target.Recovery = 0;
      }
  }

  private Shape? RiderClearance(Motor motor) =>
    player is { } rider && motor != rider && Target(motor) is { } target &&
    target.SeparatingFrom != rider && (target.Settling || target.Prop is not null)
      ? new("physical:rider-clearance", rider.Collider, Surface.OneWay) : null;

  internal IEnumerable<Motor> Riders(Motor root, string id) {
    var queue = new Queue<(Motor Motor, string? Id)>();
    var visited = new HashSet<Motor> { root };
    queue.Enqueue((root, id));
    while (queue.TryDequeue(out var entry)) {
      yield return entry.Motor;
      if (entry.Id is null) continue;
      foreach (var motor in Motors())
        if (!Excluded(motor) && motor.Support?.Id == entry.Id && visited.Add(motor))
          queue.Enqueue((motor, Target(motor)?.Id));
    }
  }

  private bool Shift(PhysicalTarget target, float dx) {
    Motor[] group = Riders(target.Motor, target.Id).ToArray();
    if (target.Settings.Values.Rideable != true && group.Contains(player)) return false;
    var ids = group.Select(Target).OfType<PhysicalTarget>().Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
    var delta = new Vector2(dx, 0);
    if (group.Any(m => !scene.CanTransport(m, delta, target.Id, ids) ||
        Motors().Any(other => !group.Contains(other) && !Excluded(other) && !IgnoresReleasePair(m, other) &&
          EnvironmentSweep.Time(m.Collider, delta, other.Collider) <= 1))) return false;
    foreach (var m in group) {
      m.Feet += delta;
      MoveAttachment(m, delta);
      if (m.Support is { } support && ids.Contains(support.Id))
        m.Support = support with { Bounds = EnvironmentSweep.Offset(support.Bounds, delta) };
    }
    return true;
  }

  private float Speed(PhysicalTarget target) => target.Settings.Values.PushSpeed!.Value *
    Math.Clamp(playerSettings.Values.Strength!.Value / Math.Max(0.01f, target.Settings.Values.Mass!.Value * 2), 0, 1) *
    (target.Prop?.Spec.Traction ?? 1);

  private IEnumerable<(Shape Shape, Box Previous, Vector2 Delta)> SweepGeometry(Motor motor, bool relative) {
    foreach (var shape in scene.Definition.Geometry)
      if (!shape.IsSlope) yield return (shape, shape.Bounds, Vector2.Zero);
    if (scene.Environment is { } environment)
      foreach (var obj in environment.Objects)
        if (obj.Collider is { } shape)
          yield return (shape, relative ? obj.Previous : obj.Area, relative ? obj.Displacement : Vector2.Zero);
    foreach (var prop in props)
      if (prop.Motor != motor && prop.Collider is { } shape)
        yield return (shape, relative ? prop.Previous : shape.Bounds,
          relative ? EnvironmentSweep.Delta(prop.Previous, shape.Bounds) : Vector2.Zero);
  }

  internal PhysicalTarget? Target(Motor motor) => actors.GetValueOrDefault(motor) ?? props.FirstOrDefault(p => p.Motor == motor);

  private void ThrowImpact(PhysicalTarget target, Func<PhysicalTarget, CombatActor, float, bool>? damage,
    Action<PhysicalTarget, float>? selfDamage) {
    Motor motor = target.Motor;
    Vector2 delta = motor.Velocity * Dt;
    Box from = motor.Collider;
    var obstacles = SweepGeometry(motor, target.WasThrown);
    if (RiderClearance(motor) is { } rider)
      obstacles = obstacles.Append((rider, rider.Bounds, Vector2.Zero));
    var geometry = obstacles.Select(s => (s.Shape, Time: ImpactTime(from, delta - s.Delta, s.Previous, s.Shape.Surface)))
      .Where(h => h.Time <= 1).OrderBy(h => h.Time).ThenBy(h => h.Shape.Id, StringComparer.Ordinal).FirstOrDefault();
    float limit = geometry.Shape is null ? float.PositiveInfinity : geometry.Time;
    var rule = target.Settings.Values;
    var hit = ActorHits(target, from, delta, target.WasThrown, limit).FirstOrDefault();
    if (hit.Target is not null && rule.ThrowDamage > 0) {
      target.Registry.Add(hit.Target.HitId);
      damage?.Invoke(target, hit.Target.Actor!, rule.ThrowDamage!.Value);
      limit = hit.Time;
    } else if (geometry.Shape is { } wall && rule.ThrowDamage > 0) {
      scene.Environment?.Thrown(wall.Id, target.ThrowTeam!, rule.ThrowDamage!.Value);
      var prop = props.FirstOrDefault(p => p.Id == wall.Id && p.Present);
      if (prop is not null && (rule.Targets == "all" || (rule.Targets == "allies") == (prop.Team == target.ThrowTeam)) &&
          target.Registry.Add(prop.HitId))
        DamageProp(prop, rule.ThrowDamage.Value);
    }
    bool impact = float.IsFinite(limit);
    Vector2 velocity = motor.Velocity;
    if (impact) motor.Feet += delta * Math.Max(0, limit - 0.0001f);
    else {
      scene.Move(motor, Dt);
      impact = motor.Grounded || motor.WallNormal != Vector2.Zero || motor.CeilingNormal != Vector2.Zero;
    }
    if (impact) {
      float self = rule.SelfDamage!.Value;
      if (self > 0) {
        if (target.Prop is not null) DamageProp(target, self);
        else selfDamage?.Invoke(target, self);
      }
      if (!target.Present || target.Actor?.Alive == false) return;
      if (rule.Response == "break" && target.Prop is not null) {
        Remove(target, target.Settings.Values.Recover == true);
        return;
      }
      if (rule.Response == "bounce") {
        bool vertical = motor.Grounded || motor.CeilingNormal != Vector2.Zero ||
          geometry.Shape is { } block && geometry.Time == limit &&
          (block.Surface == Surface.OneWay || !block.Bounds.OverlapsY(from.Y, from.Bottom));
        motor.Impulse(vertical ? new(velocity.X * 0.65f, -velocity.Y * 0.55f) :
          new(-velocity.X * 0.55f, Math.Min(-120, velocity.Y * 0.5f)));
      } else {
        motor.Velocity = Vector2.Zero;
        target.Thrown = false;
      }
    }
    if (--target.Flight <= 0) target.Thrown = false;
  }

  internal void Tick(Func<PhysicalTarget, CombatActor, float, bool>? damage = null,
    Action<PhysicalTarget, float>? selfDamage = null) {
    // Bottom-up movement lets supported stacks follow a base's accepted displacement once.
    foreach (var target in Targets.Where(t => t.Present && !t.Held && t.Actor?.Alive != false)
        .OrderByDescending(t => t.Motor.Feet.Y).ThenBy(t => t.Id, StringComparer.Ordinal).ToArray()) {
      if (!target.Present || target.Actor?.Alive == false) continue;
      Motor motor = target.Motor;
      var spec = target.Prop?.Spec;
      if (!target.Rooted && (spec is not null || target.Settling)) {
        var velocity = motor.Velocity;
        float belt = scene.Environment?.SurfaceFor(motor).Belt ?? 0;
        if (motor.Grounded && !target.Thrown && spec is not null)
          velocity.X -= Math.Clamp(velocity.X, -spec.Friction * Dt, spec.Friction * Dt);
        motor.Velocity = new(velocity.X, Math.Min(2400, velocity.Y +
          (spec?.Gravity ?? target.Actor!.Spawn.Movement.Gravity) * Dt));
        if (target.Thrown) ThrowImpact(target, damage, selfDamage);
        else if (damage is not null && spec is { FallDamage: > 0 } &&
            !target.Settling && !motor.Grounded && motor.Velocity.Y > spec.FallThreshold) {
          if (!target.FallingAttack) {
            target.Registry.Clear();
            target.FallingAttack = true;
          }
          FallImpact(target, damage);
        } else if (motor.Grounded && Riders(motor, target.Id).Skip(1).Any()) {
          Shift(target, (belt + motor.Velocity.X) * Dt);
          float speed = motor.Velocity.X;
          motor.Velocity = motor.Velocity with { X = 0 };
          scene.Move(motor, Dt);
          motor.Velocity = motor.Velocity with { X = speed };
        } else scene.Move(motor, Dt, belt);
        if (motor.Grounded) {
          target.FallingAttack = false;
          if (!target.Thrown && !target.Separating && motor.Support?.Id != "physical:rider-clearance") target.Settling = false;
        }
        UpdateSeparation(target);
      }
      if (target.Prop is null || !target.Present) continue;
      if (motor.Feet.Y > scene.Definition.Bounds.Bottom) Remove(target, target.Settings.Values.Recover == true);
    }
  }

  internal void TransportRider(Motor rider, Motor body, string id, Vector2 start, Shape? previousSupport) {
    Vector2 delta = body.Feet - start;
    bool supported = rider.Support?.Id == id;
    if (playerSettings.Values.Ride != true) {
      if (supported) rider.LoseSupport();
      return;
    }
    Box old = EnvironmentSweep.Offset(body.Collider, -delta);
    if (!supported && (delta.Y >= 0 || rider.Feet.Y > old.Y || rider.Feet.Y < body.Collider.Y ||
        !rider.Collider.OverlapsX(body.Collider.X, body.Collider.Right) || rider.IgnoresPlatform(id))) return;
    Vector2 move = supported ? delta : new(0, body.Collider.Y - rider.Feet.Y);
    if (!scene.CanTransport(rider, move, id)) {
      body.Feet = start;
      body.Velocity = Vector2.Zero;
      body.Support = previousSupport;
      return;
    }
    rider.Feet += move;
    rider.Support = new(id, body.Collider, Surface.OneWay);
    MoveAttachment(rider, move);
  }

  internal Tuning Tune(Motor motor, Tuning tuning) => motor != Carrier ? tuning : tuning with {
    WalkSpeed = tuning.WalkSpeed * playerSettings.Values.CarrySpeed!.Value,
    RunSpeed = tuning.RunSpeed * playerSettings.Values.CarrySpeed!.Value,
    JumpSpeed = tuning.JumpSpeed * playerSettings.Values.CarryJump!.Value
  };

  private static void UpdateSeparation(PhysicalTarget target) {
    if (target.SeparatingFrom is not { } owner) return;
    Box body = target.Motor.Collider;
    Box carrier = owner.Collider;
    Vector2 relative = target.Motor.Velocity - owner.Velocity;
    // Overhead release starts with a small vertical gap. Keep the pair excluded
    // while that gap is closing, even if the colliders have not overlapped yet.
    if (body.Right < carrier.X && relative.X <= 0 || body.X > carrier.Right && relative.X >= 0 ||
        body.Bottom < carrier.Y && relative.Y < 0 || body.Y > carrier.Bottom && relative.Y >= 0)
      target.SeparatingFrom = null;
  }
}
