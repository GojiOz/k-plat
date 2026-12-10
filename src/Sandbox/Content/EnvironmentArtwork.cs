using System.Buffers.Binary;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class EnvironmentArtwork {
  public const int Size = 32;
  public const int Frames = 4;
  public static void Validate(string art, IEnumerable<string> ids) {
    foreach (string id in ids) {
      string path = Path.Combine(art, id + ".png");
      byte[] data = File.ReadAllBytes(path);
      CombatValidation.Require(data.Length >= 24 && data.AsSpan(0, 8).SequenceEqual(new byte[] {137, 80, 78, 71, 13, 10, 26, 10}) &&
        data.AsSpan(12, 4).SequenceEqual("IHDR"u8) && BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4)) == Size * Frames &&
        BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4)) == Size, $"{path}: expected a 128x32 environment PNG.");
    }
  }
}
