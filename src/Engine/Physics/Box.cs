namespace KPlat.Engine;

public readonly record struct Box(float X, float Y, float Width, float Height) {
  public float Right => X + Width;
  public float Bottom => Y + Height;
  public bool OverlapsX(float left, float right) => left < Right && right > X;
  public bool OverlapsY(float top, float bottom) => top < Bottom && bottom > Y;
}
