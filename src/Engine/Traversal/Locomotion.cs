using System.Numerics;

namespace KPlat.Engine;

public sealed class Locomotion(TraversalSettings settings) {
  public TraversalSettings Settings { get; } = settings;
  public ExoticMotion Exotic { get; } = new(settings);
  public string Mode { get => Exotic.Mode ?? mode; private set => mode = value; }
  private string mode = "normal";
  public TraversalRegion? Region { get; private set; }
  public int Jumps { get; private set; }
  public int Dashes { get; private set; }
  public int Cooldown { get; private set; }
  public int HoverRemaining { get; private set; }
  public int FlightRemaining { get; private set; }
  public int FlightCooldown { get; private set; }
  public int SteeringLock { get; private set; }
  public int ChargeTicks { get; private set; }
  public string? Rejected { get; private set; }
  public Vector2? LedgeTarget => ledge is null ? null : mantleEnd;
  public bool SlamStep { get; private set; }
  public Shape? SlamLanding { get; private set; }
  public bool AllowsAttack => Mode switch {
    "pull" or "swing" => Settings.GrappleAttack,
    "surfaceCrawl" => Settings.CrawlAttack,
    "climb" => Settings.ClimbAttack,
    "swim" => Settings.SwimAttack,
    "hang" or "mantle" or "slam" or "slamRecovery" => false,
    _ => true
  };
  private int remaining;
  private int wallCooldown;
  private int regionLock;
  private bool usedRegionRefill;
  private int wallDirection;
  private Vector2 dashDirection;
  private Shape? ledge;
  private int ledgeFacing;
  private Vector2 mantleStart;
  private Vector2 mantleEnd;
  private const float Dt = (float)FixedStep.Seconds;

  public void CancelInput() => ChargeTicks = 0;

  internal void CancelMotion() {
    Exotic.Cancel();
    ChargeTicks = remaining = SteeringLock = 0;
    Mode = "normal";
    Region = null;
    ledge = null;
    SlamStep = false;
    SlamLanding = null;
  }

  private bool Move(Motor motor, SceneInstance scene, Vector2 velocity, bool belt = false) {
    motor.Velocity = velocity;
    scene.Move(motor, Dt, belt ? motor.Belt : 0);
    if (motor.Grounded && Mode is not ("swim" or "climb")) Refill();
    return true;
  }

  private void Refill() {
    Jumps = Settings.AirJumps;
    Dashes = Settings.AirDashes;
    HoverRemaining = Settings.HoverTicks;
    FlightRemaining = Settings.FlightTicks;
  }

  internal void InheritFormLimits(Locomotion? old, bool grounded) {
    Cooldown = old?.Cooldown ?? 0;
    FlightCooldown = old?.FlightCooldown ?? 0;
    usedRegionRefill = !grounded;
    Exotic.InheritFormLimits(old?.Exotic, grounded);
  }

  internal void InheritPartyLimits(Locomotion? old, bool grounded) {
    InheritFormLimits(old, grounded);
    if (old is null) return;
    Jumps = Math.Min(Jumps, old.Jumps);
    Dashes = Math.Min(Dashes, old.Dashes);
    HoverRemaining = Math.Min(HoverRemaining, old.HoverRemaining);
    FlightRemaining = Math.Min(FlightRemaining, old.FlightRemaining);
    Exotic.InheritPartyLimits(old.Exotic, grounded);
  }

  internal void RefillAfterBounce() {
    if (Settings.RefillOnBounce) Refill();
  }

  internal bool Step(Motor motor, SceneInstance scene, Tuning tuning, Actions held, ref Actions pressed,
    Actions released) {
    var s = Settings;
    if (motor.Grounded && Exotic.Anchor is null && Exotic.Face is null && mode is not "swim" and not "climb") {
      Refill();
      usedRegionRefill = false;
    }
    Cooldown = Math.Max(0, Cooldown - 1);
    FlightCooldown = Math.Max(0, FlightCooldown - 1);
    wallCooldown = Math.Max(0, wallCooldown - 1);
    regionLock = Math.Max(0, regionLock - 1);
    SlamStep = false;
    SlamLanding = null;
    Rejected = null;
    bool carried = scene.Physical?.Carrier == motor;
    bool restricted = carried || scene.Physical?.Grip is not null;
    if (s.UsesExoticTraversal) {
      bool conventional = mode is not ("normal" or "crouch" or "wallSlide");
      if (Exotic.Step(motor, scene, tuning, held, ref pressed, conventional, restricted)) {
        ChargeTicks = 0;
        mode = "normal";
        Region = null;
        Rejected = Exotic.Rejected;
        return true;
      }
      Rejected = Exotic.Rejected;
      if (motor.GravitySign < 0) {
        mode = "normal";
        Region = null;
        return false;
      }
    }
    bool jump = pressed.HasFlag(Actions.Jump);
    bool down = held.HasFlag(Actions.Down);
    bool traversal = pressed.HasFlag(Actions.Traversal);
    bool specialHeld = held.HasFlag(Actions.Traversal);
    int x = Axis(held, Actions.Left, Actions.Right);
    int y = Axis(held, Actions.Up, Actions.Down);
    if (x != 0 && SteeringLock == 0) motor.Look(x);

    bool drop = jump && down && motor.Support?.Surface == Surface.OneWay;
    if (drop) {
      CancelMotion();
      regionLock = 12;
      return false;
    }
    bool crouch = !restricted && s.CrouchHeight > 0 &&
      (Mode == "slide" || down && motor.Grounded && !jump && Mode is not ("climb" or "swim"));
    if (crouch) motor.StanceHeight = s.CrouchHeight;
    else if (motor.IsCrouched) {
      if (scene.CanStand(motor)) motor.StanceHeight = 0;
      else Rejected = "Standing clearance";
    }

    if (restricted && Mode is ("hang" or "mantle" or "dash" or "slide" or "slam" or "flight" or "hover" or "glide"))
      CancelMotion();

    var previousRegion = Region;
    var regions = scene.Definition.Traversal?.Regions;
    var body = motor.Collider;
    Region = regionLock == 0 ? regions?.FirstOrDefault(EligibleRegion) : null;
    if (s.RefillInRegion && !usedRegionRefill && Region is not null) {
      Refill();
      usedRegionRefill = true;
    }

    bool EligibleRegion(TraversalRegion r) {
      if (r.Kind == "water") return r.Area.Overlaps(body);
      if (!s.Climb || restricted && !(carried && s.ClimbCarry) ||
          !r.Area.OverlapsX(body.X, body.Right)) return false;
      if (Mode == "climb" && r == previousRegion)
        return body.Bottom >= r.Area.Y - 0.01f && body.Y < r.Area.Bottom;
      if (body.Bottom <= r.Area.Y + 0.01f)
        return r.TopEntry && y > 0 && body.Bottom >= r.Area.Y - 4;
      if (body.Y >= r.Area.Bottom - 0.01f)
        return r.BottomEntry && y < 0 && body.Y <= r.Area.Bottom + 4;
      return y != 0 || r.Automatic;
    }

    if (Mode is "hang" or "mantle") {
      if (TryMantle(motor, scene, jump, y)) return true;
      if (jump) pressed &= ~Actions.Jump;
    }

    if (Region is { Kind: not "water" } climb) {
      if (jump && Mode == "climb") {
        motor.TraversalJump(scene, -tuning.JumpSpeed, tuning, true, held);
        regionLock = 12;
        Region = null;
        Mode = "normal";
        return true;
      }
      ChargeTicks = 0;
      Mode = "climb";
      float horizontal = climb.Align
        ? Math.Clamp((climb.Area.X + climb.Area.Width / 2 - motor.Feet.X) / Dt, -s.ClimbSpeed, s.ClimbSpeed)
        : x * s.ClimbSpeed;
      if (y < 0 && motor.Feet.Y <= climb.Area.Y + 0.01f) {
        Mode = "normal";
        Region = null;
        return Move(motor, scene, new(x * s.ClimbSpeed, 0));
      }
      if (y > 0 && motor.Support?.Surface == Surface.OneWay && motor.Feet.Y <= climb.Area.Y + 0.01f)
        motor.IgnoreSupport(scene);
      return Move(motor, scene, new(horizontal, y < 0
        ? Math.Max(-s.ClimbSpeed, (climb.Area.Y - motor.Feet.Y) / Dt) : y * s.ClimbSpeed));
    }

    if (Region is { Kind: "water" } water && (!carried || s.SwimCarry || !s.Swim)) {
      ChargeTicks = 0;
      Mode = "swim";
      if (jump && (s.Swim && motor.Feet.Y <= water.Area.Y + 40 || !s.Swim && motor.Grounded)) {
        regionLock = 16;
        Mode = "normal";
        motor.TraversalJump(scene, -(s.Swim ? s.BreachSpeed : tuning.JumpSpeed * 0.72f), tuning, false, held);
        return true;
      }
      Vector2 slowed = motor.Velocity / (1 + s.WaterDrag * Dt);
      float vy = s.Swim ? Toward(slowed.Y, y * s.SwimSpeedY + water.CurrentY, s.SwimAcceleration * Dt)
        : Math.Clamp(slowed.Y + (tuning.Gravity * s.WaterGravity + water.CurrentY * 3) * Dt, -s.SwimSpeedY, s.SwimSpeedY);
      float vx = Toward(slowed.X, x * (s.Swim ? s.SwimSpeedX : s.SwimSpeedX / 2) + water.CurrentX,
        s.SwimAcceleration * Dt);
      return Move(motor, scene, new(vx + motor.Wind * Dt, vy), true);
    }
    if (Mode is "swim" or "climb") Mode = "normal";

    if (Mode != "charge" && (Mode == "slam" || !motor.Grounded && !restricted && s.Slam && traversal && down)) {
      Mode = "slam";
      SlamStep = true;
      Move(motor, scene, new(motor.Velocity.X, s.SlamSpeed));
      if (motor.Grounded) {
        SlamLanding = motor.Support;
        Mode = "slamRecovery";
        remaining = s.SlamRecovery;
      }
      return true;
    }
    if (Mode == "slamRecovery" && motor.Grounded && remaining > 0) {
      remaining--;
      return Move(motor, scene, new(0, tuning.Gravity * Dt), true);
    }

    if (Mode == "charge" && ChargeTicks == 0) Mode = "normal";
    if (Mode == "charge" || !restricted && s.Charge && motor.Grounded && down && traversal) {
      if (!motor.Grounded || restricted || jump || !specialHeld && !released.HasFlag(Actions.Traversal) && !traversal) {
        CancelInput();
        Mode = "normal";
      } else if (released.HasFlag(Actions.Traversal) || traversal && !specialHeld) {
        float power = s.ChargeMin + (s.ChargeMax - s.ChargeMin) * ChargeTicks / s.ChargeTicks;
        CancelInput();
        Mode = "normal";
        motor.TraversalJump(scene, -power, tuning, false, held);
        return true;
      } else {
        Mode = "charge";
        ChargeTicks = Math.Min(s.ChargeTicks, ChargeTicks + 1);
        return Move(motor, scene, new(0, tuning.Gravity * Dt), true);
      }
    }

    if (Mode is ("dash" or "slide") && motor.Character?.Loadout is not null && !motor.AbilityAllowed(AbilityAction.Dash)) CancelMotion();
    if (Mode is ("dash" or "slide") && (jump || remaining == 0)) Mode = "normal";
    bool startingDash = false;
    if (Mode is not ("dash" or "slide") && !jump && !restricted && pressed.HasFlag(Actions.Dash) && Cooldown == 0 &&
        (!motor.IsCrouched || motor.Grounded && down && s.Slide) &&
        (motor.Grounded ? s.GroundDash : Dashes > 0) &&
        motor.UseAbility(AbilityAction.Dash, probe: true)) {
      startingDash = true;
      bool slide = motor.Grounded && down && s.Slide;
      Mode = slide ? "slide" : "dash";
      remaining = slide ? s.SlideTicks : s.DashTicks;
      dashDirection = DashDirection(motor, s, x, y, slide);
      motor.Velocity = dashDirection * s.DashSpeed;
    }
    if (Mode is "dash" or "slide") {
      bool slide = Mode == "slide";
      bool wasGrounded = motor.Grounded;
      Vector2 before = motor.Feet;
      remaining--;
      if (!slide && s.DashSteer && (x != 0 || y != 0))
        dashDirection = DashDirection(motor, s, x, y, false);
      Vector2 velocity = slide
        ? new(Toward(motor.Velocity.X, 0, s.SlideDecay * Dt), motor.Velocity.Y + tuning.Gravity * Dt)
        : dashDirection * s.DashSpeed + new Vector2(0, tuning.Gravity * s.DashGravity * Dt * (s.DashTicks - remaining));
      Move(motor, scene, velocity + new Vector2(motor.Wind * Dt, 0), slide);
      bool blocked = motor.WallNormal != Vector2.Zero || motor.CeilingNormal != Vector2.Zero ||
        velocity.Y > 0 && motor.Grounded && !wasGrounded && !slide || velocity.X != 0 && motor.Velocity.X == 0;
      if (startingDash && (motor.Character is null && motor.LocalResources is null ||
          Vector2.Dot(motor.Feet - before, dashDirection) > 0.01f)) {
        if (!wasGrounded && !motor.Grounded) Dashes--;
        Cooldown = s.DashCooldown;
        motor.UseAbility(AbilityAction.Dash);
      }
      if (blocked) {
        Mode = "normal";
        Rejected = "Dash obstruction";
      }
      return true;
    }

    bool wasFlying = Mode == "flight";
    Mode = "normal";
    if (SteeringLock > 0) {
      Mode = "wallJump";
      SteeringLock--;
      return Move(motor, scene, new(motor.Velocity.X, Math.Min(tuning.FallSpeed, motor.Velocity.Y + tuning.Gravity * Dt)));
    }

    // Normal support, coyote and buffered landing jumps retain the original motor path.
    if (!motor.Grounded && !restricted && !motor.IsCrouched && wallCooldown == 0 &&
        !(jump && motor.CanUseGroundJump)) {
      int side = x == 0 ? motor.Facing : x;
      if (s.Ledge && motor.Velocity.Y >= 0 && (s.AutoLedge || x != 0) && TryHang(motor, scene, side))
        return true;
      int wall = scene.TraversalWall(motor, side) ? side :
        !s.WallHold && scene.TraversalWall(motor, -side) ? -side : 0;
      if (wall != 0 && (!s.WallHold || x == wall)) {
        if (s.RefillOnWall && wallDirection != wall) Refill();
        wallDirection = wall;
        if (jump && s.WallJump) {
          Mode = "wallJump";
          SteeringLock = s.WallLock;
          wallCooldown = s.WallCooldown;
          motor.Look(-wall);
          motor.SpecialImpulse(new(-wall * s.WallJumpX, -s.WallJumpY));
          return Move(motor, scene, motor.Velocity);
        }
        if (s.WallSlide && motor.Velocity.Y >= 0) {
          Mode = "wallSlide";
          if (!jump || Jumps == 0)
            return Move(motor, scene, new(wall, Math.Min(s.WallFall, motor.Velocity.Y + tuning.Gravity * Dt)));
        }
      }
    }
    if (motor.Grounded) wallDirection = 0;

    if (jump && !motor.CanUseGroundJump && !restricted && Jumps > 0) {
      Jumps--;
      motor.TraversalJump(scene, -s.AirJumpSpeed, tuning, s.AirJumpVariable, held);
      return true;
    }

    if (!jump && !motor.Grounded && !restricted && specialHeld && !motor.IsCrouched) {
      if (s.Flight && FlightCooldown == 0 && (s.UnlimitedFlight || FlightRemaining > 0) && (x != 0 || y != 0) &&
          motor.UseAbility(AbilityAction.Flight, continuing: wasFlying)) {
        Mode = "flight";
        if (!s.UnlimitedFlight && --FlightRemaining == 0) FlightCooldown = s.FlightCooldown;
        Vector2 target = Vector2.Normalize(new(x, y)) * s.FlightSpeed;
        return Move(motor, scene, new(Toward(motor.Velocity.X, target.X, s.FlightAcceleration * Dt),
          Toward(motor.Velocity.Y, target.Y, s.FlightAcceleration * Dt)));
      }
      if (motor.Character?.PendingReturn != true && s.Hover && HoverRemaining > 0) {
        Mode = "hover";
        HoverRemaining--;
        return Move(motor, scene, new(Toward(motor.Velocity.X, x * tuning.WalkSpeed, tuning.Acceleration * Dt), 0));
      }
      if (motor.Character?.PendingReturn != true && s.Glide && motor.Velocity.Y >= 0) {
        Mode = "glide";
        return Move(motor, scene, new(Toward(motor.Velocity.X, x * tuning.RunSpeed,
          tuning.Acceleration * s.GlideControl * Dt) + motor.Wind * Dt,
          Math.Min(s.GlideFall, motor.Velocity.Y + tuning.Gravity * s.GlideGravity * Dt)));
      }
    }

    if (motor.IsCrouched) {
      Mode = "crouch";
      // Keep the original jump buffer and one-way drop semantics, but require room to jump from a low tunnel.
      if (Rejected is not null) {
        pressed &= ~Actions.Jump;
        motor.ClearJumpBuffer();
      }
    }
    return false;
  }

  private static int Axis(Actions held, Actions negative, Actions positive) =>
    (held.HasFlag(positive) ? 1 : 0) - (held.HasFlag(negative) ? 1 : 0);

  private static Vector2 DashDirection(Motor motor, TraversalSettings settings, int x, int y, bool slide) {
    if (!settings.EightWayDash || slide) y = 0;
    if (x == 0 && y == 0) x = motor.Facing;
    return Vector2.Normalize(new(x, y));
  }

  private static float Toward(float from, float to, float amount) => from + Math.Clamp(to - from, -amount, amount);

  private bool TryHang(Motor motor, SceneInstance scene, int side) {
    var body = motor.Collider;
    foreach (Shape shape in scene.Definition.Geometry.Where(s => s.Surface == Surface.Solid && s.Traversable)
        .OrderBy(s => s.Id, StringComparer.Ordinal)) {
      float edge = side > 0 ? shape.Bounds.X : shape.Bounds.Right;
      float gap = (edge - (side > 0 ? body.Right : body.X)) * side;
      float height = shape.Bounds.Y - body.Y;
      if (gap < -0.001f || gap > Settings.LedgeReach || height < 0 || height > Settings.LedgeHeight ||
          shape.Bounds.Bottom <= body.Y + Math.Min(24, body.Height / 2) ||
          shape.Bounds.Width < body.Width / 2 + 2) continue;
      Vector2 hang = new(edge - side * (body.Width / 2 + 0.01f), shape.Bounds.Y + motor.Size.Y * 0.55f);
      Vector2 lift = new(hang.X, shape.Bounds.Y);
      Vector2 end = new(edge + side * (body.Width / 2 + 1), lift.Y);
      if (!scene.CanTransport(motor, hang - motor.Feet, "") ||
          !scene.TraversalPath(motor, hang, lift) || !scene.TraversalPath(motor, lift, end)) {
        Rejected = "Ledge clearance";
        continue;
      }
      motor.SpecialImpulse(Vector2.Zero);
      motor.Feet = hang;
      motor.WallNormal = motor.CeilingNormal = Vector2.Zero;
      ledge = shape;
      ledgeFacing = side;
      motor.Look(side);
      mantleStart = hang;
      mantleEnd = end;
      Mode = "hang";
      return true;
    }
    return false;
  }

  private bool TryMantle(Motor motor, SceneInstance scene, bool jump, int y) {
    if (jump || y > 0) {
      ledge = null;
      wallCooldown = Math.Max(4, Settings.WallCooldown);
      Mode = "normal";
      if (jump) {
        motor.Look(-ledgeFacing);
        motor.SpecialImpulse(new(-ledgeFacing * Settings.WallJumpX, -Settings.WallJumpY));
        return Move(motor, scene, motor.Velocity);
      }
      return false;
    }
    if (Mode == "hang" && y == 0) {
      motor.Velocity = Vector2.Zero;
      return true;
    }
    if (Mode == "hang") {
      Mode = "mantle";
      remaining = Settings.MantleTicks;
    }
    int riseTicks = Settings.MantleTicks / 2;
    int elapsed = Settings.MantleTicks - --remaining;
    Vector2 corner = new(mantleStart.X, mantleEnd.Y);
    Vector2 next = elapsed <= riseTicks
      ? Vector2.Lerp(mantleStart, corner, (float)elapsed / riseTicks)
      : Vector2.Lerp(corner, mantleEnd, (float)(elapsed - riseTicks) / (Settings.MantleTicks - riseTicks));
    if (!scene.CanTransport(motor, next - motor.Feet, "")) {
      Rejected = "Mantle obstruction";
      ledge = null;
      Mode = "normal";
      wallCooldown = Math.Max(4, Settings.WallCooldown);
      return false;
    }
    motor.Feet = next;
    motor.Velocity = Vector2.Zero;
    if (remaining == 0) {
      ledge = null;
      Mode = "normal";
      scene.Move(motor, Dt);
      if (motor.Grounded) Refill();
    }
    return true;
  }
}
