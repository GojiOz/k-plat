using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record ScenePatch(SceneRules? Rules, TuningPatch? Placement, string? CombatCourse = null, ActorPolicy? Player = null,
  string? EnvironmentCourse = null, string? PhysicalCourse = null, PhysicalPolicy? PhysicalPlayer = null,
  string? TraversalCourse = null, TraversalPatch? TraversalPlayer = null, string? ExoticCourse = null, string? Map = null, string? VehicleCourse = null,
  Dictionary<string, EnvironmentPoint>? SaveEntries = null, SavePoint[]? SavePoints = null, DialoguePlacement[]? Dialogue = null, EventTrigger[]? Events = null);
