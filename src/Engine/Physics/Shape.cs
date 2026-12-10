using System.Numerics;

namespace KPlat.Engine;

public enum Surface { Solid, OneWay, RiseRight, RiseLeft }

public sealed record Shape(string Id, Box Bounds, Surface Surface = Surface.Solid, bool Traversable = true) {
  public bool IsSlope => Surface is Surface.RiseRight or Surface.RiseLeft;
  public Vector2 Normal => Surface switch {
    Surface.RiseRight => Vector2.Normalize(new(-1, -1)),
    Surface.RiseLeft => Vector2.Normalize(new(1, -1)),
    _ => -Vector2.UnitY
  };

  public float Floor(float x) => Surface switch {
    Surface.RiseRight => Bounds.Bottom - Math.Clamp(x - Bounds.X, 0, Bounds.Width),
    Surface.RiseLeft => Bounds.Y + Math.Clamp(x - Bounds.X, 0, Bounds.Width),
    _ => Bounds.Y
  };
}
