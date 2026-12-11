using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record TiledMap(SceneDefinition Scene, MapVisuals Visuals, CombatCourse? Combat,
  EnvironmentLayoutData? Environment, PhysicalPlacement[] Props, TraversalRegion[] Regions, ExoticCourseData Exotic, IReadOnlySet<string> Ids, VehiclePlacement[] Vehicles);
