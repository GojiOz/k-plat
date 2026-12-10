using System.Numerics;

namespace KPlat.Engine;

public sealed class SceneDefinition {
  public TraversalDefinition? Traversal { get; }
  public string Id { get; }
  public SceneMarkers? Markers { get; }
  public Box Bounds { get; }
  public IReadOnlyList<Shape> Geometry { get; }
  public Vector2 Entry { get; }
  public CombatCourse? Combat { get; }
  public EnvironmentDefinition? Environment { get; }
  public PhysicalDefinition? Physical { get; }

  public SceneDefinition(string id, Box bounds, IEnumerable<Shape> geometry, Vector2 entry,
    CombatCourse? combat = null, EnvironmentDefinition? environment = null, PhysicalDefinition? physical = null,
    TraversalDefinition? traversal = null, SceneMarkers? markers = null) {
    Id = id;
    Bounds = bounds;
    Geometry = Array.AsReadOnly(geometry.ToArray());
    Entry = entry;
    Combat = combat;
    Environment = environment;
    Physical = physical;
    Traversal = traversal;
    Markers = markers;
    environment?.ValidateGeometry(Geometry);
    physical?.ValidateGeometry(this);
    traversal?.ValidateGeometry(this);
  }
}
