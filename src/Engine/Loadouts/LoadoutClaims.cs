namespace KPlat.Engine;

public sealed class LoadoutClaims {
  internal Dictionary<(string Scene, string Marker), long> Claims { get; } = [];
  internal Dictionary<(string Scene, string Marker), string> Renewals { get; } = [];
  internal Dictionary<(string Scene, string Actor), LoadoutMarker> Drops { get; } = [];
  internal HashSet<string> Progression { get; } = new(StringComparer.Ordinal);
  internal long Tick { get; private set; }

  public void Advance() => Tick++;
}
