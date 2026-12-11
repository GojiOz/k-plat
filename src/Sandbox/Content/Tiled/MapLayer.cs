using System.Numerics;

namespace KPlat.Sandbox;

internal sealed record MapLayer(string Name, bool Front, bool Visible, float Opacity, Vector2 Offset,
  Vector2 Parallax, IReadOnlyList<MapTile> Tiles, MapImage? Image = null, string Role = "visual");
