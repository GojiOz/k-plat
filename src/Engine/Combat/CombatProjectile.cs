using System.Numerics;

namespace KPlat.Engine;

public sealed class CombatProjectile(string owner, string team, Vector2 origin, Vector2 velocity,
  ProjectileSpec spec, MoveSpec move) {
  public string Owner { get; } = owner;
  public string Team { get; } = team;
  public Vector2 Position { get; internal set; } = origin;
  public Vector2 Previous { get; internal set; } = origin;
  public Vector2 Velocity { get; } = velocity;
  public int Remaining { get; internal set; } = spec.Lifetime;
  internal CharacterRun? Credit { get; init; }
  internal int Born { get; set; }
  public ProjectileSpec Spec { get; } = spec;
  public MoveSpec Move { get; } = move;
  public Box Bounds => new(Position.X - Spec.Radius, Position.Y - Spec.Radius, 2 * Spec.Radius, 2 * Spec.Radius);
  internal HashSet<string> Hits { get; } = new(StringComparer.Ordinal);
}
