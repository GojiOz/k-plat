namespace KPlat.Engine;

public sealed record Tuning(float Acceleration = 3400, float Deceleration = 4400,
  float WalkSpeed = 360, float RunSpeed = 620, float Gravity = 2200, float JumpSpeed = 840,
  float HoldGravity = 0.55f, float HoldTime = 0.18f, float ReleaseSpeed = 340, float FallSpeed = 1300,
  float AirControl = 0.65f, float Coyote = 0.10f, float Buffer = 0.12f);
