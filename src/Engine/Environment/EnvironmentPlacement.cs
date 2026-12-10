namespace KPlat.Engine;

public sealed record EnvironmentPlacement(string Id, string Object, Box Area, IReadOnlyList<EnvironmentPoint>? Path = null,
  string? Signal = null, string? Key = null, EnvironmentPolicy? Rules = null, Box? Drop = null);
