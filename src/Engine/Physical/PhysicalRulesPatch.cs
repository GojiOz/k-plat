namespace KPlat.Engine;

public sealed record PhysicalRulesPatch(bool? Available = null, bool? Enabled = null,
  PhysicalPolicy? Player = null, PhysicalPolicy? Actors = null, PhysicalPolicy? Props = null);
