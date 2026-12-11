using System.Text.RegularExpressions;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed class GameLibrary {
  public string Root { get; }
  public IReadOnlyList<DiscoveredGame> Games { get; }
  public IReadOnlyList<string> Errors { get; }

  public GameLibrary(string root) {
    Root = Path.GetFullPath(root);
    List<string> errors = [];
    List<DiscoveredGame> games = [];
    HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
    HashSet<string> duplicates = new(StringComparer.OrdinalIgnoreCase);
    var directory = Path.Combine(Root, "games");
    if (Directory.Exists(directory)) {
      ContentPath.Resolve(Root, Path.Combine(Root, "index"), "games");
      var folders = Directory.EnumerateDirectories(directory).Order(StringComparer.Ordinal).ToArray();
      var collisions = folders.GroupBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
        .Where(group => group.Count() > 1).SelectMany(group => group).ToHashSet(StringComparer.Ordinal);
      foreach (string folder in folders) {
        string file = Path.Combine(folder, "game.json");
        try {
          if (collisions.Contains(folder)) throw new InvalidDataException("Game directory collides with another directory by case.");
          ContentPath.Resolve(Root, Path.Combine(Root, "index"), Path.GetRelativePath(Root, folder));
          if (!File.Exists(file)) continue;
          ContentPath.Resolve(Root, Path.Combine(Root, "index"), Path.GetRelativePath(Root, file));
          var descriptor = ContentJson.Read<GameDescriptor>(file);
          if (!ValidId(descriptor.Id))
            throw new InvalidDataException("Expected a lowercase game ID using letters, digits and hyphens.");
          if (!ids.Add(descriptor.Id)) duplicates.Add(descriptor.Id);
          if (!string.Equals(Path.GetFileName(folder), descriptor.Id, StringComparison.Ordinal) ||
              !ValidText(descriptor.Title, 80) || !ValidText(descriptor.Description, 320) ||
              descriptor.Author is { } author && !ValidText(author, 80) ||
              descriptor.Version is { } version && !ValidText(version, 64) ||
              descriptor.SavePolicy is not ("none" or "manual" or "savePoints" or "autosaves" or "both"))
            throw new InvalidDataException("Invalid descriptor folder, display metadata or save policy.");
          string manifest = ContentPath.Resolve(Root, file, descriptor.Manifest);
          string? cover = descriptor.Cover is { } art ? ContentPath.Resolve(Root, file, art) : null;
          if (cover is not null) TiledJson.Png(cover);
          var content = new SandboxContent(manifest, Root);
          _ = new DesktopInput(content.InputPath);
          if (descriptor.SavePolicy == "manual" && !content.SupportsMovementSave())
            throw new InvalidDataException("Manual slots currently require a single static movement scene.");
          content.ValidateSavePolicy(descriptor.SavePolicy);
          games.Add(new(descriptor, manifest, cover));
        } catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or
            ArgumentException or UnauthorizedAccessException or System.Text.Json.JsonException or NullReferenceException) {
          errors.Add($"{file}: {error.Message}");
        }
      }
    }
    foreach (var id in duplicates.Order(StringComparer.Ordinal))
      errors.Add($"Duplicate game ID '{id}'. All descriptors with this ID are unavailable.");
    Games = games.Where(game => !duplicates.Contains(game.Descriptor.Id))
      .OrderBy(game => game.Descriptor.Title, StringComparer.OrdinalIgnoreCase).ToArray();
    Errors = errors.AsReadOnly();
  }

  public DiscoveredGame Find(string id) => Games.FirstOrDefault(game => game.Descriptor.Id == id)
    ?? throw new InvalidDataException($"Unknown or unavailable game '{id}'.");

  internal static bool ValidId(string? id) => id is { Length: >= 1 and <= 48 } &&
    Regex.IsMatch(id, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant) &&
    !Regex.IsMatch(id, @"\A(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\z", RegexOptions.CultureInvariant);

  private static bool ValidText(string? text, int limit) => !string.IsNullOrWhiteSpace(text) &&
    text.Length <= limit && !text.Any(char.IsControl);
}
