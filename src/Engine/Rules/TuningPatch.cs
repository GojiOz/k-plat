namespace KPlat.Engine;

public sealed record TuningPatch(float? Acceleration = null, float? Deceleration = null,
  float? WalkSpeed = null, float? RunSpeed = null, float? Gravity = null, float? JumpSpeed = null,
  float? HoldGravity = null, float? HoldTime = null, float? ReleaseSpeed = null, float? FallSpeed = null,
  float? AirControl = null, float? Coyote = null, float? Buffer = null) {
  public static TuningPatch Merge(TuningPatch? baseline, TuningPatch patch) {
    if (baseline is null) return patch;
    return new(patch.Acceleration ?? baseline.Acceleration, patch.Deceleration ?? baseline.Deceleration,
      patch.WalkSpeed ?? baseline.WalkSpeed, patch.RunSpeed ?? baseline.RunSpeed, patch.Gravity ?? baseline.Gravity,
      patch.JumpSpeed ?? baseline.JumpSpeed, patch.HoldGravity ?? baseline.HoldGravity, patch.HoldTime ?? baseline.HoldTime,
      patch.ReleaseSpeed ?? baseline.ReleaseSpeed, patch.FallSpeed ?? baseline.FallSpeed,
      patch.AirControl ?? baseline.AirControl, patch.Coyote ?? baseline.Coyote, patch.Buffer ?? baseline.Buffer);
  }
}
