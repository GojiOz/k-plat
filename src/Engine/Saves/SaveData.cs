using System.Diagnostics.CodeAnalysis;

namespace KPlat.Engine;

internal static class SaveData {
  internal const int Limit = 8192;

  internal static void Check([DoesNotReturnIf(false)] bool valid) {
    if (!valid) throw new InvalidDataException("Invalid durable save data.");
  }

  internal static void Map<T>(Dictionary<string, T> target, Dictionary<string, T> values, Func<string, T, bool> valid) {
    Check(values is not null && values.Count <= Limit && values.All(p => Provenance(p.Key) && valid(p.Key, p.Value)));
    target.Clear();
    foreach (var (id, value) in values) target.Add(id, value);
  }

  internal static bool Provenance(string? value) => value is { Length: > 0 and <= 512 } && !value.Any(char.IsControl);

  internal static void Set(HashSet<string> target, string[] values, Func<string, bool> valid) {
    Check(values is not null && values.Length <= Limit);
    target.Clear();
    foreach (var id in values) Check(Provenance(id) && valid(id) && target.Add(id));
  }
}
