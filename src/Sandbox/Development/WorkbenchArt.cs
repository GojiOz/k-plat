using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record WorkbenchArt(string Path, string Label, SpriteSpec? Sprite = null,
  string[]? Poses = null, MapTile[]? Tiles = null, ActorSpec? Actor = null, TiledAtlas? Atlas = null) {
  public int Count => Poses?.Length ?? (Atlas is { } atlas ? atlas.Count + (Tiles?.Length ?? 0) : 1);
  public MapTile? TileExample(int index) => Atlas is { } atlas && index >= atlas.Count ? Tiles?[index - atlas.Count] : null;
  public Box Source(int index, int width, int height) => Atlas is { } atlas
    ? TileExample(index)?.Source ?? atlas.Source(index) :
    Sprite is { } spec ? new(index * spec.Width, 0, spec.Width, spec.Height) : new(0, 0, width, height);

  public Vector2 Anchor(bool mirror) => Sprite is { } spec
    ? new(mirror ? spec.Width - spec.FootX : spec.FootX, spec.FootY) : Vector2.Zero;

  public static WorkbenchArt[] Read(WorkbenchGame game) {
    var c = game.Content;
    Dictionary<string, WorkbenchArt> entries = new(StringComparer.Ordinal);
    foreach (var path in game.Images.Paths)
      entries[path] = new(path, System.IO.Path.GetFileNameWithoutExtension(path));
    Strip("actor", "sprite", ["Idle", "Walk 1", "Walk 2", "Run 1", "Run 2", "Rise", "Fall"]);
    Strip("traversal-poses", "traversal-sprite", ["Crouch / slide / charge", "Climb / hang / mantle / wall slide", "Swim", "Dash / slam", "Glide / hover", "Flight"]);
    Strip("exotic-poses", "exotic-sprite", ["Grapple pull", "Grapple swing", "Inverted", "Surface crawl"]);
    foreach (var (id, sprite) in c.CombatSprites ?? []) {
      string path = System.IO.Path.Combine(c.ArtPath, id + ".png");
      var actor = c.Catalog?.Actors.Values.FirstOrDefault(a => a.Art == id || a.MeleeArt == id || a.ShotArt == id);
      entries[path] = new(path, id, new(sprite.Width, sprite.Height, sprite.FootX, sprite.FootY, sprite.Scale),
        sprite.Frames == 3 ? ["Idle / recovery", "Startup / charge", "Active"] : ["Static"], Actor: actor);
    }
    foreach (var (id, form) in c.Characters?.Forms ?? []) {
      if (c.CharacterArt(id) is not { } art) continue;
      string path = System.IO.Path.Combine(c.ArtPath, art + ".png");
      if (!entries.TryGetValue(path, out var entry)) continue;
      var target = c.Definitions.Keys.Select(scene => c.CharacterTarget(scene, id)?.Combat?.Spec).FirstOrDefault(spec => spec is not null);
      entries[path] = entry with { Label = $"{form.Name} / {id}", Actor = target ?? entry.Actor };
    }
    foreach (var (id, vehicle) in c.VehicleDefinitions) {
      string path = System.IO.Path.Combine(c.ArtPath, vehicle.Art + ".png");
      if (!entries.TryGetValue(path, out var entry)) continue;
      entries[path] = entry with { Label = $"{vehicle.Name} / {id}", Actor = new(Width: vehicle.Width,
        Height: vehicle.Height, MuzzleX: vehicle.Width / 2, MuzzleY: -vehicle.Height / 2) };
    }
    foreach (var (id, npc) in c.Dialogue?.Npcs ?? new Dictionary<string, DialogueNpc>()) {
      string path = c.DialogueArt(npc.Sprite);
      var (width, height) = game.Images.Dimensions(path);
      entries[path] = new(path, $"{npc.Name} / {id}", new(width, height, width / 2, height, npc.Height / (float)height), ["Static"]);
    }
    foreach (var (id, portrait) in c.Dialogue?.Portraits ?? new Dictionary<string, string>()) {
      string path = c.DialogueArt(portrait);
      entries[path] = new(path, $"Portrait / {id}");
    }
    foreach (string id in c.EnvironmentArt.Concat(c.PhysicalArt)) {
      string path = System.IO.Path.Combine(c.ArtPath, id + ".png");
      entries[path] = new(path, id, new(32, 32, 0, 0), ["Neutral", "Warning / blocked", "Active", "Spent / recovery"]);
    }
    var maps = c.MapVisuals.Values.ToArray();
    var examples = maps.SelectMany(m => m.Layers).SelectMany(l => l.Tiles).ToLookup(t => t.Path);
    foreach (var atlas in maps.SelectMany(m => m.Atlases ?? []).DistinctBy(a => a.Image)) {
      entries[atlas.Image] = new(atlas.Image, System.IO.Path.GetFileNameWithoutExtension(atlas.Image),
        Tiles: examples[atlas.Image].Where(t => t.Transform != default)
          .DistinctBy(t => (t.Gid, t.Transform)).OrderBy(t => t.Gid).ToArray(), Atlas: atlas);
    }
    return entries.Values.OrderBy(e => e.Label, StringComparer.Ordinal).ToArray();

    void Strip(string id, string metadata, string[] poses) {
      string path = System.IO.Path.Combine(c.ArtPath, id + ".png");
      if (entries.ContainsKey(path))
        entries[path] = new(path, id, ContentJson.Read<SpriteSpec>(System.IO.Path.Combine(c.ArtPath, metadata + ".json")), poses);
    }
  }
}
