namespace KPlat.Engine;

public sealed record TraversalRules(bool? Available = null, bool? Enabled = null, bool? ShowHud = null,
  TraversalPatch? Player = null, TraversalPatch? Enemies = null);
