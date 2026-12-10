namespace KPlat.Engine;

public sealed record PhysicalPolicy(bool? Enabled = null, float? Strength = null, float? Range = null,
  IReadOnlyList<string>? Classes = null, bool? Ride = null, string? Anchor = null,
  float? OffsetX = null, float? OffsetY = null, float? CarrySpeed = null, float? CarryJump = null,
  float? ThrowX = null, float? ThrowY = null, float? Inherit = null, bool? DropOnDamage = null,
  bool? Push = null, bool? Pull = null, bool? Lift = null, bool? Rideable = null,
  string? Top = null, float? Mass = null, string? WeightClass = null,
  float? ThrowDamage = null, float? SelfDamage = null, string? Response = null,
  bool? Reset = null, bool? Recover = null, bool? Surfaces = null, bool? Plate = null,
  bool? BlocksPlatforms = null, float? PushSpeed = null, bool? GripPush = null,
  string? Targets = null, string? DamageType = null, float? Knock = null,
  int? ThrowTicks = null, int? Rearm = null, bool? CanPush = null, bool? CanPull = null, bool? CanLift = null,
  int? ReleaseStun = null, int? RecoveryTicks = null, string? Drop = null);
