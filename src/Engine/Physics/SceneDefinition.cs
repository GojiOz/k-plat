using System.Numerics;

namespace KPlat.Engine;

public sealed class SceneDefinition(string id, Box bounds, IEnumerable<Shape> geometry, Vector2 entry, CombatCourse? combat = null) {
  public string Id { get; } = id;
  public Box Bounds { get; } = bounds;
  public IReadOnlyList<Shape> Geometry { get; } = Array.AsReadOnly(geometry.ToArray());
  public Vector2 Entry { get; } = entry;
  public CombatCourse? Combat { get; } = combat;
}
