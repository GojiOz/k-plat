namespace KPlat.Engine;

internal sealed record EnvironmentBody(Motor Motor, string Team, PhysicalTarget? Physical = null, bool Plate = true, float? PlateMass = null) {
  public Box Previous { get; } = Motor.Collider;
  public Box Transported { get; set; } = Motor.Collider;
}
