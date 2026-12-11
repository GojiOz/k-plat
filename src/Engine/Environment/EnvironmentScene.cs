using System.Numerics;

namespace KPlat.Engine;

public sealed partial class EnvironmentScene {
  public EnvironmentDefinition Definition { get; }
  public IReadOnlyList<EnvironmentState> Objects { get; }
  public IReadOnlySet<string> Signals => signals;
  public int TickIndex { get; private set; }
  public int KeyCount => keys.Values.Sum();
  public bool Won { get; private set; }
  private readonly SceneInstance scene;
  private readonly Dictionary<string, EnvironmentState> byId;
  private readonly Dictionary<string, int> keys = new(StringComparer.Ordinal);
  private HashSet<string> signals = new(StringComparer.Ordinal);
  private EnvironmentBody[] bodies = [];
  private Box? respawn;
  private const float Dt = (float)FixedStep.Seconds;

  internal EnvironmentScene(SceneInstance scene, EnvironmentDefinition definition) {
    this.scene = scene;
    Definition = definition;
    Objects = Array.AsReadOnly(definition.Objects.Where(o => o.Enabled).Select(o => new EnvironmentState(o)).ToArray());
    byId = Objects.ToDictionary(o => o.Definition.Placement.Id, StringComparer.Ordinal);
  }

  internal int CountKey(string key) => keys.GetValueOrDefault(key);

  internal EnvironmentMemory Remember() => new(new(keys, StringComparer.Ordinal),
    Objects.Where(o => o.Definition.Spec.Kind == "key" && o.Spent).Select(o => o.Definition.Placement.Id).ToHashSet(),
    Objects.Where(o => o.KeyOpen).Select(o => o.Definition.Placement.Id).ToHashSet(),
    Objects.Where(o => o.RewardClaimed).Select(o => o.Definition.Placement.Id).ToHashSet(),
    Objects.Where(o => o.RewardPending && o.Definition.Spec.RewardPickup is not null)
      .Select(o => o.Definition.Placement.Id).ToHashSet());

  internal void Restore(EnvironmentMemory memory) {
    foreach (var (key, count) in memory.Keys) keys[key] = count;
    foreach (var obj in Objects) {
      string id = obj.Definition.Placement.Id;
      obj.KeyOpen = memory.Unlocked.Contains(id);
      obj.Engaged |= obj.KeyOpen;
      obj.RewardClaimed = memory.Rewards.Contains(id);
      if (obj.Definition.Spec.RewardPickup is not null)
        obj.RewardPending = memory.TypedPending.Contains(id) && !obj.RewardClaimed;
      obj.Spent = memory.SpentKeys.Contains(id) || obj.RewardClaimed ||
        obj.RewardPending && obj.Definition.Spec.Kind == "reward";
      obj.UpdateCollider();
    }
  }

  internal void SpendKey(string key) => keys[key]--;

  internal void TravelOccupancy(List<EnvironmentBody> occupants, Func<Motor, bool> alive) {
    bodies = occupants.ToArray();
    foreach (var obj in Objects.Where(o => o.Definition.Spec.Kind is "plate" or "switch")) {
      var spec = obj.Definition.Spec;
      obj.Occupied = bodies.Any(b => (spec.Kind != "plate" || b.Plate && (b.PlateMass ?? spec.MinMass) >= spec.MinMass) && alive(b.Motor) && Eligible(spec, b.Team) &&
        (b.Physical is null || spec.Kind == "plate" && spec.AcceptProps &&
          b.Physical.Settings.Values.Plate == true && b.Physical.Settings.Values.Mass >= spec.MinMass) &&
        b.Motor.Collider.Overlaps(obj.Area));
      if (spec.Kind == "plate") obj.Engaged = obj.Occupied || spec.Mode == "latched" && obj.Engaged;
    }
    SnapshotSignals();
  }

  internal void Begin(EnvironmentBody[] actors, Box? reserve) {
    bodies = actors;
    respawn = reserve;
    TickIndex++;
    var live = bodies.Select(b => b.Motor).ToHashSet();
    foreach (var obj in Objects) {
      obj.Previous = obj.Area;
      obj.Blocked = false;
      foreach (Motor dead in obj.Hits.Keys.Where(m => !live.Contains(m)).ToArray()) obj.Hits.Remove(dead);
      obj.Contacts.RemoveWhere(m => !live.Contains(m));
    }
    bool reset = false;
    foreach (var obj in Objects) {
      if (obj.ResetPending && ReadyToReset(obj)) {
        obj.Reset();
        reset = true;
        Refresh(obj);
      }
    }
    if (reset) SnapshotSignals();
    foreach (var obj in Objects) {
      var spec = obj.Definition.Spec;
      bool signal = obj.Definition.Placement.Signal is string id && signals.Contains(id);
      switch (spec.Kind) {
        case "gate":
          obj.Occupied = bodies.Any(b => Blocks(b) && b.Motor.Collider.Overlaps(obj.Area)) ||
            scene.Physical?.Carried?.Motor.Collider.Overlaps(obj.Area) == true;
          bool open = obj.KeyOpen || signal;
          obj.Blocked = !open && obj.Engaged && !Clear(obj, obj.Area);
          bool next = open || obj.Blocked;
          if (next != obj.Engaged) {
            obj.Engaged = next;
            Refresh(obj);
          }
          break;
        case "trap":
          Trap(obj, signal);
          break;
        case "block":
        case "reward":
          if (signal && !obj.WasSignal) Hit(obj, "signal", null, spec.Hp);
          if (spec.Kind == "block") Regenerate(obj);
          break;
        case "crumble":
          if (obj.Phase == "warning" && spec.Activation == "first" && TickIndex >= obj.Deadline) Remove(obj);
          else Regenerate(obj);
          break;
      }
      obj.WasSignal = signal;
    }
    foreach (var obj in Objects)
      if (obj.Definition.Spec.Kind is "platform" or "crusher") Move(obj, obj.WasSignal);
    foreach (var actor in bodies) actor.Transported = actor.Motor.Collider;
  }

  private static bool Blocks(EnvironmentBody body) =>
    body.Physical is not { } target || target.Present && !target.Held && target.Settings.Values.BlocksPlatforms == true;

  private bool Clear(EnvironmentState obj, Box area) =>
    scene.Physical?.Carried?.Motor.Collider.Overlaps(area) != true &&
    !bodies.Any(b => Blocks(b) && b.Motor.Collider.Overlaps(area)) && respawn?.Overlaps(area) != true &&
    !scene.Terrain.Any(s => s.Id != obj.Definition.Placement.Id && s.Surface == Surface.Solid && s.Bounds.Overlaps(area));

  internal void CollectReward(EnvironmentState obj) {
    obj.RewardPending = false;
    obj.RewardClaimed = true;
  }

  internal float DropClearance(Shape platform) =>
    byId.TryGetValue(platform.Id, out var obj) && obj.Definition.Placement.Path is { } path
      ? path.Max(point => point.Y) : platform.Bounds.Y;

  private static bool Eligible(EnvironmentSpec spec, string team) => spec.Teams?.Contains(team) ?? true;

  internal bool Finish(Motor player, Actions pressed, Func<Motor, bool> alive) {
    bool interact = pressed.HasFlag(Actions.Interact) && alive(player);
    foreach (var obj in Objects) {
      var spec = obj.Definition.Spec;
      var p = obj.Definition.Placement;
      switch (spec.Kind) {
        case "switch":
        case "plate":
          obj.Occupied = bodies.Any(b => (spec.Kind != "plate" || b.Plate && (b.PlateMass ?? spec.MinMass) >= spec.MinMass) && alive(b.Motor) && Eligible(spec, b.Team) &&
            (b.Physical is null || spec.Kind == "plate" && spec.AcceptProps &&
              b.Physical.Settings.Values.Plate == true && b.Physical.Settings.Values.Mass >= spec.MinMass) &&
            b.Motor.Collider.Overlaps(obj.Area));
          if (spec.Kind == "switch") {
            if (interact && (spec.Mode == "toggle" || !obj.Engaged) && Eligible(spec, Team(player)) &&
                player.Collider.Overlaps(obj.Area)) {
              obj.Engaged = spec.Mode == "once" || !obj.Engaged;
              interact = false;
            }
          } else obj.Engaged = obj.Occupied || spec.Mode == "latched" && obj.Engaged;
          break;
        case "key":
          if (!obj.Spent && alive(player) && Eligible(spec, Team(player)) && player.Collider.Overlaps(obj.Area)) {
            keys[p.Key!] = keys.GetValueOrDefault(p.Key!) + 1;
            obj.Spent = true;
          }
          break;
        case "gate":
          if (interact && p.Key is string key && !obj.KeyOpen && keys.GetValueOrDefault(key) > 0 &&
              Near(player.Collider, obj.Area) && Eligible(spec, Team(player))) {
            interact = false;
            if (spec.ConsumeKey) keys[key]--;
            obj.KeyOpen = true;
          }
          break;
      }
    }
    SnapshotSignals();
    if (alive(player) && Definition.Goal is Box goal && player.Collider.Overlaps(goal)) Won = true;
    return interact;
  }

  internal void Slam(Motor actor, Shape shape, float power) {
    if (byId.TryGetValue(shape.Id, out var obj)) Hit(obj, "slam", Team(actor), power);
  }

  internal void Head(Motor actor, Shape shape, float speed) {
    if (speed < 0 && byId.TryGetValue(shape.Id, out var obj)) Hit(obj, "head", Team(actor), 1);
  }

  private bool Hit(EnvironmentState obj, string type, string? team, float power) {
    var spec = obj.Definition.Spec;
    if (obj.Collider is null || obj.Spent || power <= 0 || spec.Hits?.Contains(type) != true ||
        team is not null && !Eligible(spec, team)) return false;
    obj.Hp = spec.Kind == "reward" ? 0 : Math.Max(0, obj.Hp - power);
    if (obj.Hp > 0) return true;
    if (spec.Kind == "reward") {
      obj.Spent = true;
      obj.RewardPending = obj.Definition.Placement.Drop.HasValue;
      Refresh(obj);
    } else {
      if (obj.Definition.Placement.Drop.HasValue && !obj.RewardClaimed)
        obj.RewardPending = true;
      Remove(obj);
    }
    return true;
  }

  internal void HitPhysical(EnvironmentBody body) {
    if (body.Physical is not { Present: true, Held: false, Hp: > 0 } prop || scene.Physical is not { } physical) return;
    Hits(body, (obj, impulse) => {
      if (!prop.Present || prop.Hp is not > 0) return false;
      var spec = obj.Definition.Spec;
      physical.DamageProp(prop, spec.Damage, spec.Lethal);
      if (spec.Damage <= 0 && !spec.Lethal) return false;
      if (prop.Present) prop.Motor.Impulse(impulse);
      return true;
    });
  }

  internal void HitProps() {
    foreach (var body in bodies) HitPhysical(body);
  }

  internal void Hits(EnvironmentBody body, Func<EnvironmentState, Vector2, bool> damage) {
    Motor actor = body.Motor;
    foreach (var obj in Objects) {
      var spec = obj.Definition.Spec;
      if (!obj.Definition.Damage || !Eligible(spec, Team(actor)) ||
          spec.Kind is not ("hazard" or "trap" or "crusher") || spec.Kind == "trap" && obj.Phase != "active") continue;
      if (obj.Hits.GetValueOrDefault(actor) > TickIndex) continue;
      Vector2 transported = EnvironmentSweep.Delta(body.Previous, body.Transported);
      Vector2 movement = EnvironmentSweep.Delta(body.Transported, actor.Collider);
      bool touch = float.IsFinite(EnvironmentSweep.Time(body.Previous, transported - obj.Displacement, obj.Previous)) ||
        float.IsFinite(EnvironmentSweep.Time(body.Transported, movement, obj.Area)) || obj.Contacts.Contains(actor);
      if (!touch) continue;
      float facing = actor.Feet.X < obj.Area.X + obj.Area.Width / 2 ? -1 : 1;
      if (damage(obj, new(facing * spec.KnockX, -spec.KnockY)))
        obj.Hits[actor] = spec.Kind == "trap" ? int.MaxValue : TickIndex + Math.Max(1, spec.Cooldown);
    }
  }

  internal void Melee(string team, Vector2 origin, Box volume, MoveSpec move, HashSet<string> registry) {
    var hits = Objects.Where(o => o.Collider?.Surface == Surface.Solid && o.Area.Overlaps(volume))
      .Select(o => (Object: o, Target: new Vector2(Math.Clamp(origin.X, o.Area.X, o.Area.Right),
        Math.Clamp(origin.Y, Math.Max(volume.Y, o.Area.Y), Math.Min(volume.Bottom, o.Area.Bottom)))))
      .OrderBy(h => Vector2.DistanceSquared(origin, h.Target));
    foreach (var hit in hits) {
      string id = "environment/" + hit.Object.Definition.Placement.Id;
      Vector2 delta = hit.Target - origin;
      if (scene.Geometry.Any(s => s.Id != hit.Object.Definition.Placement.Id && s.Surface == Surface.Solid &&
          ProjectileSweep.Time(origin, delta, s.Bounds, 0) < 0.9999f)) continue;
      if ((move.Repeat || !registry.Contains(id)) && Hit(hit.Object, "melee", team, move.Damage))
        registry.Add(id);
      break;
    }
  }

  private void Move(EnvironmentState obj, bool signal) {
    var spec = obj.Definition.Spec;
    var path = obj.Definition.Placement.Path!;
    obj.Contacts.Clear();
    if (TickIndex < obj.Deadline) return;
    Vector2 start = new(obj.Area.X, obj.Area.Y);
    if (spec.Travel == "signal") {
      // Reverse along the current segment. At a shared waypoint, choose the
      // adjacent segment in the requested direction.
      int target = signal ? obj.Segment + 1 : obj.Segment;
      if (path[target].Vector == start) {
        if (target == 0 || target == path.Count - 1) return;
        obj.Segment += signal ? 1 : -1;
      }
      obj.Waypoint = signal ? obj.Segment + 1 : obj.Segment;
    }
    Vector2 remaining = path[obj.Waypoint].Vector - start;
    float distance = remaining.Length();
    if (distance == 0) return;
    bool reached = distance <= spec.Speed * Dt;
    Vector2 motion = reached ? remaining : remaining / distance * spec.Speed * Dt;
    Box destination = reached ? obj.Area with { X = path[obj.Waypoint].X, Y = path[obj.Waypoint].Y }
      : EnvironmentSweep.Offset(obj.Area, motion);
    if (!Transport(obj, destination)) {
      obj.Blocked = true;
      return;
    }
    if (!reached) return;
    if (spec.Travel == "signal") {
      obj.Deadline = TickIndex + spec.Dwell + 1;
      return;
    }
    if (spec.Travel == "loop") obj.Waypoint = (obj.Waypoint + 1) % path.Count;
    else {
      if (obj.Waypoint == path.Count - 1 || obj.Waypoint == 0) obj.Direction *= -1;
      obj.Waypoint += obj.Direction;
    }
    obj.Deadline = TickIndex + spec.Dwell + 1;
  }

  private static bool Near(Box a, Box b) =>
    new Box(a.X - 28, a.Y - 28, a.Width + 56, a.Height + 56).Overlaps(b);

  internal void Projectile(string id, string team, float power) {
    if (byId.TryGetValue(id, out var obj)) Hit(obj, "projectile", team, power);
  }

  private bool ReadyToReset(EnvironmentState obj) {
    var spec = obj.Definition.Spec;
    if (obj.Spent || obj.KeyOpen || spec.Kind is "key" or "switch" or "plate" or "wind" ||
        spec.Kind == "spring" && spec.Activation == "trigger") return true;
    return Clear(obj, obj.Definition.Placement.Area) &&
      !bodies.Any(b => b.Motor.Support?.Id == obj.Definition.Placement.Id);
  }

  private void Refresh(EnvironmentState obj) {
    Shape? previous = obj.Collider;
    obj.UpdateCollider();
    foreach (var body in bodies) {
      if (previous is null) continue;
      if (body.Motor.Support?.Id == previous.Id) {
        if (obj.Collider is null) body.Motor.LoseSupport();
        else body.Motor.Support = obj.Collider;
      }
      if (obj.Collider is { Surface: Surface.OneWay } next) body.Motor.RefreshIgnoredPlatform(next);
    }
  }

  private void Regenerate(EnvironmentState obj) {
    if (obj.Phase != "absent" || TickIndex < obj.Deadline) return;
    obj.Blocked = !Clear(obj, obj.Area);
    if (obj.Blocked) return;
    obj.Phase = "ready";
    obj.Hp = obj.Definition.Spec.Hp;
    Refresh(obj);
  }

  private void Remove(EnvironmentState obj) {
    obj.Phase = "absent";
    obj.Deadline = obj.Definition.Spec.Regenerate is int ticks ? TickIndex + Math.Max(1, ticks) : int.MaxValue;
    Refresh(obj);
  }

  public void RequestReset() {
    foreach (var obj in Objects)
      if (obj.Definition.Reset) obj.ResetPending = true;
  }

  private void SnapshotSignals() {
    signals = Objects.Where(o => o.Engaged && o.Definition.Spec.Kind is ("switch" or "plate"))
      .Select(o => o.Definition.Placement.Signal!).ToHashSet(StringComparer.Ordinal);
  }

  internal (float Belt, float Traction, float Wind) SurfaceFor(Motor actor) {
    float belt = 0, traction = 1, wind = 0;
    string team = Team(actor);
    if (scene.Physical?.Target(actor) is { Prop: not null } prop && prop.Settings.Values.Surfaces != true)
      return (belt, traction, wind);
    if (actor.GravitySign > 0 && actor.Support is { } floor && byId.TryGetValue(floor.Id, out var obj) && Eligible(obj.Definition.Spec, team)) {
      if (obj.Definition.Spec.Kind == "conveyor") belt = obj.Definition.Spec.Belt;
      if (obj.Definition.Spec.Kind == "ice") traction = obj.Definition.Spec.Traction;
    }
    foreach (var region in Objects)
      if (region.Definition.Spec.Kind == "wind" && Eligible(region.Definition.Spec, team) &&
          region.Area.Overlaps(actor.Collider)) wind += region.Definition.Spec.Wind;
    return (belt, traction, Math.Clamp(wind, -2400, 2400));
  }

  private void SurfaceTriggers(Motor actor) {
    string team = Team(actor);
    foreach (var obj in Objects) {
      var spec = obj.Definition.Spec;
      if (spec.Kind is not ("spring" or "crumble") || !Eligible(spec, team)) continue;
      bool contact = spec.Activation == "trigger" ? obj.Area.Overlaps(actor.Collider) :
        actor.GravitySign > 0 && actor.Support?.Id == obj.Definition.Placement.Id;
      if (spec.Kind == "spring") {
        if (!contact) obj.Contacts.Remove(actor);
        else if (obj.Contacts.Add(actor) && TickIndex >= obj.Deadline) {
          obj.Deadline = TickIndex + Math.Max(1, spec.Cooldown);
          actor.Impulse(spec.Launch.Vector);
          actor.Locomotion?.RefillAfterBounce();
        }
      } else if (contact) {
        if (obj.Phase == "ready") {
          obj.Phase = "warning";
          obj.Deadline = TickIndex + spec.Delay;
        }
        obj.Occupied = true;
      }
    }
  }

  private string Team(Motor actor) => bodies.FirstOrDefault(b => b.Motor == actor)?.Team ?? "player";

  internal void Thrown(string id, string team, float power) {
    if (byId.TryGetValue(id, out var obj)) Hit(obj, "throw", team, power);
  }

  internal void TickSurfaces(Func<Motor, bool> alive) {
    foreach (var obj in Objects.Where(o => o.Definition.Spec.Kind == "crumble")) obj.Occupied = false;
    foreach (var body in bodies)
      if (alive(body.Motor) && (body.Physical is null || body.Physical.Settings.Values.Surfaces == true))
        SurfaceTriggers(body.Motor);
    foreach (var obj in Objects.Where(o => o.Definition.Spec.Kind == "crumble")) {
      if (obj.Phase != "warning") continue;
      if (!obj.Occupied && obj.Definition.Spec.Activation == "support") obj.Phase = "ready";
      else if (TickIndex >= obj.Deadline) Remove(obj);
    }
  }

  private static float TopCrossing(Motor motor, Box platform, Vector2 motion, string id) {
    if (motor.IgnoresPlatform(id) || motion.Y >= 0 || motor.Feet.Y > platform.Y)
      return float.PositiveInfinity;
    float time = (motor.Feet.Y - platform.Y) / motion.Y;
    return time <= 1 && platform.OverlapsX(motor.Collider.X - motion.X * time, motor.Collider.Right - motion.X * time)
      ? time : float.PositiveInfinity;
  }

  private bool Transport(EnvironmentState obj, Box destination) {
    Shape moving = obj.Collider!;
    Box start = obj.Area;
    Vector2 motion = EnvironmentSweep.Delta(start, destination);
    if (respawn is Box reserve && EnvironmentSweep.Time(start, motion, reserve) <= 1 ||
        scene.Terrain.Any(s => s.Id != moving.Id && s.Surface == Surface.Solid &&
          EnvironmentSweep.Time(start, motion, s.Bounds) <= 1)) return false;
    var pushes = new Dictionary<Motor, (Vector2 Delta, bool Land)>();
    if (scene.Physical?.Carried is { } held &&
        EnvironmentSweep.Time(start, motion, held.Motor.Collider) <= 1 &&
        scene.Physical.Carrier?.Support?.Id != moving.Id) return false;
    bool blocked = false;
    foreach (var b in bodies) {
      Motor motor = b.Motor;
      bool rider = motor.Support?.Id == moving.Id;
      if (!rider && !Blocks(b)) continue;
      bool oneWay = moving.Surface == Surface.OneWay;
      float time = rider ? 0 : oneWay ? TopCrossing(motor, start, motion, moving.Id) :
        EnvironmentSweep.Time(start, motion, motor.Collider);
      if (time > 1) continue;
      if (b.Physical?.Rooted == true) return false;
      Vector2 push = motion * (1 - time);
      bool landing = oneWay && !rider;
      if (landing) push.X = 0;
      if (!oneWay) obj.Contacts.Add(motor);
      pushes[motor] = (push, landing && motor.GravitySign > 0 || rider);
    }
    if (scene.Physical is { } physical) {
      foreach (var (motor, move) in pushes.ToArray()) {
        if (physical.Target(motor) is not { } target) continue;
        foreach (Motor rider in physical.Riders(motor, target.Id).Skip(1)) {
          if (pushes.TryGetValue(rider, out var existing) && existing.Delta != move.Delta) return false;
          pushes.TryAdd(rider, (move.Delta, false));
        }
      }
      foreach (var (motor, move) in pushes)
        if (bodies.Any(b => Blocks(b) && !pushes.ContainsKey(b.Motor) &&
            (physical.Target(motor) is not null || b.Physical is not null) &&
            !physical.IgnoresReleasePair(motor, b.Motor) &&
            EnvironmentSweep.Time(motor.Collider, move.Delta, b.Motor.Collider) <= 1)) return false;
    }
    var ignored = pushes.Keys.Select(m => scene.Physical?.Target(m)?.Id).OfType<string>()
      .Append(moving.Id).ToHashSet(StringComparer.Ordinal);
    foreach (var (motor, move) in pushes)
      if (!scene.CanTransport(motor, move.Delta, moving.Id, ignored)) blocked = true;
    if (blocked) return false;
    obj.Area = destination;
    Refresh(obj);
    foreach (var (motor, (delta, land)) in pushes) {
      Vector2 previous = motor.Feet;
      motor.Feet += delta;
      if (land) {
        if (motor.Collider.Right > obj.Area.X && motor.Collider.X < obj.Area.Right) {
          motor.Feet = motor.Feet with { Y = motor.GravitySign < 0 ? obj.Area.Bottom + motor.Collider.Height : obj.Area.Y };
          motor.Support = obj.Collider;
          if (motor.Velocity.Y * motor.GravitySign > 0) motor.Velocity = motor.Velocity with { Y = 0 };
        } else motor.Support = null;
      }
      scene.Physical?.MoveAttachment(motor, motor.Feet - previous);
    }
    return true;
  }

  private void Trap(EnvironmentState obj, bool signal) {
    var spec = obj.Definition.Spec;
    if (obj.Phase == "ready" && (spec.Mode != "signal" || signal && !obj.WasSignal)) {
      obj.Phase = "warning";
      obj.Deadline = TickIndex + spec.Warning;
    }
    if (TickIndex < obj.Deadline) return;
    if (obj.Phase == "warning") {
      obj.Phase = "active";
      obj.Deadline = TickIndex + spec.Active;
      obj.Hits.Clear();
    } else if (obj.Phase == "active") {
      obj.Phase = spec.Recovery == 0 ? "ready" : "recovery";
      obj.Deadline = TickIndex + spec.Recovery;
      if (spec.Recovery == 0) Trap(obj, signal);
    } else if (obj.Phase == "recovery") {
      obj.Phase = "ready";
      Trap(obj, signal);
    }
  }
}
