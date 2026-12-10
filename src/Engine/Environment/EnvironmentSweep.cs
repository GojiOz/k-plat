using System.Numerics;

namespace KPlat.Engine;

internal static class EnvironmentSweep {
  private static bool Axis(double lowGap, double highGap, float motion, ref double enter, ref double exit) {
    if (motion == 0) return lowGap < 0 && highGap > 0;
    double a = lowGap / motion;
    double b = highGap / motion;
    enter = Math.Max(enter, Math.Min(a, b));
    exit = Math.Min(exit, Math.Max(a, b));
    return enter < exit;
  }

  public static Vector2 Delta(Box from, Box to) => new(to.X - from.X, to.Y - from.Y);

  public static Box Offset(Box box, Vector2 delta) => box with { X = box.X + delta.X, Y = box.Y + delta.Y };

  public static float Time(Box body, Vector2 motion, Box obstacle) {
    double enter = 0, exit = 1;
    return Axis((double)obstacle.X - body.Right, (double)obstacle.Right - body.X, motion.X, ref enter, ref exit) &&
      Axis((double)obstacle.Y - body.Bottom, (double)obstacle.Bottom - body.Y, motion.Y, ref enter, ref exit)
      ? (float)enter : float.PositiveInfinity;
  }
}
