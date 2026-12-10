namespace KPlat.Engine;

internal sealed record EnvironmentBody(Motor Motor, string Team) {
  public Box Previous { get; } = Motor.Collider;
  public Box Transported { get; set; } = Motor.Collider;
}
