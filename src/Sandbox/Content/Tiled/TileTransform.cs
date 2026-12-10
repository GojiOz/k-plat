using System.Numerics;

namespace KPlat.Sandbox;

internal readonly record struct TileTransform(bool Horizontal, bool Vertical, bool Diagonal) {
  public static (uint Id, TileTransform Transform) Decode(uint gid) => (gid & 0x0fffffff,
    new((gid & 0x80000000) != 0, (gid & 0x40000000) != 0, (gid & 0x20000000) != 0));

  // For a destination corner, undo H and V, then undo the axis swap.
  public Vector2 SourceAt(Vector2 corner) {
    float x = Horizontal ? 1 - corner.X : corner.X;
    float y = Vertical ? 1 - corner.Y : corner.Y;
    return Diagonal ? new(y, x) : new(x, y);
  }
}
