using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed class SandboxContent {
  public Manifest Manifest { get; }
  public SceneRules Rules { get; }
  public Profile[] Profiles { get; }
  public IReadOnlyDictionary<string, ScenePatch> Scenes { get; }
  public string InputPath { get; }
  public string ArtPath { get; }

  public SandboxContent(string path) {
    Manifest = ContentJson.Read<Manifest>(path);
    if (Manifest.Id != "k-plat:sandbox" || Manifest.Scenes is null || Manifest.Profiles is not { Length: >= 2 } ||
        string.IsNullOrEmpty(Manifest.Entry) || !Manifest.Scenes.ContainsKey(Manifest.Entry))
      throw new InvalidDataException($"{path}: expected the sandbox ID, valid entry and at least two profiles.");
    if (!Manifest.Scenes.Keys.ToHashSet().SetEquals(Course.Ids))
      throw new InvalidDataException($"{path}: scenes must match the sandbox course IDs.");

    string rulesPath = Resolve(path, Manifest.Rules);
    Rules = ContentJson.Read<SceneRules>(rulesPath);
    InputPath = Resolve(path, Manifest.Input);
    ArtPath = Resolve(path, Manifest.Art);
    Profiles = Manifest.Profiles.Select(file => ContentJson.Read<Profile>(Resolve(path, file))).ToArray();
    if (Profiles.Any(p => string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Name) || p.Movement is null) ||
        Profiles.Select(p => p.Id).Distinct().Count() != Profiles.Length)
      throw new InvalidDataException($"{path}: profiles require unique IDs, names and movement objects.");
    Scenes = Manifest.Scenes.ToDictionary(pair => pair.Key,
      pair => ContentJson.Read<ScenePatch>(Resolve(path, pair.Value)));

    foreach (var scene in Scenes)
      foreach (var profile in Profiles)
        try {
          Effective(scene.Key, profile);
        } catch (InvalidDataException error) {
          throw new InvalidDataException($"{path} ({Manifest.Rules}, scene {Manifest.Scenes[scene.Key]}, profile {profile.Id}): {error.Message}", error);
        }
  }

  public ResolvedRules Effective(string scene, Profile profile, TuningPatch? session = null) {
    ScenePatch patch = Scenes[scene];
    return RuleResolver.Resolve(Rules, patch.Rules ?? new(), profile.Movement, patch.Placement ?? new(), session);
  }

  private static string Resolve(string owner, string path) {
    if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path))
      throw new InvalidDataException($"{owner}: expected a relative content path.");
    string root = Path.GetDirectoryName(owner)!;
    string resolved = Path.GetFullPath(path, root);
    string relative = Path.GetRelativePath(root, resolved);
    if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
      throw new InvalidDataException($"{owner}: path leaves the content directory: {path}");
    return resolved;
  }
}
