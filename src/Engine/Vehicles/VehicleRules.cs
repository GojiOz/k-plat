namespace KPlat.Engine;

public sealed record VehicleRules(bool? Available = null, bool? Enabled = null, bool? ShowHud = null,
  VehiclePolicy? Defaults = null);
