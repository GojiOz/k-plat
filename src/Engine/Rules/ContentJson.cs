using System.Text.Json;
using System.Text.Json.Serialization;

namespace KPlat.Engine;

public static class ContentJson {
  private static readonly JsonSerializerOptions Options = new() {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    Converters = {
      new JsonStringEnumConverter<AbilityAction>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
      new JsonStringEnumConverter<EventAction>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    }
  };

  public static T Read<T>(string path) {
    try {
      using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
      Validate(document.RootElement, "$");
      return document.RootElement.Deserialize<T>(Options) ?? throw new JsonException("Expected a definition.");
    } catch (Exception error) when (error is IOException or JsonException) {
      throw new InvalidDataException($"{path}: {error.Message}", error);
    }
  }

  private static void Validate(JsonElement element, string path) {
    if (element.ValueKind == JsonValueKind.Null)
      throw new JsonException($"{path}: omit absent fields instead of using null.");
    if (element.ValueKind == JsonValueKind.Object) {
      HashSet<string> names = new(StringComparer.Ordinal);
      foreach (var property in element.EnumerateObject()) {
        if (!names.Add(property.Name)) throw new JsonException($"{path}.{property.Name}: duplicate key.");
        Validate(property.Value, $"{path}.{property.Name}");
      }
    }
    if (element.ValueKind == JsonValueKind.Array) {
      int index = 0;
      foreach (var item in element.EnumerateArray()) Validate(item, $"{path}[{index++}]");
    }
  }
}
