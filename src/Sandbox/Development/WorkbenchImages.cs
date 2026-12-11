using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class WorkbenchImages {
  [ThreadStatic]
  internal static WorkbenchImages? Current;
  private readonly Dictionary<string, byte[]> images;

  public IEnumerable<string> Paths => images.Keys;

  public WorkbenchImages(IEnumerable<string> paths) {
    images = paths.Order(StringComparer.Ordinal).ToDictionary(path => path, File.ReadAllBytes, StringComparer.Ordinal);
  }

  public (int Width, int Height) Dimensions(string path) => TiledJson.Png(path, images[path]);

  public void Decode() {
    foreach (var (path, bytes) in images) {
      var image = LoadImageFromMemory(".png", bytes);
      try {
        var expected = TiledJson.Png(path, bytes);
        if (!IsImageValid(image) || image.Width != expected.Width || image.Height != expected.Height)
          throw new InvalidDataException($"{path}: PNG texture cannot be decoded.");
      } finally {
        if (IsImageValid(image)) UnloadImage(image);
      }
    }
  }

  public static Texture2D Load(string path) {
    if (Current is not { } snapshot) return LoadTexture(path);
    if (!snapshot.images.TryGetValue(Path.GetFullPath(path), out var bytes))
      throw new InvalidDataException($"{path}: PNG was absent from validated content.");
    var image = LoadImageFromMemory(".png", bytes);
    try {
      return LoadTextureFromImage(image);
    } finally {
      if (IsImageValid(image)) UnloadImage(image);
    }
  }
}
