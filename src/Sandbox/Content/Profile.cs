using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record Profile(string Id, string Name, TuningPatch Movement, string? Actor = null, bool CombatOnly = false,
  TraversalPatch? Traversal = null, bool TraversalOnly = false, bool ExoticOnly = false);
