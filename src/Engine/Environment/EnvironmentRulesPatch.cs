namespace KPlat.Engine;

public sealed record EnvironmentRulesPatch(bool? Available = null, bool? Enabled = null,
  EnvironmentPolicy? Objects = null);
