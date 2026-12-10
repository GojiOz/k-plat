using System.Numerics;

namespace KPlat.Engine;

internal static class ProjectileSweep {
  private static bool Axis(float point, float motion, float low, float high, ref float enter, ref float exit) {
    if (motion == 0) return point >= low && point <= high;
    float a = (low - point) / motion;
    float b = (high - point) / motion;
    enter = Math.Max(enter, Math.Min(a, b));
    exit = Math.Min(exit, Math.Max(a, b));
    return enter <= exit;
  }

  public static float Time(Vector2 start, Vector2 delta, Box box, float radius) {
    float enter = 0, exit = 1;
    return Axis(start.X, delta.X, box.X - radius, box.Right + radius, ref enter, ref exit) &&
      Axis(start.Y, delta.Y, box.Y - radius, box.Bottom + radius, ref enter, ref exit)
      ? enter : float.PositiveInfinity;
  }
}
