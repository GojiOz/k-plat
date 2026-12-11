using System.Buffers.Binary;
using System.Text.Json;

namespace KPlat.Sandbox;

internal sealed class TiledJson(JsonElement value, string context) {
  public JsonElement Value { get; } = value;
  public string Context { get; } = context;

  public TiledJson At(string name) {
    Require(Value.ValueKind == JsonValueKind.Object, "expected object");
    Value.TryGetProperty(name, out var child);
    return new(child, $"{Context}.{name}");
  }

  public TiledJson[] Array(bool optional = false) {
    if (optional && Missing) return [];
    Require(Value.ValueKind == JsonValueKind.Array, "expected a native JSON array");
    return Value.EnumerateArray().Select((v, i) => new TiledJson(v, $"{Context}[{i}]")).ToArray();
  }

  public bool Bool(bool fallback = false) {
    if (Missing) return fallback;
    Require(Value.ValueKind is JsonValueKind.True or JsonValueKind.False, "expected boolean");
    return Value.GetBoolean();
  }

  public string? Class() {
    string? modern = At("class").OptionalText();
    string? legacy = At("type").OptionalText();
    Require(string.IsNullOrEmpty(modern) || string.IsNullOrEmpty(legacy) || modern == legacy,
      "conflicting class and type");
    return string.IsNullOrEmpty(modern) ? legacy : modern;
  }

  public int Int(int fallback = 0) {
    if (Missing) return fallback;
    int result = 0;
    Require(Value.ValueKind == JsonValueKind.Number && Value.TryGetInt32(out result), "expected integer");
    return result;
  }

  public bool Missing => Value.ValueKind == JsonValueKind.Undefined;

  public float Number(float fallback = 0) {
    if (Missing) return fallback;
    float result = 0;
    Require(Value.ValueKind == JsonValueKind.Number && Value.TryGetSingle(out result) &&
      float.IsFinite(result) && Math.Abs(result) <= 16_000_000, "expected finite number within ±16000000");
    return result;
  }

  public string? OptionalText() => Missing ? null : Text();

  public static (int Width, int Height) Png(string path) {
    Span<byte> header = stackalloc byte[24];
    using var stream = File.OpenRead(path);
    int length = stream.ReadAtLeast(header, header.Length, false);
    return Png(path, header[..length]);
  }

  internal static (int Width, int Height) Png(string path, ReadOnlySpan<byte> header) {
    if (!Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase) || header.Length < 24 ||
        !header[..8].SequenceEqual(new byte[] {137, 80, 78, 71, 13, 10, 26, 10}) ||
        BinaryPrimitives.ReadInt32BigEndian(header[8..]) != 13 || !header[12..16].SequenceEqual("IHDR"u8))
      throw new InvalidDataException($"{path}: expected an atlas or image-layer PNG.");
    int width = BinaryPrimitives.ReadInt32BigEndian(header[16..]);
    int height = BinaryPrimitives.ReadInt32BigEndian(header[20..]);
    if (width is < 1 or > 16384 || height is < 1 or > 16384)
      throw new InvalidDataException($"{path}: PNG dimensions must be 1–16384.");
    return (width, height);
  }

  public Dictionary<string, TiledProperty> Properties() {
    var result = new Dictionary<string, TiledProperty>(StringComparer.Ordinal);
    foreach (var property in At("properties").Array(true)) {
      string name = property.At("name").Text();
      var item = new TiledProperty(property.At("type").Text(), property.At("value"), property.Context);
      property.Require(result.TryAdd(name, item), $"duplicate property '{name}'");
    }
    return result;
  }

  public static TiledJson Read(string path) {
    try {
      using var document = JsonDocument.Parse(File.ReadAllText(path));
      return new(document.RootElement.Clone(), path);
    } catch (Exception error) when (error is JsonException or IOException) {
      throw new InvalidDataException($"{path}: {error.Message}", error);
    }
  }

  public void Require(bool condition, string message) {
    if (!condition) throw new InvalidDataException($"{Context}: {message}");
  }

  public string Text() {
    Require(Value.ValueKind == JsonValueKind.String, "expected string");
    return Value.GetString()!;
  }

  public uint UInt() {
    uint id = 0;
    Require(Value.ValueKind == JsonValueKind.Number && Value.TryGetUInt32(out id), "expected unsigned 32-bit integer");
    return id;
  }
}
