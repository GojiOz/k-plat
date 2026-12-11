using System.Numerics;

namespace KPlat.Engine;

public sealed class Motor(Vector2 entry, Vector2 size, TraversalSettings? traversal = null) {
  public Vector2 Feet { get; internal set; } = entry;
  public Vector2 Velocity { get; internal set; }
  public Vector2 Size { get; } = size;
  public Locomotion? Locomotion { get; } = traversal is null ? null : new(traversal);
  internal CharacterRun? Character { get; set; }
  internal PhysicalSettings? CharacterPhysical { get; set; }
  private Dictionary<AbilityAction, string>? localActions;
  public AbilityResources? LocalResources { get; private set; }
  internal float StanceHeight { get; set; }
  public bool IsCrouched => StanceHeight > 0;
  internal bool CanUseGroundJump => Grounded || CoyoteRemaining > 0;
  public Box Collider => new(Feet.X - Size.X / 2, Feet.Y - Height, Size.X, Height);
  private float Height => IsCrouched ? StanceHeight : Size.Y;
  public Vector2 Center => new(Feet.X, Feet.Y - Height / 2);
  public int GravitySign => Locomotion?.Exotic.GravitySign ?? 1;
  public Vector2 SupportNormal => Locomotion?.Exotic.Face is not null ? Locomotion.Exotic.Normal :
    Support is null ? Vector2.Zero : GravitySign < 0 ? Vector2.UnitY : Support.Normal;
  public Shape? Support { get; internal set; }
  public Shape? IgnoredPlatform => drops.Count == 0 ? null : drops[^1].Platform;
  public IEnumerable<string> IgnoredPlatformIds => drops.SelectMany(drop => drop.Ids);
  public bool Grounded => Support is not null;
  public Vector2 WallNormal { get; internal set; }
  public Vector2 CeilingNormal { get; internal set; }
  public float CoyoteRemaining { get; private set; }
  public float BufferRemaining { get; private set; }
  public int Facing { get; private set; } = 1;
  public float Belt { get; private set; }
  public float Traction { get; private set; } = 1;
  public float Wind { get; private set; }
  private readonly List<OneWayDrop> drops = [];
  private float holdRemaining;
  private bool lostSupport;
  private bool holdingJump;

  private static float Approach(float current, float target, float step) =>
    current + Math.Clamp(target - current, -step, step);

  internal bool AbilityAllowed(AbilityAction action) => Character?.CanContinue(action) ?? true;

  internal void BindAbilities(AbilityLoadout loadout) {
    LocalResources = loadout.Create();
    localActions = new(loadout.Actions);
  }

  public bool Beyond(Box bounds) => Feet.Y > bounds.Bottom || GravitySign < 0 && Feet.Y < bounds.Y;

  public RestingMotorState CaptureRest(SceneInstance scene) {
    if (Support is not { } support || !scene.Definition.Geometry.Contains(support) ||
        Velocity != Vector2.Zero || BufferRemaining != 0 || holdingJump || drops.Count != 0 ||
        IsCrouched || Locomotion is not null || LocalResources is not null || Character is not null)
      throw new InvalidOperationException("Stop on stable terrain and release movement and jump before saving.");
    return new(Feet.X, Feet.Y, Facing, support.Id, CoyoteRemaining);
  }

  internal void ChangeGravity(Vector2 velocity) {
    lostSupport = false;
    drops.Clear();
    SpecialImpulse(velocity);
  }

  internal void ClearDrops(EnvironmentScene? environment) {
    if (drops.Count == 0) return;
    Box body = Collider;
    drops.RemoveAll(drop => drop.Clears(body, environment?.DropClearance(drop.Platform) ?? drop.Platform.Bounds.Y));
  }

  internal void ClearJumpBuffer() => BufferRemaining = 0;

  public void ClearJumpInput() {
    BufferRemaining = holdRemaining = 0;
    holdingJump = false;
  }

  private static float Countdown(float value, float dt) => value <= dt + 0.000001f ? 0 : value - dt;

  internal void IgnoreSupport(SceneInstance scene) {
    if (Support is { Surface: Surface.OneWay } support) drops.Add(scene.Drop(support));
    Support = null;
  }

  internal bool HasAbilityBinding(AbilityAction action) =>
    Character?.HasBinding(action) == true || localActions?.ContainsKey(action) == true;

  internal bool IgnoresPlatform(string id) {
    foreach (var drop in drops)
      if (drop.Contains(id)) return true;
    return false;
  }

  internal void Impulse(Vector2 velocity) {
    if (Locomotion is { } locomotion) {
      locomotion.CancelMotion();
      lostSupport = false;
    }
    SpecialImpulse(velocity);
  }

  internal void ResetTravelMotion() {
    drops.Clear();
    StanceHeight = 0;
    lostSupport = false;
    Locomotion?.CancelMotion();
    SpecialImpulse(Velocity);
  }

  public void RestoreRest(SceneInstance scene, RestingMotorState state, Tuning tuning) {
    Vector2 feet = new(state.X, state.Y);
    if (!float.IsFinite(state.X) || !float.IsFinite(state.Y) || state.Facing is not (1 or -1) ||
        !float.IsFinite(state.Coyote) || state.Coyote < 0 || state.Coyote > tuning.Coyote ||
        !scene.Safe(feet, Size) || Character is not null || Locomotion is not null || LocalResources is not null)
      throw new InvalidDataException("Saved motor state is outside the supported range.");
    var support = scene.Definition.Geometry.SingleOrDefault(shape => shape.Id == state.Support);
    var candidate = scene.Spawn(Size, feet);
    if (support is null || candidate.Support?.Id != support.Id)
      throw new InvalidDataException("Saved position has no matching static support.");
    Feet = feet;
    ResetTravelMotion();
    SpecialImpulse(Vector2.Zero);
    Facing = state.Facing;
    Support = support;
    WallNormal = CeilingNormal = Vector2.Zero;
    Belt = Wind = 0;
    Traction = 1;
    CoyoteRemaining = state.Coyote;
  }

  internal void SpecialImpulse(Vector2 velocity) {
    Velocity = velocity;
    Support = null;
    CoyoteRemaining = BufferRemaining = holdRemaining = 0;
    holdingJump = false;
  }

  internal void LoseSupport() {
    lostSupport |= Grounded;
    Support = null;
  }

  public Vector2 LocalPoint(Vector2 offset) {
    var normal = Locomotion?.Exotic.Normal ?? Vector2.Zero;
    if (normal.X != 0) {
      Vector2 anchor = Center - normal * (Size.X / 2);
      return anchor + new Vector2(-normal.X * offset.Y, offset.X);
    }
    return (GravitySign < 0 || normal.Y > 0)
      ? new(Feet.X + offset.X, Collider.Y - offset.Y) : Feet + offset;
  }

  public void Look(int direction) {
    if (direction is -1 or 1) Facing = direction;
  }

  internal void RefreshIgnoredPlatform(Shape next) {
    foreach (var drop in drops)
      if (drop.Platform.Id == next.Id) drop.Platform = next;
  }

  public void Tick(SceneInstance scene, Tuning tuning, Actions held, Actions pressed, Actions released = Actions.None) {
    if (Character?.PendingReturn == true) Locomotion?.CancelMotion();
    if (Character?.PendingReturn != true && Locomotion is { } locomotion && scene.Definition.Traversal?.Enabled == true) {
      locomotion.Exotic.Initialize();
      if (lostSupport && tuning.Coyote > 0) CoyoteRemaining = tuning.Coyote;
      (Belt, Traction, Wind) = scene.Environment?.SurfaceFor(this) ?? (0f, 1f, 0f);
      if (locomotion.Step(this, scene, tuning, held, ref pressed, released)) {
        CoyoteRemaining = BufferRemaining = 0;
        lostSupport = false;
        return;
      }
      if (IsCrouched) tuning = tuning with { WalkSpeed = locomotion.Settings.CrawlSpeed, RunSpeed = locomotion.Settings.CrawlSpeed };
    }
    int sign = GravitySign;
    if (sign < 0) tuning = tuning with { Gravity = tuning.Gravity * Locomotion!.Settings.InvertedGravity };
    const float dt = (float)FixedStep.Seconds;
    bool freshJump = pressed.HasFlag(Actions.Jump);
    bool jumpDown = held.HasFlag(Actions.Jump);
    if (freshJump) BufferRemaining = tuning.Buffer;
    if (Grounded || lostSupport) CoyoteRemaining = tuning.Coyote;
    if (lostSupport && !Grounded && tuning.Coyote == 0) CoyoteRemaining = 0;

    if (sign > 0 && freshJump && held.HasFlag(Actions.Down) && Support?.Surface == Surface.OneWay) {
      IgnoreSupport(scene);
      CoyoteRemaining = BufferRemaining = 0;
    } else if ((freshJump || BufferRemaining > 0) && (Grounded || CoyoteRemaining > 0)) {
      Velocity = Velocity with { Y = -sign * tuning.JumpSpeed };
      holdingJump = true;
      holdRemaining = tuning.HoldTime;
      Support = null;
      CoyoteRemaining = BufferRemaining = 0;
    }

    if (!jumpDown && holdingJump) {
      Velocity = Velocity with { Y = sign * Math.Max(sign * Velocity.Y, -tuning.ReleaseSpeed) };
      holdingJump = false;
    }
    float gravity = holdingJump && holdRemaining > 0 && Velocity.Y * sign < 0 ? tuning.HoldGravity : 1;
    int direction = (held.HasFlag(Actions.Right) ? 1 : 0) - (held.HasFlag(Actions.Left) ? 1 : 0);
    if (direction != 0) Facing = direction;
    float speed = held.HasFlag(Actions.Run) ? tuning.RunSpeed : tuning.WalkSpeed;
    float rate = direction == 0 ? tuning.Deceleration : tuning.Acceleration;
    (Belt, Traction, Wind) = scene.Environment?.SurfaceFor(this) ?? (0f, 1f, 0f);
    rate *= Grounded ? Traction : tuning.AirControl;
    Velocity = new(Math.Clamp(Approach(Velocity.X, direction * speed, rate * dt) + Wind * dt, -2400, 2400),
      sign * Math.Min(tuning.FallSpeed, sign * Velocity.Y + tuning.Gravity * gravity * dt));
    bool wasGrounded = Grounded || lostSupport;
    lostSupport = false;
    scene.Move(this, dt, Belt);
    if (!Grounded && !wasGrounded) CoyoteRemaining = Countdown(CoyoteRemaining, dt);
    if (!freshJump) BufferRemaining = Countdown(BufferRemaining, dt);
    holdRemaining = Countdown(holdRemaining, dt);
    if (Grounded || CeilingNormal != Vector2.Zero) holdingJump = false;
  }

  internal bool UseAbility(AbilityAction action, bool probe = false, bool continuing = false) {
    if (Character is { } character) return character.CanUse(action, probe, continuing);
    return localActions?.TryGetValue(action, out string? id) != true ||
      LocalResources!.TryUse(id!, action, continuing, probe);
  }

  internal void TraversalJump(SceneInstance scene, float speed, Tuning tuning, bool variable, Actions held) {
    SpecialImpulse(Velocity with { Y = speed });
    holdingJump = variable;
    holdRemaining = variable ? tuning.HoldTime : 0;
    if (variable && !held.HasFlag(Actions.Jump)) {
      Velocity = Velocity with { Y = Math.Max(Velocity.Y, -tuning.ReleaseSpeed) };
      holdingJump = false;
    }
    scene.Move(this, (float)FixedStep.Seconds);
  }
}
