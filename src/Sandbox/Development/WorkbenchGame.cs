namespace KPlat.Sandbox;

internal sealed class WorkbenchGame {
  public string Id { get; }
  public string Title { get; }
  public string ManifestPath { get; }
  public SandboxContent Content { get; }
  public DesktopInput Input { get; }
  public WorkbenchImages Images { get; }

  public WorkbenchGame(GameLibrary library, string id) {
    var entry = library.Find(id);
    Id = id;
    Title = entry.Descriptor.Title;
    ManifestPath = entry.ManifestPath;
    HashSet<string> paths = new(StringComparer.Ordinal);
    if (entry.CoverPath is { } cover) paths.Add(cover);
    ContentPath.ReferencedImages = paths;
    try {
      Content = new(ManifestPath, library.Root, keepImagePaths: true);
      Input = new(Content.InputPath, Content.JournalEnabled);
    } finally {
      ContentPath.ReferencedImages = null;
    }
    Images = new(paths);
  }

  public SandboxView OpenView() {
    return new(Content.ArtPath, Input, Content.CombatSprites,
      Content.EnvironmentArt.Concat(Content.PhysicalArt).Distinct(StringComparer.Ordinal).ToArray(),
      Content.Definitions.Values.Any(scene => scene.Traversal?.Enabled == true), Content.HasExoticArt);
  }

  public WorkbenchStart DefaultStart() {
    var scene = Content.Definitions[Content.Manifest.Entry];
    return new(scene.Id, scene.Markers?.DefaultEntry ?? "default");
  }
}
