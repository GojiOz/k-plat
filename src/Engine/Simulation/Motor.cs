using System.Numerics;

namespace KPlat.Engine;

public sealed class Motor(Vector2 entry, Vector2 size) {
  public Vector2 Feet { get; internal set; } = entry;
  public Vector2 Velocity { get; internal set; }
  public Vector2 Size { get; } = size;
  public Box Collider => new(Feet.X - Size.X / 2, Feet.Y - Size.Y, Size.X, Size.Y);
  public Shape? Support { get; internal set; }
  public Shape? IgnoredPlatform { get; internal set; }
  public bool Grounded => Support is not null;
  public Vector2 WallNormal { get; internal set; }
  public Vector2 CeilingNormal { get; internal set; }
  public float CoyoteRemaining { get; private set; }
  public float BufferRemaining { get; private set; }
  public int Facing { get; private set; } = 1;
  public float Belt { get; private set; }
  public float Traction { get; private set; } = 1;
  public float Wind { get; private set; }
  private float holdRemaining;
  private bool lostSupport;
  private bool holdingJump;

  private static float Approach(float current, float target, float step) =>
    current + Math.Clamp(target - current, -step, step);

  private static float Countdown(float value, float dt) => value <= dt + 0.000001f ? 0 : value - dt;

  internal void Impulse(Vector2 velocity) {
    Velocity = velocity;
    Support = null;
    CoyoteRemaining = BufferRemaining = holdRemaining = 0;
    holdingJump = false;
  }

  internal void LoseSupport() {
    lostSupport |= Grounded;
    Support = null;
  }

  public void Tick(SceneInstance scene, Tuning tuning, Actions held, Actions pressed) {
    const float dt = (float)FixedStep.Seconds;
    bool freshJump = pressed.HasFlag(Actions.Jump);
    bool jumpDown = held.HasFlag(Actions.Jump);
    if (freshJump) BufferRemaining = tuning.Buffer;
    if (Grounded || lostSupport) CoyoteRemaining = tuning.Coyote;
    if (lostSupport && !Grounded && tuning.Coyote == 0) CoyoteRemaining = 0;

    if (freshJump && held.HasFlag(Actions.Down) && Support?.Surface == Surface.OneWay) {
      IgnoredPlatform = Support;
      Support = null;
      CoyoteRemaining = BufferRemaining = 0;
    } else if ((freshJump || BufferRemaining > 0) && (Grounded || CoyoteRemaining > 0)) {
      Velocity = Velocity with { Y = -tuning.JumpSpeed };
      holdingJump = true;
      holdRemaining = tuning.HoldTime;
      Support = null;
      CoyoteRemaining = BufferRemaining = 0;
    }

    if (!jumpDown && holdingJump) {
      Velocity = Velocity with { Y = Math.Max(Velocity.Y, -tuning.ReleaseSpeed) };
      holdingJump = false;
    }
    float gravity = holdingJump && holdRemaining > 0 && Velocity.Y < 0 ? tuning.HoldGravity : 1;
    int direction = (held.HasFlag(Actions.Right) ? 1 : 0) - (held.HasFlag(Actions.Left) ? 1 : 0);
    if (direction != 0) Facing = direction;
    float speed = held.HasFlag(Actions.Run) ? tuning.RunSpeed : tuning.WalkSpeed;
    float rate = direction == 0 ? tuning.Deceleration : tuning.Acceleration;
    (Belt, Traction, Wind) = scene.Environment?.SurfaceFor(this) ?? (0f, 1f, 0f);
    rate *= Grounded ? Traction : tuning.AirControl;
    Velocity = new(Math.Clamp(Approach(Velocity.X, direction * speed, rate * dt) + Wind * dt, -2400, 2400),
      Math.Min(tuning.FallSpeed, Velocity.Y + tuning.Gravity * gravity * dt));
    bool wasGrounded = Grounded || lostSupport;
    lostSupport = false;
    scene.Move(this, dt, Belt);
    if (!Grounded && !wasGrounded) CoyoteRemaining = Countdown(CoyoteRemaining, dt);
    if (!freshJump) BufferRemaining = Countdown(BufferRemaining, dt);
    holdRemaining = Countdown(holdRemaining, dt);
    if (Grounded || CeilingNormal != Vector2.Zero) holdingJump = false;
  }
}
