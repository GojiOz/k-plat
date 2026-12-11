using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class TiledImporter {
  private readonly string root;
  private readonly string path;
  private readonly TiledJson map;
  private readonly Box bounds;
  private readonly TiledAtlas[] atlases;
  private readonly List<Shape> geometry = [];
  private readonly List<MapLayer> visuals = [];
  private readonly List<TiledObject> objects = [];
  private readonly HashSet<string> ids = new(StringComparer.Ordinal);
  private readonly HashSet<int> layerIds = [];
  private readonly Dictionary<string, (int Width, int Height)> images = new(StringComparer.Ordinal);

  private TiledImporter(string root, string path) {
    this.root = root;
    this.path = path;
    map = TiledJson.Read(path);
    map.Require(Path.GetExtension(path).ToLowerInvariant() is ".tmj" or ".json", "expected a .tmj or .json map");
    map.Require(map.At("orientation").Text() == "orthogonal" && !map.At("infinite").Bool(),
      "only finite orthogonal maps are supported");
    map.Require(map.At("tilewidth").Int() == 64 && map.At("tileheight").Int() == 64, "map tiles must be 64×64");
    int width = map.At("width").Int();
    int height = map.At("height").Int();
    GridSize(map, width, height);
    bounds = new(0, 0, width * 64, height * 64);
    atlases = map.At("tilesets").Array(true).Select(Atlas).OrderBy(a => a.First).ToArray();
    map.Require(atlases.Length == 0 || atlases[0].First == 1, "first tileset must start at firstgid 1");
    uint end = 1;
    foreach (var atlas in atlases) {
      map.Require(atlas.First >= end && atlas.First + (uint)atlas.Count <= 0x10000000, "overlapping or out-of-range firstgid");
      end = atlas.First + (uint)atlas.Count;
    }
  }

  private void AddShape(TiledJson node, string id, Box area, Surface surface, bool traversable) {
    Rectangle(node, area);
    node.Require(surface is not (Surface.RiseLeft or Surface.RiseRight) || area.Width == 64 && area.Height == 64,
      "slope collision must be 64×64");
    AddId(node, id);
    geometry.Add(new(id, area, surface, traversable));
  }

  private void AddId(TiledJson node, string id) {
    try {
      CombatValidation.Id(id);
    } catch (InvalidDataException error) {
      node.Require(false, error.Message);
    }
    node.Require(ids.Add(id), $"duplicate gameplay ID '{id}'");
  }

  private TiledAtlas Atlas(TiledJson reference) {
    uint first = reference.At("firstgid").UInt();
    reference.Require(first is > 0 and <= 0x0fffffff, "firstgid out of range");
    string owner = path;
    TiledJson atlas = reference;
    if (reference.At("source").OptionalText() is string source) {
      owner = ContentPath.Resolve(root, path, source);
      reference.Require(Path.GetExtension(owner).ToLowerInvariant() is ".tsj" or ".json", "expected a .tsj or .json tileset");
      atlas = TiledJson.Read(owner);
    }
    atlas.Require(atlas.At("image").OptionalText() is not null && atlas.At("transparentcolor").Missing,
      "expected an atlas image without a transparent color key");
    string image = ContentPath.Resolve(root, owner, atlas.At("image").Text());
    var size = ImageSize(image);
    atlas.Require(atlas.At("imagewidth").Int() == size.Width && atlas.At("imageheight").Int() == size.Height,
      $"atlas image dimensions disagree with PNG '{image}'");
    int columns = atlas.At("columns").Int(), count = atlas.At("tilecount").Int();
    int width = atlas.At("tilewidth").Int(), height = atlas.At("tileheight").Int();
    int margin = atlas.At("margin").Int(), spacing = atlas.At("spacing").Int();
    atlas.Require(columns > 0 && count is > 0 and <= 1_000_000 && width is > 0 and <= 16384 &&
      height is > 0 and <= 16384 && margin is >= 0 and <= 16384 && spacing is >= 0 and <= 16384,
      "invalid atlas columns, count, tile dimensions, spacing or margin");
    long rows = (count + (long)columns - 1) / columns;
    atlas.Require(2L * margin + (long)columns * width + (columns - 1L) * spacing <= size.Width &&
      2L * margin + rows * height + (rows - 1) * spacing <= size.Height, "atlas grid exceeds PNG dimensions");
    atlas.Require(atlas.At("tilerendersize").OptionalText() is null or "tile", "unsupported atlas tilerendersize");
    Dictionary<int, TiledJson> tiles = [];
    foreach (var tile in atlas.At("tiles").Array(true)) {
      int id = tile.At("id").Int(-1);
      tile.Require(id >= 0 && id < count && tiles.TryAdd(id, tile), "invalid or duplicate local tile ID");
      tile.Require(tile.At("animation").Missing && tile.At("image").Missing, "tile animations and image collections are unsupported");
      tile.Class();
    }
    var offset = atlas.At("tileoffset");
    return new(first, count, columns, width, height, margin, spacing,
      offset.Missing ? Vector2.Zero : new(offset.At("x").Int(), offset.At("y").Int()), image, tiles, owner);
  }

  private Vector2 CheckedPosition(TiledJson node, Vector2 pos) {
    node.Require(pos.X >= 0 && pos.Y >= 0 && pos.X <= bounds.Right && pos.Y <= bounds.Bottom, "point outside map bounds");
    return pos;
  }

  private static void GridSize(TiledJson node, int width, int height) =>
    node.Require(width is > 0 and <= 16384 && height is > 0 and <= 16384 && (long)width * height <= 1_000_000,
      "invalid grid dimensions (maximum 16384 per axis and 1000000 cells)");

  private (int Width, int Height) ImageSize(string image) {
    if (!images.TryGetValue(image, out var size)) images.Add(image, size = TiledJson.Png(image));
    return size;
  }

  private void Layers(TiledJson[] layers, Vector2 offset, Vector2 parallax, bool visible, float opacity,
    string band, string renderOrder) {
    foreach (var raw in layers) {
      int number = raw.At("id").Int();
      string name = raw.At("name").Text();
      var layer = new TiledJson(raw.Value, $"{raw.Context} layer {number} '{name}'");
      layer.Require(number > 0 && layerIds.Add(number), "expected unique positive layer ID");
      layer.Require(layer.At("tintcolor").Missing && layer.At("mode").OptionalText() is null or "normal",
        "layer tint and non-normal blend modes are unsupported");
      var props = layer.Properties();
      string type = layer.At("type").Text();
      string role = Text(props, "role") ?? "visual";
      string layerBand = Text(props, "renderBand") ?? band;
      layer.Require(layerBand is "behind" or "front", "renderBand must be behind or front");
      Vector2 position = offset + new Vector2(layer.At("offsetx").Number(), layer.At("offsety").Number());
      layer.Require(Math.Abs(position.X) <= 16_000_000 && Math.Abs(position.Y) <= 16_000_000,
        "combined pixel offset out of range");
      Vector2 factor = parallax * new Vector2(layer.At("parallaxx").Number(1), layer.At("parallaxy").Number(1));
      float alpha = layer.At("opacity").Number(1);
      layer.Require(alpha is >= 0 and <= 1 && Math.Abs(factor.X) <= 128 && Math.Abs(factor.Y) <= 128,
        "invalid opacity or combined parallax factor (±128)");
      bool show = visible && layer.At("visible").Bool(true);
      alpha *= opacity;
      if (type == "group") {
        layer.Require(role == "visual", "roles are assigned to leaf layers");
        layer.Require(XY(layer) == Vector2.Zero, "groups use pixel offsets, not tile coordinates");
        Layers(layer.At("layers").Array(), position, factor, show, alpha, layerBand, renderOrder);
        continue;
      }
      List<MapTile> tiles = [];
      MapImage? image = null;
      switch (type) {
        case "tilelayer":
          layer.Require(role is "visual" or "collision", "tile layer role must be visual or collision");
          TileLayer(layer, position, role, props, tiles, renderOrder);
          break;
        case "imagelayer":
          layer.Require(role == "visual" && layer.At("transparentcolor").Missing, "image layers require visual role and PNG alpha");
          string file = ContentPath.Resolve(root, path, layer.At("image").Text());
          var size = ImageSize(file);
          layer.Require(layer.At("imagewidth").Int(size.Width) == size.Width &&
            layer.At("imageheight").Int(size.Height) == size.Height, "image layer dimensions disagree with PNG");
          position += XY(layer) * 64;
          image = new(file, new(position.X, position.Y, size.Width, size.Height),
            layer.At("repeatx").Bool(), layer.At("repeaty").Bool());
          break;
        case "objectgroup":
          layer.Require(role is "gameplay" or "visual", "object layer role must be gameplay or visual");
          position += XY(layer) * 64;
          foreach (var obj in layer.At("objects").Array()) {
            if (role == "gameplay") objects.Add(new(obj, position));
            else obj.Require(obj.At("gid").Missing, "decorative tile objects are unsupported; place tiles on a tile layer");
          }
          break;
        default:
          layer.Require(false, $"unsupported layer type '{type}'");
          break;
      }
      visuals.Add(new(name, layerBand == "front", show, alpha, position, factor, tiles.AsReadOnly(), image, role));
    }
  }

  public static TiledMap Read(string root, string path, string id) {
    try {
      var importer = new TiledImporter(root, path);
      string order = importer.map.At("renderorder").OptionalText() ?? "right-down";
      importer.map.Require(order is "right-down" or "right-up" or "left-down" or "left-up", "invalid tile renderorder");
      importer.Layers(importer.map.At("layers").Array(), Vector2.Zero, Vector2.One, true, 1, "behind", order);
      return importer.Placements(id);
    } catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException) {
      throw new InvalidDataException($"{path}: {error.Message}", error);
    }
  }

  private void Rectangle(TiledJson node, Box area) {
    node.Require(area.Width > 0 && area.Height > 0 && area.X >= 0 && area.Y >= 0 &&
      area.Right <= bounds.Right && area.Bottom <= bounds.Bottom, "rectangle must be positive and inside map bounds");
  }

  private static Surface SurfaceOf(TiledJson node, string? value) => value switch {
    "solid" => Surface.Solid, "oneWay" => Surface.OneWay,
    "slopeUp" => Surface.RiseRight, "slopeDown" => Surface.RiseLeft,
    _ => throw new InvalidDataException($"{node.Context}: invalid or missing surface '{value}'.")
  };

  private static string? Text(Dictionary<string, TiledProperty> props, string name) =>
    props.TryGetValue(name, out var value) ? value.As(name, "string").Text() : null;

  private void TileLayer(TiledJson layer, Vector2 offset, string role, Dictionary<string, TiledProperty> props,
    List<MapTile> tiles, string order) {
    layer.Require(layer.At("chunks").Missing && layer.At("encoding").OptionalText() is null or "csv" &&
      layer.At("compression").OptionalText() is null or "",
      "only native finite tile arrays are supported");
    int width = layer.At("width").Int(), height = layer.At("height").Int();
    GridSize(layer, width, height);
    layer.Require(width * 64 == bounds.Width && height * 64 == bounds.Height, "finite tile layer dimensions must match map");
    var data = layer.At("data").Array();
    layer.Require(data.Length == width * height, "tile array length does not match layer dimensions");
    int tileX = layer.At("x").Int(), tileY = layer.At("y").Int();
    layer.Require(Math.Abs((long)tileX) <= 16384 && Math.Abs((long)tileY) <= 16384, "tile layer position out of range");
    bool collision = role == "collision";
    string? defaultSurface = Text(props, "surface");
    if (collision && defaultSurface is not null) SurfaceOf(layer, defaultSurface);
    bool traversable = !props.TryGetValue("traversable", out var flag) || flag.As("traversable", "bool").Bool();
    for (int row = 0; row < height; row++)
      for (int column = 0; column < width; column++) {
        int x = order.StartsWith("right", StringComparison.Ordinal) ? column : width - 1 - column;
        int y = order.EndsWith("down", StringComparison.Ordinal) ? row : height - 1 - row;
        var cell = data[y * width + x];
        uint gid = cell.UInt();
        if (gid == 0) continue;
        var (decoded, transform) = TileTransform.Decode(gid);
        var atlas = atlases.LastOrDefault(a => a.First <= decoded);
        cell.Require(atlas is not null && decoded - atlas.First < atlas.Count, $"unknown GID {gid} (decoded {decoded}) at ({x},{y})");
        int index = (int)(decoded - atlas!.First);
        Vector2 pos = offset + new Vector2((tileX + x) * 64, (tileY + y) * 64);
        Vector2 art = pos + atlas.Offset + new Vector2(0, 64 - atlas.Height);
        tiles.Add(new(atlas.Image, atlas.Source(index), new(art.X, art.Y, atlas.Width, atlas.Height), transform, gid, index));
        if (!collision) continue;
        cell.Require(!transform.Vertical && !transform.Diagonal, "vertical and diagonal collision flips are unsupported");
        var tile = atlas.Tiles.GetValueOrDefault(index)?.Properties();
        Surface surface = SurfaceOf(cell, (tile is null ? null : Text(tile, "surface")) ?? defaultSurface);
        if (transform.Horizontal)
          surface = surface switch { Surface.RiseLeft => Surface.RiseRight, Surface.RiseRight => Surface.RiseLeft, _ => surface };
        bool canTraverse = tile?.GetValueOrDefault("traversable") is { } setting
          ? setting.As("traversable", "bool").Bool() : traversable;
        AddShape(cell, $"tile:{layer.At("id").Int()}:{x}:{y}", new(pos.X, pos.Y, 64, 64), surface, canTraverse);
      }
  }

  private static Vector2 XY(TiledJson node) {
    int x = node.At("x").Int(), y = node.At("y").Int();
    node.Require(Math.Abs((long)x) <= 16384 && Math.Abs((long)y) <= 16384, "layer tile position out of range");
    return new(x, y);
  }
}
