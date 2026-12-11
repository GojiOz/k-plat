using System.Buffers.Binary;

namespace KPlat.Sandbox;

internal static class DialogueArtwork {
  public static void Validate(string path) {
    var (width, height) = TiledJson.Png(path);
    if (width > 1024 || height > 1024 || width > height * 4 || new FileInfo(path).Length > 5 * 1024 * 1024)
      throw new InvalidDataException($"{path}: dialogue art exceeds the size or aspect limit.");
    byte[] bytes = File.ReadAllBytes(path);
    ReadOnlySpan<byte> chunks = bytes.AsSpan(8);
    bool data = false;
    while (chunks.Length >= 12) {
      uint length = BinaryPrimitives.ReadUInt32BigEndian(chunks);
      if (length > chunks.Length - 12) break;
      var type = chunks.Slice(4, 4);
      var body = chunks.Slice(4, (int)length + 4);
      int total = (int)length + 12;
      if (Checksum(body) != BinaryPrimitives.ReadUInt32BigEndian(chunks[(total - 4)..])) break;
      if (type.SequenceEqual("IDAT"u8) && length > 0) data = true;
      if (type.SequenceEqual("IEND"u8)) {
        if (length == 0 && total == chunks.Length && data) return;
        break;
      }
      chunks = chunks[total..];
    }
    throw new InvalidDataException($"{path}: dialogue PNG has missing or damaged chunks.");
  }

  private static uint Checksum(ReadOnlySpan<byte> bytes) {
    uint crc = uint.MaxValue;
    foreach (byte value in bytes) {
      crc ^= value;
      for (int bit = 0; bit < 8; bit++)
        crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0);
    }
    return ~crc;
  }
}
