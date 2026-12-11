using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record MapVisuals(string Source, Vector2 Origin, IReadOnlyList<MapLayer> Layers, IReadOnlyList<TiledAtlas>? Atlases = null);
