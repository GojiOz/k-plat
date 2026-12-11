using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record TiledAtlas(uint First, int Count, int Columns, int Width, int Height, int Margin,
  int Spacing, Vector2 Offset, string Image, IReadOnlyDictionary<int, TiledJson> Tiles, string Owner) {
  public Box Source(int index) => new(Margin + index % Columns * (Width + Spacing),
    Margin + index / Columns * (Height + Spacing), Width, Height);
}
