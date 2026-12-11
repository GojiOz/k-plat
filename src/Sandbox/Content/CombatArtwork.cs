using System.Buffers.Binary;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class CombatArtwork {
  public static Dictionary<string, CombatSprite> Read(string root, CombatCatalog catalog) {
    var sprites = ContentJson.Read<Dictionary<string, CombatSprite>>(ContentPath.Resolve(root, Path.Combine(root, "index"), "combat-sprites.json"));
    foreach (var (id, sprite) in sprites) {
      CombatValidation.Id(id);
      CombatValidation.Require(!id.Contains(':'), $"{id}: art ID cannot contain a colon.");
      CombatValidation.Require(sprite.Width is >= 1 and <= 1024 && sprite.Height is >= 1 and <= 1024 &&
        sprite.FootX >= 0 && sprite.FootX <= sprite.Width && sprite.FootY >= 0 && sprite.FootY <= sprite.Height &&
        sprite.Frames is 1 or 3 && sprite.Scale is >= 0.1f and <= 8, $"{id}: invalid combat sprite metadata.");
      string path = ContentPath.Resolve(root, Path.Combine(root, "index"), id + ".png");
      Span<byte> header = new byte[24];
      using var file = File.OpenRead(path);
      CombatValidation.Require(file.ReadAtLeast(header, header.Length, false) == header.Length &&
        header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
        header[12..16].SequenceEqual("IHDR"u8) &&
        BinaryPrimitives.ReadUInt32BigEndian(header[16..20]) == sprite.Width * sprite.Frames &&
        BinaryPrimitives.ReadUInt32BigEndian(header[20..24]) == sprite.Height, $"{path}: PNG dimensions mismatch.");
    }
    foreach (string id in catalog.Actors.Values.SelectMany(a => new[] { a.Art, a.MeleeArt, a.ShotArt }).OfType<string>())
      CombatValidation.Require(sprites.TryGetValue(id, out var sprite) && sprite.Frames == 3,
        $"{id}: actor art requires three frames.");
    foreach (string id in catalog.Projectiles.Values.Select(p => p.Art).Concat(["hit", "death", "checkpoint", "pickup"]))
      CombatValidation.Require(sprites.TryGetValue(id, out var sprite) && sprite.Frames == 1, $"{id}: expected single-frame art.");
    return sprites;
  }
}
