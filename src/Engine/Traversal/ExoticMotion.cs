using System.Numerics;

namespace KPlat.Engine;

public sealed class ExoticMotion(TraversalSettings settings) {
  public int GravitySign { get; private set; } = 1;
  public GravityZone? Zone { get; private set; }
  public GrapplePoint? Candidate { get; private set; }
  public GrapplePoint? Occluded { get; private set; }
  public GrapplePoint? Anchor { get; private set; }
  public Vector2 AnchorPosition { get; private set; }
  public Vector2 AnchorDelta { get; private set; }
  public bool Swinging { get; private set; }
  public float RopeLength { get; private set; }
  public float Slack { get; private set; }
  public float Correction { get; private set; }
  public Shape? Face { get; private set; }
  public Vector2 Normal { get; private set; }
  public Vector2 Tangent => Normal.X == 0 ? Vector2.UnitX : Vector2.UnitY;
  public string? Rejected { get; private set; }
  public string? Corner { get; private set; }
  public int GrappleCooldown { get; private set; }
  public int FlipCooldown { get; private set; }
  public int SurfaceCooldown { get; private set; }
  public int GrappleUsed { get; private set; }
  public int FlipsUsed { get; private set; }
  public int SurfacesUsed { get; private set; }
  public int AttachedTicks { get; private set; }
  public int SurfaceLock { get; private set; }
  public bool BlocksPhysical => GravitySign < 0 || Anchor is not null || Face is not null || SurfaceLock > 0;
  public string? Mode => Anchor is not null ? Swinging ? "swing" : "pull" :
    Face is not null ? "surfaceCrawl" : GravitySign < 0 ? "inverted" : null;
  private const float Dt = (float)FixedStep.Seconds;
  private const float Contact = 0.002f;
  private bool initialized;
  private int returnSign = settings.GravityStartsUp ? -1 : 1;

  internal void Advance(Motor motor) {
    GrappleCooldown = Math.Max(0, GrappleCooldown - 1);
    FlipCooldown = Math.Max(0, FlipCooldown - 1);
    SurfaceCooldown = Math.Max(0, SurfaceCooldown - 1);
    if (motor.Grounded && Anchor is null && Face is null && motor.Locomotion?.Mode is not ("swim" or "climb")) {
      if (settings.GrappleRecharge) GrappleUsed = 0;
      FlipsUsed = SurfacesUsed = 0;
    }
    Rejected = Corner = null;
    Candidate = Occluded = null;
    Correction = 0;
  }

  public Vector2 AttachPoint(Motor motor) => motor.Center +
    new Vector2(settings.GrappleAttachX * motor.Size.X, settings.GrappleAttachY * motor.Size.Y);

  private static int Axis(Actions held, Actions negative, Actions positive) =>
    (held.HasFlag(positive) ? 1 : 0) - (held.HasFlag(negative) ? 1 : 0);

  internal void Cancel() {
    if (Anchor is not null) ReleaseGrapple("Interrupted");
    if (Face is not null) ReleaseFace("Interrupted");
    SurfaceLock = 0;
  }

  private bool Crawl(Motor motor, SceneInstance scene, Vector2 direction, bool jump, bool toggle) {
    if (Face is not Shape face) return false;
    if (!AtFace(motor.Collider, face.Bounds, Normal) || toggle || jump ||
        settings.SurfaceTicks > 0 && AttachedTicks >= settings.SurfaceTicks) {
      Vector2 outward = Normal;
      ReleaseFace(jump ? "Surface jump" : toggle ? "Surface release" : "Surface contact ended");
      if (!jump) {
        if (toggle) scene.MoveTraversal(motor, motor.Velocity);
        return toggle;
      }
      motor.SpecialImpulse(outward * settings.SurfaceJump);
      SurfaceLock = settings.SurfaceLock;
      scene.Move(motor, Dt);
      return true;
    }

    AttachedTicks++;
    Vector2 tangent = Tangent;
    float input = Vector2.Dot(direction, tangent);
    Vector2 motion = tangent * input * settings.SurfaceSpeed * Dt;
    scene.MoveTraversal(motor, motion / Dt);
    if (motor.Grounded) {
      ReleaseFace("Floor support");
      return true;
    }
    if (input != 0 && TryFace(motor, scene, -tangent * input, Contact, out var next, out _, out _) && Connected(face.Bounds, next!.Bounds)) {
      Corner = $"{face.Id} -> {next!.Id}";
      Face = next;
      Normal = -tangent * input;
    }
    if (Face is { } current && !AtFace(motor.Collider, current.Bounds, Normal))
      ReleaseFace("Surface edge");
    return true;
  }

  private static bool AtFace(Box actor, Box solid, Vector2 normal) =>
    Math.Abs(FaceGap(actor, solid, normal)) <= Contact && FaceOverlap(actor, solid, normal);

  private static bool Connected(Box a, Box b) =>
    a.X <= b.Right && b.X <= a.Right && a.Y <= b.Bottom && b.Y <= a.Bottom;

  private static float FaceGap(Box body, Box wall, Vector2 normal) => normal.X switch {
    > 0 => body.X - wall.Right,
    < 0 => wall.X - body.Right,
    _ => body.Y - wall.Bottom
  };

  private static bool FaceOverlap(Box body, Box wall, Vector2 normal) => normal.X == 0 ?
    wall.OverlapsX(body.X, body.Right) : wall.OverlapsY(body.Y, body.Bottom);

  private bool Flip(Motor motor, SceneInstance scene, int sign, bool restricted) {
    if (sign == GravitySign) return true;
    if (restricted || motor.IsCrouched && !scene.CanStand(motor)) {
      Rejected = "Gravity change requires standing clearance and free hands";
      return false;
    }
    motor.StanceHeight = 0;
    motor.Locomotion!.CancelMotion();
    GravitySign = sign;
    Vector2 velocity = motor.Velocity;
    velocity.Y = settings.FlipVelocity switch {
      "reflect" => -velocity.Y,
      "clear" => 0,
      _ => velocity.Y
    };
    motor.ChangeGravity(velocity);
    return true;
  }

  private bool Grapple(Motor motor, SceneInstance scene, Tuning tuning, Vector2 input, bool release) {
    if (Anchor is not { } point) return false;
    if (release || !motor.AbilityAllowed(AbilityAction.Grapple) || settings.GrappleTicks > 0 && AttachedTicks >= settings.GrappleTicks ||
        scene.GrapplePosition(point) is not Vector2 current ||
        !scene.GrappleVisible(motor, AttachPoint(motor), current)) {
      ReleaseGrapple(release ? "Grapple released" : "Anchor obstructed, unavailable or expired");
      scene.MoveTraversal(motor, motor.Velocity);
      return true;
    }
    AnchorDelta = current - AnchorPosition;
    if (AnchorDelta.LengthSquared() > 41 * 41) {
      ReleaseGrapple("Anchor repositioned");
      scene.MoveTraversal(motor, motor.Velocity);
      return true;
    }
    AnchorPosition = current;
    AttachedTicks++;
    Vector2 inward = current - AttachPoint(motor);
    float distance = inward.Length();
    Vector2 radial = distance > Contact ? -inward / distance : Vector2.UnitY;
    if (!Swinging) {
      if (distance <= settings.PullStop + Contact) {
        if (settings.PullAutoRelease) ReleaseGrapple("Pull reached stop distance");
        motor.Velocity = Vector2.Zero;
        return true;
      }
      Vector2 velocity = motor.Velocity - radial * settings.PullAcceleration * Dt;
      float limit = Math.Min(settings.PullSpeed, (distance - settings.PullStop) / Dt);
      if (velocity.LengthSquared() > limit * limit) velocity = Vector2.Normalize(velocity) * limit;
      scene.MoveTraversal(motor, velocity);
      if (!scene.GrappleVisible(motor, AttachPoint(motor), current) ||
          (motor.WallNormal != Vector2.Zero || motor.CeilingNormal != Vector2.Zero ||
            motor.Grounded && velocity.Y > 0)) ReleaseGrapple("Pull obstruction");
      else if ((current - AttachPoint(motor)).Length() <= settings.PullStop + Contact && settings.PullAutoRelease)
        ReleaseGrapple("Pull reached stop distance");
      return true;
    }

    RopeLength = Math.Clamp(RopeLength + input.Y * settings.RopeReelSpeed * Dt, settings.RopeMin, settings.RopeMax);
    Vector2 anchorVelocity = AnchorDelta / Dt;
    Vector2 relative = motor.Velocity - anchorVelocity + new Vector2(0, tuning.Gravity * settings.RopeGravity * Dt);
    Vector2 tangent = new(radial.Y, -radial.X);
    float tangentialSpeed = Vector2.Dot(relative, tangent) + input.X * tangent.X * settings.RopePump * Dt;
    float radialSpeed = Math.Clamp(Vector2.Dot(relative, radial), -2400, 2400);
    relative = radial * radialSpeed + tangent * Math.Clamp(tangentialSpeed, -settings.RopeTangentCap, settings.RopeTangentCap);
    scene.MoveTraversal(motor, relative + anchorVelocity);

    Vector2 offset = AttachPoint(motor) - current;
    distance = offset.Length();
    Slack = RopeLength - distance;
    if (Slack < -Contact) {
      radial = offset / distance;
      Correction = -Slack;
      if (Correction > 96 || !scene.TraversalPath(motor, motor.Feet, motor.Feet - radial * Correction)) {
        ReleaseGrapple("Rope correction blocked");
        return true;
      }
      Vector2 destination = motor.Feet - radial * Correction;
      Vector2 velocity = motor.Velocity;
      scene.MoveTraversal(motor, (destination - motor.Feet) / Dt);
      if (Vector2.DistanceSquared(motor.Feet, destination) > Contact * Contact) {
        ReleaseGrapple("Rope correction hit terrain");
        return true;
      }
      motor.Velocity = velocity;
      Slack = RopeLength - Vector2.Distance(AttachPoint(motor), current);
    }
    if (Slack <= Contact) {
      radial = Vector2.Normalize(AttachPoint(motor) - current);
      relative = motor.Velocity - anchorVelocity;
      motor.Velocity -= radial * Math.Max(0, Vector2.Dot(relative, radial));
    }
    if (!scene.GrappleVisible(motor, AttachPoint(motor), current)) ReleaseGrapple("Rope occluded");
    return true;
  }

  internal void Initialize() {
    if (initialized) return;
    initialized = true;
    GravitySign = settings.GravityStartsUp ? -1 : 1;
  }

  internal void InitializeZone(Motor motor, SceneInstance scene) {
    if (!settings.GravityZones || scene.Definition.Traversal is not { } traversal) return;
    Zone = traversal.GravityZones.FirstOrDefault(z => z.Area.Overlaps(new(motor.Center.X, motor.Center.Y, 0, 0)));
    if (Zone is null) return;
    returnSign = GravitySign;
    Flip(motor, scene, Zone.Up ? -1 : 1, false);
  }

  private void ReleaseFace(string reason) {
    Face = null;
    Normal = Vector2.Zero;
    AttachedTicks = 0;
    SurfaceCooldown = settings.SurfaceCooldown + 1;
    Rejected = reason;
  }

  internal void InheritFormLimits(ExoticMotion? old, bool grounded) {
    GrappleCooldown = old?.GrappleCooldown ?? 0;
    if (!grounded && settings.GrappleUses > 0) GrappleUsed = settings.GrappleUses;
  }

  internal void InheritPartyLimits(ExoticMotion old, bool grounded) {
    if (grounded) GrappleUsed = Math.Min(settings.GrappleUses, old.GrappleUsed);
  }

  private void ReleaseGrapple(string reason) {
    Anchor = null;
    AttachedTicks = 0;
    GrappleCooldown = settings.GrappleCooldown + 1;
    Rejected = reason;
  }

  internal bool Step(Motor motor, SceneInstance scene, Tuning tuning, Actions held, ref Actions pressed,
    bool conventional, bool restricted) {
    Advance(motor);
    Vector2 direction = new(Axis(held, Actions.Left, Actions.Right), Axis(held, Actions.Up, Actions.Down));
    bool flip = pressed.HasFlag(Actions.GravityFlip);
    bool grapple = pressed.HasFlag(Actions.Grapple);
    bool surface = pressed.HasFlag(Actions.Traversal);
    bool jump = pressed.HasFlag(Actions.Jump);
    bool drop = jump && direction.Y > 0 && motor.Support?.Surface == Surface.OneWay;
    restricted |= scene.Physical?.Target(motor) is not null && scene.Physical.Excluded(motor);

    if (settings.GravityZones) {
      var center = motor.Center;
      var zone = scene.Definition.Traversal!.GravityZones.FirstOrDefault(z => {
        float margin = z == Zone ? 2 : 0;
        return center.X >= z.Area.X - margin && center.X < z.Area.Right + margin &&
          center.Y >= z.Area.Y - margin && center.Y < z.Area.Bottom + margin;
      });
      if (zone != Zone) {
        int before = Zone?.ReturnOnExit == true ? returnSign : GravitySign;
        if (Flip(motor, scene, zone is null ? before : zone.Up ? -1 : 1, restricted)) {
          Zone = zone;
          returnSign = before;
          pressed &= ~(Actions.Jump | Actions.Dash | Actions.Traversal | Actions.Grapple);
          jump = grapple = surface = false;
        }
      }
    }
    if (flip && !drop) {
      if (!settings.GravityFlip || restricted || Zone is not null || Anchor is not null || Face is not null ||
          conventional || FlipCooldown != 0 || settings.FlipUses > 0 && FlipsUsed >= settings.FlipUses)
        Rejected = "Gravity flip unavailable in current state";
      else if (Flip(motor, scene, -GravitySign, restricted)) {
        FlipsUsed++;
        FlipCooldown = settings.FlipCooldown + 1;
        pressed &= ~(Actions.Jump | Actions.Dash | Actions.Traversal | Actions.Grapple);
        jump = grapple = surface = false;
      }
    }

    if (SurfaceLock > 0) {
      SurfaceLock--;
      scene.MoveTraversal(motor, motor.Velocity with { Y = Math.Min(tuning.FallSpeed, motor.Velocity.Y + tuning.Gravity * Dt) });
      return true;
    }
    if (GravitySign < 0) {
      if (surface || grapple || pressed.HasFlag(Actions.Dash)) Rejected = "Special movement requires downward gravity";
      return false;
    }
    if (Anchor is not null) return Grapple(motor, scene, tuning, direction, grapple || jump);
    if (Face is not null) {
      if (Crawl(motor, scene, direction, jump, surface)) return true;
      return false;
    }
    if (direction.X != 0) motor.Look((int)direction.X);
    bool swing = settings.GrappleSwing && (!settings.GrapplePull || !held.HasFlag(Actions.Run));
    if (settings.GrapplePull || settings.GrappleSwing) {
      Vector2 aim = direction == Vector2.Zero ?
        settings.GrappleNeutralUp ? -Vector2.UnitY : new(motor.Facing, 0) : Vector2.Normalize(direction);
      Candidate = Target(motor, scene, aim, swing);
    }

    if (grapple && !drop) {
      if (Candidate is not { } point || restricted || conventional || motor.IsCrouched ||
          GrappleCooldown != 0 || settings.GrappleUses > 0 && GrappleUsed >= settings.GrappleUses ||
          !motor.UseAbility(AbilityAction.Grapple, probe: true)) {
        Rejected ??= "Grapple unavailable in current state";
      } else {
        AnchorPosition = scene.GrapplePosition(point)!.Value;
        bool costed = motor.HasAbilityBinding(AbilityAction.Grapple);
        if (costed && !swing && Vector2.Distance(AttachPoint(motor), AnchorPosition) <= settings.PullStop + Contact) {
          Rejected = "Anchor is inside pull stop distance";
          return false;
        }
        var feet = motor.Feet;
        AnchorDelta = Vector2.Zero;
        RopeLength = settings.RopeInitial == 0
          ? Math.Clamp(Vector2.Distance(AttachPoint(motor), AnchorPosition), settings.RopeMin, settings.RopeMax)
          : settings.RopeInitial;
        Swinging = swing;
        Anchor = point;
        GrappleUsed++;
        motor.SpecialImpulse(motor.Velocity);
        bool moved = Grapple(motor, scene, tuning, direction with { Y = 0 }, false);
        if (costed && Anchor is null && motor.Feet == feet) {
          GrappleUsed--;
          GrappleCooldown = 0;
        } else {
          motor.UseAbility(AbilityAction.Grapple);
        }
        return moved;
      }
    }

    if (surface && settings.SurfaceCrawl && !drop) {
      if (!restricted && !conventional && !motor.IsCrouched && SurfaceCooldown == 0 &&
          (settings.SurfaceUses == 0 || SurfacesUsed < settings.SurfaceUses) &&
          TryFace(motor, scene, null, settings.SurfaceReach, out var face, out var normal, out var delta)) {
        motor.SpecialImpulse(Vector2.Zero);
        scene.MoveTraversal(motor, delta / Dt);
        if (!AtFace(motor.Collider, face!.Bounds, normal)) {
          Rejected = "Surface contact blocked";
          return true;
        }
        motor.Support = null;
        Face = face;
        Normal = normal;
        SurfacesUsed++;
        return true;
      }
      Rejected = "Surface unavailable or obstructed";
      pressed &= ~Actions.Traversal;
    }
    return false;
  }

  private GrapplePoint? Target(Motor motor, SceneInstance scene, Vector2 aim, bool swing) {
    Vector2 from = AttachPoint(motor);
    var choices = scene.Definition.Traversal!.GrapplePoints
      .Where(p => (p.Mode is null || p.Mode == (swing ? "swing" : "pull")) &&
        (p.Tag is null || p.Tag == settings.GrappleTag))
      .Select(p => (Point: p, Position: scene.GrapplePosition(p)))
      .Where(p => p.Position.HasValue)
      .Select(p => (p.Point, Position: p.Position!.Value, Gap: p.Position.Value - from))
      .Where(p => p.Gap.LengthSquared() > Contact && p.Gap.LengthSquared() <= settings.GrappleRange * settings.GrappleRange &&
        (swing || p.Gap.Length() > settings.PullStop) &&
        (!swing || p.Gap.Length() <= (settings.RopeInitial == 0 ? settings.RopeMax : settings.RopeInitial) + 64))
      .Select(p => (p.Point, p.Position, Distance: p.Gap.LengthSquared(), Aim: Vector2.Dot(Vector2.Normalize(p.Gap), aim)))
      .Where(p => p.Aim >= settings.GrappleAimCos)
      .OrderByDescending(p => p.Aim).ThenBy(p => p.Distance).ThenBy(p => p.Point.Id, StringComparer.Ordinal)
      .Select(p => (p.Point, Visible: scene.GrappleVisible(motor, from, p.Position)));
    foreach (var choice in choices) {
      if (choice.Visible) return choice.Point;
      Occluded ??= choice.Point;
    }
    return null;
  }

  private bool TryFace(Motor motor, SceneInstance scene, Vector2? required, float reach,
    out Shape? face, out Vector2 normal, out Vector2 delta) {
    face = null;
    normal = delta = Vector2.Zero;
    Vector2[] normals = [-Vector2.UnitX, Vector2.UnitX, Vector2.UnitY];
    Box body = motor.Collider;
    float nearest = reach;
    foreach (Shape shape in scene.Definition.Geometry.OrderBy(s => s.Id, StringComparer.Ordinal)) {
      if (!shape.Traversable || shape.Surface != Surface.Solid) continue;
      foreach (Vector2 direction in normals) {
        if (required.HasValue && direction != required ||
            (direction.X == 0 ? !settings.CrawlCeiling : !settings.CrawlWalls) ||
            !FaceOverlap(body, shape.Bounds, direction)) continue;
        float gap = FaceGap(body, shape.Bounds, direction);
        if (gap < -Contact || gap > nearest || face is not null && gap == nearest) continue;
        Vector2 move = -direction * Math.Max(0, gap);
        if (!scene.TraversalPath(motor, motor.Feet, motor.Feet + move)) continue;
        (face, normal, delta, nearest) = (shape, direction, move, gap);
      }
    }
    return face is not null;
  }
}
