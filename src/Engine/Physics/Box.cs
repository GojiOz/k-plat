namespace KPlat.Engine;

public readonly record struct Box(float X, float Y, float Width, float Height) {
  public float Right => X + Width;
  public float Bottom => Y + Height;
  public bool Overlaps(Box other) => OverlapsX(other.X, other.Right) && OverlapsY(other.Y, other.Bottom);
  public bool OverlapsX(float left, float right) => left < Right && right > X;
  public bool OverlapsY(float top, float bottom) => top < Bottom && bottom > Y;
}
