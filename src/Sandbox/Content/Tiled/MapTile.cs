using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record MapTile(string Path, Box Source, Box Area, TileTransform Transform, uint Gid, int LocalId);
