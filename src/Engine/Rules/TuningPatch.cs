namespace KPlat.Engine;

public sealed record TuningPatch(float? Acceleration = null, float? Deceleration = null,
  float? WalkSpeed = null, float? RunSpeed = null, float? Gravity = null, float? JumpSpeed = null,
  float? HoldGravity = null, float? HoldTime = null, float? ReleaseSpeed = null, float? FallSpeed = null,
  float? AirControl = null, float? Coyote = null, float? Buffer = null);
