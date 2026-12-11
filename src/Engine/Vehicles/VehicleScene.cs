using System.Numerics;

namespace KPlat.Engine;

public sealed class VehicleScene {
  private readonly SceneInstance scene;
  private readonly List<Vehicle> vehicles;
  private int cooldown;
  private Vehicle? autoLatch;
  public IReadOnlyList<Vehicle> Vehicles => vehicles;
  public Vehicle? Occupied { get; private set; }
  public Vehicle? Candidate { get; private set; }
  public string? Denied { get; private set; }

  internal VehicleScene(SceneInstance scene, IEnumerable<VehicleSpawn> spawns) {
    this.scene = scene;
    vehicles = spawns.Where(s => s.Policy.Enabled != false).OrderBy(s => s.Body.Id, StringComparer.Ordinal)
      .Select(s => new Vehicle(scene, s)).ToList();
  }

  internal void Accept(Vehicle vehicle, CombatActor pilot, Vector2 feet, int facing, bool preserveVelocity) {
    vehicles.Add(vehicle);
    Occupied = vehicle;
    vehicle.Motor.Feet = feet;
    vehicle.Motor.Look(facing);
    vehicle.Motor.ResetTravelMotion();
    if (!preserveVelocity || !scene.SafeArrivalMotion(vehicle.Motor, vehicle.Motor.Velocity))
      vehicle.Motor.Velocity = Vector2.Zero;
    vehicle.Actor.PreviousHurtbox = vehicle.Actor.Hurtbox;
    scene.Move(vehicle.Motor, 0);
    Sync(pilot);
  }

  internal bool Blocks(Box body, Motor? except = null) => vehicles.Any(v =>
    v.Actor.Alive && v.Motor != except && body.Overlaps(v.Motor.Collider));

  internal void Board(CombatActor pilot, Actions pressed) {
    if (cooldown > 0) cooldown--;
    if (Occupied is not null) {
      if (pressed.HasFlag(Actions.Board) || pilot.Motor.Character?.PendingReturn == true) {
        if (TryExit(pilot, false, out var feet)) Release(pilot, feet);
      }
      return;
    }
    Motor motor = pilot.Motor;
    Candidate = vehicles.Where(v => v.Actor.Alive && Distance(motor.Collider, v.Motor.Collider) <= (v.Policy.Range ?? 24))
      .OrderByDescending(v => v.Policy.Priority ?? 0)
      .ThenByDescending(v => motor.Collider.Overlaps(v.Motor.Collider) ||
        (v.Motor.Feet.X - motor.Feet.X) * motor.Facing >= 0)
      .ThenBy(v => Distance(motor.Collider, v.Motor.Collider))
      .ThenBy(v => v.Actor.Spawn.Id, StringComparer.Ordinal).FirstOrDefault();
    if (autoLatch != Candidate) autoLatch = null;
    Denied = Candidate is null ? null : Refusal(pilot, Candidate);
    if (Candidate is not { } target || Denied is not null ||
        !pressed.HasFlag(Actions.Board) && !(target.Policy.Automatic == true && autoLatch != target &&
          motor.Collider.Overlaps(target.Motor.Collider))) return;
    Occupied = autoLatch = target;
    motor.Character?.CancelInput();
    motor.Locomotion?.CancelMotion();
    StopAttack(pilot);
    pilot.Charge = 0;
    Sync(pilot);
  }

  private static float Distance(Box a, Box b) {
    float x = Math.Max(0, Math.Max(a.X - b.Right, b.X - a.Right));
    float y = Math.Max(0, Math.Max(a.Y - b.Bottom, b.Y - a.Bottom));
    return new Vector2(x, y).Length();
  }

  internal void Clear() {
    if (Occupied is { } v) {
      StopAttack(v.Actor);
      v.Actor.Charge = 0;
    }
    Occupied = null;
    Candidate = null;
    Denied = null;
  }

  internal void Death() {
    if (Occupied is { Policy.Death: "reset" } vehicle) {
      vehicle.Actor.Hp = 0;
      vehicle.ResetPending = true;
    }
    Clear();
  }

  internal void Input(Vehicle vehicle, ref Actions held, ref Actions pressed) {
    if (vehicle.Policy.Jump == false &&
        !(held.HasFlag(Actions.Down) && pressed.HasFlag(Actions.Jump) && vehicle.Motor.Support?.Surface == Surface.OneWay)) {
      held &= ~Actions.Jump;
      pressed &= ~Actions.Jump;
    }
    if (vehicle.Policy.Brake == true && held.HasFlag(Actions.Down) &&
        !pressed.HasFlag(Actions.Jump) && vehicle.Motor.Grounded) {
      held &= ~(Actions.Left | Actions.Right | Actions.Run);
      vehicle.Motor.Velocity = vehicle.Motor.Velocity with { X = 0 };
    }
    if (vehicle.Policy.Reverse == false)
      held &= ~(vehicle.Motor.Facing > 0 ? Actions.Left : Actions.Right);
  }

  private string? Refusal(CombatActor pilot, Vehicle vehicle) {
    Motor motor = pilot.Motor;
    if (cooldown > 0) return "Seat cooling down.";
    if (!vehicle.Policy.Allows(motor.Character) || motor.Character?.PendingReturn == true) return "Pilot or form ineligible.";
    if (pilot.Hitstun > 0 || motor.GravitySign < 0 || motor.Locomotion?.Mode is not (null or "normal") ||
        scene.Physical?.Carrier == motor || scene.Physical?.Grip is not null ||
        scene.Physical?.Targets.Any(t => t.SeparatingFrom == motor || t.Id == motor.Support?.Id) == true)
      return "Finish the current action first.";
    if (vehicle.Policy.AirBoard != true && (!motor.Grounded || !vehicle.Motor.Grounded)) return "Board from the ground.";
    if (!scene.VehiclePath(motor, vehicle) ||
        !scene.SafeArrival(vehicle.Motor.Feet, vehicle.Motor.Size, exceptMotor: vehicle.Motor))
      return "Seat obstructed.";
    return null;
  }

  internal void Remove(Vehicle vehicle) {
    if (Occupied == vehicle) Clear();
    vehicles.Remove(vehicle);
    if (autoLatch == vehicle) autoLatch = null;
  }

  internal void Restore(Vehicle vehicle) => vehicles.Add(vehicle);

  internal void Release(CombatActor pilot, Vector2 feet) {
    var vehicle = Occupied!;
    var motor = pilot.Motor;
    motor.Feet = feet;
    motor.ResetTravelMotion();
    motor.Velocity = Vector2.Zero;
    var launch = vehicle.Motor.Velocity * (vehicle.Policy.InheritVelocity ?? 0) -
      new Vector2(0, vehicle.Policy.ExitImpulse ?? 0);
    if (scene.SafeArrivalMotion(motor, launch)) motor.Velocity = launch;
    if (vehicle.Motor.Grounded && vehicle.Actor.Spec.Behavior == "stationary")
      vehicle.Motor.Velocity = vehicle.Motor.Velocity with { X = 0 };
    motor.Look(vehicle.Motor.Facing);
    scene.Move(motor, 0);
    StopAttack(pilot);
    pilot.Charge = 0;
    pilot.PreviousHurtbox = pilot.Hurtbox;
    cooldown = vehicle.Policy.Cooldown ?? 12;
    Clear();
  }

  internal void Recover(CombatActor pilot, bool checkpoint) {
    foreach (var v in vehicles) {
      if (v.Actor.Alive || v.Origin != scene.Definition.Id) continue;
      v.Recovery++;
      if (!(v.ResetPending || v.Policy.Renewal == "timed" && v.Recovery >= 120 ||
          v.Policy.Renewal == "checkpoint" && checkpoint)) continue;
      var feet = v.Definition.Body.Feet;
      var size = v.Motor.Size;
      if (!pilot.Motor.Collider.Overlaps(new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y)) &&
          scene.SafeArrival(feet, size, exceptMotor: v.Motor)) v.Renew(scene);
    }
  }

  private static void StopAttack(CombatActor actor) {
    if (actor.Attack is { } active)
      actor.Cooldown = Math.Max(actor.Cooldown, active.Spec.Startup + active.Spec.Active +
        active.Spec.Recovery - active.Age + active.Spec.Cooldown);
    actor.Attack = null;
  }

  internal void Sync(CombatActor pilot) {
    if (Occupied is not { } v) return;
    pilot.Motor.Feet = v.Seat;
    pilot.Motor.Look(v.Motor.Facing);
    pilot.Motor.SpecialImpulse(Vector2.Zero);
  }

  internal bool TryExit(CombatActor pilot, bool emergency, out Vector2 feet) {
    feet = default;
    if (Occupied is not { } vehicle) return false;
    if (!emergency && (cooldown > 0 || !vehicle.Motor.Grounded && vehicle.Policy.AirExit != true)) {
      Denied = "Dismount requires stable ground.";
      return false;
    }
    Motor motor = pilot.Motor;
    float distance = (motor.Size.X + vehicle.Motor.Size.X) / 2 + (vehicle.Policy.ExitGap ?? 4);
    foreach (int side in new[] { vehicle.Motor.Facing, -vehicle.Motor.Facing }) {
      var exit = vehicle.Motor.Feet + new Vector2(side * distance, -(vehicle.Policy.ExitLift ?? 0));
      if (!scene.SafeArrival(exit, motor.Size) || !scene.VehicleExitPath(motor, vehicle, exit)) continue;
      feet = exit;
      return true;
    }
    Denied = "Both exits obstructed.";
    return false;
  }
}
