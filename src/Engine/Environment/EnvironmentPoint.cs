using System.Numerics;

namespace KPlat.Engine;

public readonly record struct EnvironmentPoint(float X, float Y) {
  public Vector2 Vector => new(X, Y);
}
