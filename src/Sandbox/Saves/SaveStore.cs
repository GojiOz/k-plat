using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KPlat.Sandbox;

internal sealed class SaveStore {
  public const int Schema = 1;
  public const int AdventureSchema = 2;
  public const int SlotCount = 3;
  public const int AutoSlot = SlotCount + 1;
  private const int MaxFile = 512 * 1024;
  private static readonly JsonSerializerOptions Json = new() {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 20,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true
  };
  private readonly string directory;
  private readonly string game;
  private readonly string revision;

  public SaveStore(string root, string contentRoot, string game, string revision) {
    if (!GameLibrary.ValidId(game)) throw new InvalidDataException("Invalid save game ID.");
    root = Path.GetFullPath(root);
    string relative = Path.GetRelativePath(Path.GetFullPath(contentRoot), root);
    if (relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
        !Path.IsPathRooted(relative))
      throw new InvalidDataException("The save root must be outside authored content.");
    directory = Path.Combine(root, game);
    this.game = game;
    this.revision = revision;
    CheckPath(directory);
  }

  private static void CheckPath(string path) {
    for (string? current = path; current is not null; current = Path.GetDirectoryName(current)) {
      try {
        if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
          throw new InvalidDataException($"Save path contains a symbolic link: {current}");
      } catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) {
        // The first save creates its parent directories.
      }
    }
  }

  public void Delete(int slot) {
    string path = SlotPath(slot, false);
    string backup = SlotPath(slot, true);
    if (!Directory.Exists(directory)) return;
    using var slotLock = Lock(path);
    File.Delete(backup);
    File.Delete(path);
  }

  public bool Exists(int slot, bool backup = false) => File.Exists(SlotPath(slot, backup));

  private static FileStream Lock(string path) {
    string lockPath = path + ".lock";
    CheckPath(lockPath);
    return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
  }

  public SaveSnapshot Read(int slot, bool backup = false) {
    string path = SlotPath(slot, backup);
    try {
      using var stream = File.OpenRead(path);
      if (stream.Length is <= 0 or > MaxFile) throw new InvalidDataException("Save file has an invalid size.");
      byte[] bytes = new byte[(int)stream.Length];
      stream.ReadExactly(bytes);
      if (stream.ReadByte() != -1) throw new InvalidDataException("Save file changed while reading.");
      var envelope = Deserialize<SaveEnvelope>(bytes);
      if (envelope.Payload.ValueKind != JsonValueKind.Object || envelope.Sha256 is not { Length: 64 })
        throw new InvalidDataException("Save envelope is incomplete.");
      byte[] payload = Encoding.UTF8.GetBytes(envelope.Payload.GetRawText());
      if (!string.Equals(envelope.Sha256, Convert.ToHexString(SHA256.HashData(payload)), StringComparison.Ordinal))
        throw new InvalidDataException("Save checksum mismatch.");
      var snapshot = Validate(Deserialize<SaveSnapshot>(payload));
      if (snapshot.Schema == Schema && bytes.Length > 64 * 1024) throw new InvalidDataException("Legacy save exceeds the size limit.");
      return snapshot;
    } catch (Exception error) when (error is JsonException or FormatException or EndOfStreamException) {
      throw new InvalidDataException("Malformed or truncated save file.", error);
    }
  }

  private static T Deserialize<T>(byte[] bytes) {
    using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = Json.MaxDepth });
    RejectDuplicates(document.RootElement);
    return document.RootElement.Deserialize<T>(Json) ?? throw new InvalidDataException("Missing save data.");
  }

  private static void RejectDuplicates(JsonElement element) {
    if (element.ValueKind == JsonValueKind.Array) {
      if (element.GetArrayLength() > 8192) throw new InvalidDataException("Save collection exceeds its size limit.");
      foreach (var item in element.EnumerateArray()) RejectDuplicates(item);
    }
    if (element.ValueKind != JsonValueKind.Object) return;
    HashSet<string> names = new(StringComparer.Ordinal);
    foreach (var property in element.EnumerateObject()) {
      if (!names.Add(property.Name)) throw new InvalidDataException($"Duplicate save field '{property.Name}'.");
      RejectDuplicates(property.Value);
    }
  }

  private string SlotPath(int slot, bool backup) {
    if (slot is < 1 or > AutoSlot) throw new ArgumentOutOfRangeException(nameof(slot));
    string path = Path.Combine(directory, $"slot-{slot.ToString(CultureInfo.InvariantCulture)}.json" + (backup ? ".bak" : ""));
    CheckPath(path);
    return path;
  }

  private SaveSnapshot Validate(SaveSnapshot snapshot) {
    if (snapshot.Schema is not (Schema or AdventureSchema))
      throw new InvalidDataException($"Unsupported save schema {snapshot.Schema}. Expected {Schema} or {AdventureSchema}.");
    if (snapshot.Game != game || snapshot.Revision != revision)
      throw new InvalidDataException("Save belongs to a different game or content revision.");
    if (snapshot.Title is not { Length: >= 1 and <= 80 } || snapshot.Title.Any(char.IsControl) ||
        snapshot.SavedUtc <= DateTimeOffset.UnixEpoch || snapshot.SavedUtc.Offset != TimeSpan.Zero ||
        (snapshot.Schema == Schema
          ? snapshot.Adventure is not null || snapshot.Movement is not { Motor: not null, ActiveTicks: >= 0 and <= 10_000_000_000L }
          : snapshot.Movement is not null || snapshot.Adventure is not { ActiveTicks: >= 0 and <= 10_000_000_000L }))
      throw new InvalidDataException("Invalid save metadata or missing run state.");
    return snapshot;
  }

  public void Write(int slot, SaveSnapshot snapshot, bool overwrite, Action<SaveSnapshot>? validatePrevious = null) {
    Validate(snapshot);
    string path = SlotPath(slot, false);
    string backup = SlotPath(slot, true);
    Directory.CreateDirectory(directory);
    // An exclusive lock serializes cooperating writers, including validation of the existing slot.
    using var slotLock = Lock(path);
    bool exists = File.Exists(path);
    if (exists) {
      if (!overwrite) throw new InvalidOperationException("Confirm overwrite to replace this slot.");
      var previous = Read(slot);
      validatePrevious?.Invoke(previous);
    }
    JsonElement payload = JsonSerializer.SerializeToElement(snapshot, Json);
    RejectDuplicates(payload);
    byte[] canonical = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
    byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(
      new SaveEnvelope(Convert.ToHexString(SHA256.HashData(canonical)), payload), Json);
    if (bytes.Length > MaxFile) throw new InvalidDataException("Save exceeds the size limit.");
    string temp = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
    try {
      using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
      }
      if (exists) File.Replace(temp, path, backup);
      else File.Move(temp, path);
    } finally {
      if (File.Exists(temp)) File.Delete(temp);
    }
  }
}
