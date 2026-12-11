using System.Numerics;

namespace KPlat.Engine;

public sealed class TrackingCamera {
  public const int Width = 1920;
  public const int Height = 1080;
  public Vector2 Center { get; private set; }

  private static float ClampAxis(float value, float low, float high, float half) =>
    high - low <= half * 2 ? (low + high) / 2 : Math.Clamp(value, low + half, high - half);

  public static Box Letterbox(int width, int height) {
    if ((long)width * Height <= (long)height * Width) {
      float fittedHeight = width * (Height / (float)Width);
      return new(0, (height - fittedHeight) / 2, width, fittedHeight);
    }
    float fittedWidth = height * (Width / (float)Height);
    return new((width - fittedWidth) / 2, 0, fittedWidth, height);
  }

  public void RestoreCenter(Box bounds, CameraSettings settings, Vector2 center) {
    Vector2 half = new(Width / (2 * settings.Zoom), Height / (2 * settings.Zoom));
    if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) ||
        ClampAxis(center.X, bounds.X, bounds.Right, half.X) != center.X ||
        ClampAxis(center.Y, bounds.Y, bounds.Bottom, half.Y) != center.Y)
      throw new InvalidDataException("Saved camera center is outside its authored bounds.");
    Center = center;
  }

  public void Update(Box bounds, Vector2 target, float velocity, CameraSettings settings, bool snap = false) {
    target.X += Math.Clamp(velocity * settings.LookAhead, -320, 320);
    Vector2 half = new(Width / (2 * settings.Zoom), Height / (2 * settings.Zoom));
    Vector2 zone = new(settings.DeadX / settings.Zoom, settings.DeadY / settings.Zoom);
    Vector2 offset = target - Center;
    Vector2 desired = snap ? target : target - Vector2.Clamp(offset, -zone, zone);
    Center = new(ClampAxis(desired.X, bounds.X, bounds.Right, half.X),
      ClampAxis(desired.Y, bounds.Y, bounds.Bottom, half.Y));
  }
}
