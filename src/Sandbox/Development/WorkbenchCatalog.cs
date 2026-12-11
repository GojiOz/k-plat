using System.Text.Json;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record WorkbenchRecord(string Category, string Id, string Source, string Detail);

internal static class WorkbenchCatalog {
  private static readonly JsonSerializerOptions Format = new() {
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
  };

  public static WorkbenchRecord[] Read(WorkbenchGame game, string root) {
    var content = game.Content;
    var manifest = content.Manifest;
    List<WorkbenchRecord> rows = [];
    Add("Manifest", manifest.Id, ".", manifest);
    Add("Rules", "game", manifest.Rules, content.Rules);
    foreach (var (id, scene) in content.Scenes) {
      Add("Scene", id, manifest.Scenes[id], scene);
      var definition = content.Definitions[id];
      Add("Markers", id, content.MapVisuals.TryGetValue(id, out var map) ? Path.Combine(root, map.Source) : manifest.Scenes[id],
        definition.Markers);
      if (map is not null) {
        Add("Map layers", id, Path.Combine(root, map.Source), map.Layers.Select(l => new {
          l.Name, l.Front, l.Role, l.Visible, l.Opacity, l.Offset.X, l.Offset.Y, TileCount = l.Tiles.Count,
          Image = l.Image is { } image ? Path.GetRelativePath(root, image.Path) : null
        }));
        foreach (var atlas in map.Atlases ?? [])
          Add("Atlas", $"{id} / {atlas.First}", atlas.Owner, new {
            atlas.First, atlas.Count, atlas.Columns, atlas.Width, atlas.Height, atlas.Margin, atlas.Spacing,
            OffsetX = atlas.Offset.X, OffsetY = atlas.Offset.Y, Image = Path.GetRelativePath(root, atlas.Image)
          });
      }
    }
    for (int i = 0; i < content.Profiles.Length; i++)
      Add("Profile", content.Profiles[i].Id, manifest.Profiles[i], content.Profiles[i]);
    AddCatalog("Combat", manifest.Combat, content.Catalog);
    AddCatalog("Characters", manifest.Characters, content.Characters);
    AddCatalog("Loadout", manifest.Loadout, content.Loadout);
    AddCatalog("Party", manifest.Party, content.Party);
    AddCatalog("World", manifest.World, content.World);
    AddCatalog("RPG", manifest.Rpg, content.Rpg);
    AddCatalog("Dialogue", manifest.Dialogue, content.Dialogue);
    AddCatalog("Quests", manifest.Quests, content.Quests);
    AddCatalog("Shops", manifest.Shops, content.Shops);
    AddCatalog("Events", manifest.Events, content.Events);
    foreach (var (id, spec) in content.EnvironmentCatalog) Add("Environment", id, manifest.Environment, spec);
    foreach (var (id, spec) in content.PropCatalog) Add("Prop", id, manifest.Physical, spec);
    foreach (var (id, spec) in content.VehicleDefinitions) Add("Vehicle", id, manifest.Vehicles, spec);
    foreach (var scene in content.Definitions.Values) {
      var patch = content.Scenes[scene.Id];
      string scenePath = Path.GetFullPath(manifest.Scenes[scene.Id], Path.GetDirectoryName(game.ManifestPath)!);
      string mapPath = content.MapVisuals.TryGetValue(scene.Id, out var map) ? Path.Combine(root, map.Source) : scenePath;
      Add("Actor placements", scene.Id, Source(patch.CombatCourse), scene.Combat?.Actors);
      Add("Environment placements", scene.Id, Source(patch.EnvironmentCourse), scene.Environment?.Objects);
      Add("Prop placements", scene.Id, Source(patch.PhysicalCourse), scene.Physical?.Props);
      Add("Vehicle placements", scene.Id, Source(patch.VehicleCourse), scene.Vehicles);
      Add("Traversal regions", scene.Id, Source(patch.TraversalCourse), scene.Traversal?.Regions);

      string Source(string? file) => file is null ? mapPath : Path.GetFullPath(file, Path.GetDirectoryName(scenePath)!);
    }
    return rows.ToArray();

    void Add(string category, string id, string? source, object? value) {
      if (source is null || value is null) return;
      string path = source == "." ? game.ManifestPath : Path.IsPathFullyQualified(source) ? source :
        Path.GetFullPath(source, Path.GetDirectoryName(game.ManifestPath)!);
      rows.Add(new(category, id, Path.GetRelativePath(root, path),
        value is JsonElement element ? JsonSerializer.Serialize(element, Format) : JsonSerializer.Serialize(value, Format)));
    }

    void AddCatalog(string category, string? source, object? value) {
      if (source is null || value is null) return;
      var catalog = JsonSerializer.SerializeToElement(value, Format);
      foreach (var section in catalog.EnumerateObject()) {
        if (section.Value.ValueKind == JsonValueKind.Object) {
          foreach (var entry in section.Value.EnumerateObject())
            Add($"{category} / {section.Name}", entry.Name, source, entry.Value);
        } else if (section.Value.ValueKind == JsonValueKind.Array) {
          int index = 0;
          foreach (var entry in section.Value.EnumerateArray())
            Add($"{category} / {section.Name}", entry.ValueKind == JsonValueKind.Object &&
              entry.TryGetProperty("id", out var id) ? id.ToString() : (++index).ToString(), source, entry);
        } else Add(category, section.Name, source, section.Value);
      }
    }
  }
}
