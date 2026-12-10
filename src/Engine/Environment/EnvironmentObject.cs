namespace KPlat.Engine;

public sealed record EnvironmentObject(EnvironmentPlacement Placement, EnvironmentSpec Spec,
  bool Enabled, bool Damage, bool Reset, IReadOnlyDictionary<string, string> Sources);
