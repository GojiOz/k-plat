using System.Numerics;

namespace KPlat.Engine;

internal static class CompanionInput {
  public static (Actions Held, Actions Pressed) Decide(SceneInstance scene, PartyMember member, CombatActor leader,
    IEnumerable<CombatActor> foes, CompanionPolicy policy, Tuning tuning, int tick) {
    var actor = member.Body!;
    var motor = actor.Motor;
    Vector2 feet = motor.Feet;
    Vector2 leaderOffset = leader.Motor.Feet - feet;
    bool engage = policy.Aggressive == true && member.Order is "follow" or "engage" &&
      leaderOffset.Length() <= policy.Leash;
    float awareness = member.Order == "engage" ? Math.Max(policy.AttackRange!.Value, Math.Min(policy.Leash!.Value, 380))
      : policy.AttackRange!.Value;
    var target = engage ? foes.Where(a => a.Alive && a.Spec.Team != actor.Spec.Team &&
        !a.Motor.Beyond(scene.Definition.Bounds) && scene.Physical?.Excluded(a.Motor) != true &&
        Vector2.Distance(a.Motor.Feet, feet) <= awareness &&
        Vector2.Distance(a.Motor.Feet, leader.Motor.Feet) <= policy.Leash &&
        scene.GrappleVisible(motor, motor.Center, a.Motor.Center))
      .OrderBy(a => Vector2.DistanceSquared(a.Motor.Feet, feet)).ThenBy(a => a.Spawn.Id, StringComparer.Ordinal)
      .FirstOrDefault() : null;
    bool inRange = target is not null && Vector2.Distance(target.Motor.Feet, feet) <= policy.AttackRange;
    if (inRange && tick >= member.AttackAt) {
      member.AttackAt = tick + Math.Max(1, policy.Reaction!.Value);
      motor.Look(target!.Motor.Feet.X < feet.X ? -1 : 1);
      member.Navigation = $"target {target.Spawn.Id}";
      return (Actions.None, policy.Ranged == true ? Actions.Special : Actions.Primary);
    }
    if (member.Order == "hold" || inRange || member.Character.PendingReturn) {
      member.Navigation = member.Character.PendingReturn ? "pending return" : member.Order;
      return default;
    }

    if (motor.Grounded) member.Landing = null;
    if (member.Landing is Vector2 landingPoint && !motor.Grounded) {
      float distance = landingPoint.X - feet.X;
      Actions steering = Math.Abs(distance) < 12 ? Actions.None : distance < 0 ? Actions.Left : Actions.Right;
      return (steering | (tick < member.HoldJumpUntil ? Actions.Jump : Actions.None), Actions.None);
    }

    Vector2 destination = target?.Motor.Feet ?? leader.Motor.Feet - new Vector2(leader.Motor.Facing * policy.Formation!.Value, 0);
    float offset = destination.X - feet.X;
    float elevation = destination.Y - feet.Y;
    if (policy.Speed == 0 || (target is null && Math.Abs(offset) <= policy.FollowDistance && elevation > -32)) {
      member.Navigation = "in formation";
      return default;
    }

    int direction = offset < 0 ? -1 : 1;
    Actions walk = direction < 0 ? Actions.Left : Actions.Right;
    float edge = feet.X + direction * (motor.Size.X / 2 + 14);
    float speed = tuning.WalkSpeed;
    float brake = motor.Velocity.X * motor.Velocity.X / Math.Max(1, 2 * tuning.Deceleration);
    float look = edge + direction * Math.Clamp(brake, 8, 64);
    if (!motor.Grounded) return (walk, Actions.None);

    bool Supported(float x, float above, float below) =>
      scene.Geometry.Any(s => s.Bounds.OverlapsX(x - 1, x + 1) &&
        s.Floor(x) >= feet.Y - above && s.Floor(x) <= feet.Y + below);
    bool Unsafe(float x, float y) => scene.Environment?.Objects.Any(o => o.Definition.Damage &&
      o.Definition.Spec.Kind is "hazard" or "trap" or "crusher" &&
      o.Area.Overlaps(new(x - motor.Size.X / 2, y - motor.Size.Y, motor.Size.X, motor.Size.Y))) == true;
    bool wall = scene.Geometry.Any(s => s.Surface == Surface.Solid &&
      s.Bounds.OverlapsX(look - 2, look + 2) && s.Bounds.OverlapsY(feet.Y - motor.Size.Y, feet.Y - 4));
    if (!wall && Supported(look, 14, 40) && !Unsafe(look, feet.Y) && elevation > -40) {
      member.Navigation = "walking";
      return (walk, Actions.None);
    }

    float jump = tuning.JumpSpeed;
    float gravity = tuning.Gravity;
    if (tick >= member.JumpAt && jump > 0 && gravity > 0 && speed > 0) {
      member.JumpAt = tick + Math.Max(12, policy.Reaction!.Value);
      float reach = Math.Min(192, speed * jump / gravity * 1.55f);
      float rise = Math.Min(96, jump * jump / (2 * gravity) * 0.65f);
      for (float distance = motor.Size.X / 2 + 24; distance <= reach; distance += 16) {
        float x = feet.X + distance * direction;
        var landing = scene.Geometry.Where(s => s.Bounds.OverlapsX(x - 2, x + 2) &&
          s.Floor(x) >= feet.Y - rise && s.Floor(x) <= feet.Y + 20)
          .OrderBy(s => s.Floor(x)).FirstOrDefault();
        if (landing == default || (!wall && elevation <= -40 && landing.Floor(x) >= feet.Y - 20) ||
            Unsafe(x, landing.Floor(x)) || !scene.SafeArrival(new(x, landing.Floor(x)), motor.Size, exceptMotor: motor)) continue;
        Vector2 top = feet - new Vector2(0, rise);
        if (!scene.TraversalPath(motor, feet, top) ||
            !scene.TraversalPath(motor, top, new(x, top.Y))) continue;
        member.JumpAt = tick + Math.Max(35, policy.Reaction!.Value);
        member.HoldJumpUntil = tick + 25;
        member.Landing = new(x, landing.Floor(x));
        member.Navigation = $"jump to {x:0}";
        return (walk | Actions.Jump, Actions.Jump);
      }
    }
    member.Navigation = "blocked, waiting";
    return default;
  }
}
