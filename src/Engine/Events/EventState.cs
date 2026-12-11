namespace KPlat.Engine;

public sealed class EventState {
  private readonly HashSet<string> completed = new(StringComparer.Ordinal);
  private readonly HashSet<string> placements = new(StringComparer.Ordinal);
  private readonly HashSet<string> claims = new(StringComparer.Ordinal);
  public int ClaimCount => claims.Count;
  public IEnumerable<string> Claims => claims.Order(StringComparer.Ordinal);

  public EventSave CaptureSave() => new([.. completed.Order(StringComparer.Ordinal)],
    [.. placements.Order(StringComparer.Ordinal)], [.. Claims]);

  public void Claim(string source) => claims.Add(source);

  public bool Claimed(string source) => claims.Contains(source);

  public void Complete(string sequence, string? placement) {
    completed.Add(sequence);
    if (placement is not null) placements.Add(placement);
  }

  public bool Completed(string sequence) => completed.Contains(sequence);

  public bool Placed(string placement) => placements.Contains(placement);

  public void RestoreSave(EventSave save, Func<string, bool> sequence, Func<string, string?> placement,
    Func<string, bool> claim) {
    SaveData.Set(completed, save.Completed, sequence);
    SaveData.Set(placements, save.Placements, id => placement(id) is { } key && completed.Contains(key));
    SaveData.Set(claims, save.Claims, claim);
  }
}
