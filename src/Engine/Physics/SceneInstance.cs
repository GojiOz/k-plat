using System.Numerics;

namespace KPlat.Engine;

public sealed class SceneInstance {
  public SceneDefinition Definition { get; }
  public EnvironmentScene? Environment { get; }
  public IEnumerable<Shape> Geometry => Environment is null ? Definition.Geometry :
    Definition.Geometry.Concat(Environment.Objects.Select(o => o.Collider).OfType<Shape>());
  public CombatScene? Combat { get; private set; }

  public SceneInstance(SceneDefinition definition) {
    Definition = definition;
    if (definition.Environment is { Enabled: true } environment) Environment = new(this, environment);
  }

  private bool BlocksRise(Box body, float floor) =>
    Geometry.Any(shape => shape.Surface == Surface.Solid &&
      shape.Bounds.OverlapsX(body.X, body.Right) &&
      shape.Bounds.Bottom <= body.Y && shape.Bounds.Bottom > floor - body.Height);

  internal bool CanTransport(Motor actor, Vector2 delta, string platform) {
    Box start = actor.Collider;
    Box end = EnvironmentSweep.Offset(start, delta);
    Box bounds = Definition.Bounds;
    if (end.X < bounds.X || end.Right > bounds.Right || end.Y < bounds.Y) return false;
    foreach (Shape shape in Geometry) {
      if (shape.Id == platform) continue;
      if (shape.Surface == Surface.Solid && EnvironmentSweep.Time(start, delta, shape.Bounds) <= 1) return false;
      if (shape.IsSlope && actor.Feet.X + delta.X >= shape.Bounds.X && actor.Feet.X + delta.X <= shape.Bounds.Right &&
          end.Bottom > shape.Floor(actor.Feet.X + delta.X) + 0.001f && end.Y < shape.Bounds.Bottom) return false;
      if (shape.Surface != Surface.OneWay || delta.Y <= 0 || actor.IgnoredPlatform?.Id == shape.Id) continue;
      float time = (shape.Bounds.Y - start.Bottom) / delta.Y;
      if (time >= 0 && time < 1 && shape.Bounds.OverlapsX(start.X + delta.X * time, start.Right + delta.X * time))
        return false;
    }
    return true;
  }

  private static bool Connected(Shape previous, Shape candidate) {
    if (ReferenceEquals(previous, candidate)) return previous.IsSlope;
    if (!previous.IsSlope && !candidate.IsSlope) return false;
    float edge = previous.Bounds.Right == candidate.Bounds.X ? candidate.Bounds.X : previous.Bounds.X;
    return (previous.Bounds.Right == candidate.Bounds.X || previous.Bounds.X == candidate.Bounds.Right) &&
      previous.Floor(edge) == candidate.Floor(edge);
  }

  public CombatScene EnableCombat(CombatCatalog catalog, CombatRules rules,
    IEnumerable<CombatSpawn> spawns, CombatSpawn player) {
    if (!rules.Enabled || Definition.Combat is null || Combat is not null)
      throw new InvalidOperationException("Combat requires an enabled course and a new scene instance.");
    Combat = new(this, catalog, rules, spawns, player);
    return Combat;
  }

  private static bool Joined(Shape slope, Shape flat, float edge) =>
    slope.IsSlope && flat.Surface == Surface.Solid &&
    (slope.Bounds.X == edge || slope.Bounds.Right == edge) && slope.Floor(edge) == flat.Bounds.Y;

  public void Move(Motor actor, float seconds, float belt = 0) {
    Vector2 motion = (actor.Velocity + new Vector2(belt, 0)) * seconds;
    int steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(Math.Abs(motion.X), Math.Abs(motion.Y)) / 4));
    actor.WallNormal = Vector2.Zero;
    actor.CeilingNormal = Vector2.Zero;
    for (int i = 0; i < steps; i++) {
      float dx = actor.WallNormal == Vector2.Zero ? motion.X / steps : 0;
      float dy = actor.CeilingNormal == Vector2.Zero ? motion.Y / steps : 0;
      float startX = actor.Feet.X;
      MoveHorizontal(actor, dx);
      MoveVertical(actor, actor.Feet.X - startX, dy);
    }
  }

  private void MoveHorizontal(Motor actor, float dx) {
    if (dx == 0) return;
    Vector2 feet = actor.Feet;
    Box body = actor.Collider;
    float x = feet.X + dx;
    foreach (Shape shape in Geometry) {
      if (shape.Surface != Surface.Solid || !shape.Bounds.OverlapsY(body.Y, body.Bottom)) continue;
      float edge = dx > 0 ? shape.Bounds.X : shape.Bounds.Right;
      if (actor.Support is Shape support && Joined(support, shape, edge)) continue;
      float lead = dx > 0 ? body.Right : body.X;
      if ((edge - lead) * dx >= 0 && (edge - lead - dx) * dx < 0) {
        float limit = edge - MathF.CopySign(body.Width / 2, dx);
        x = dx > 0 ? Math.Min(x, limit) : Math.Max(x, limit);
      }
    }
    actor.Feet = new(x, feet.Y);
    if (x != feet.X + dx) {
      actor.WallNormal = new(-MathF.Sign(dx), 0);
      actor.Velocity = actor.Velocity with { X = 0 };
    }
  }

  private void MoveVertical(Motor actor, float dx, float dy) {
    Box body = actor.Collider;
    Vector2 feet = actor.Feet;
    Shape? previous = actor.Support;
    float target = feet.Y + dy;
    Shape? floor = null;
    if (dy >= 0) {
      Shape? ramp = null;
      foreach (Shape shape in Geometry) {
        if (shape.IsSlope && feet.X >= shape.Bounds.X && feet.X <= shape.Bounds.Right) {
          ramp = shape;
          break;
        }
      }

      foreach (Shape shape in Geometry) {
        Box bounds = shape.Bounds;
        if (shape.Id == actor.IgnoredPlatform?.Id) continue;
        if (shape.IsSlope ? feet.X < bounds.X || feet.X > bounds.Right : !bounds.OverlapsX(body.X, body.Right))
          continue;
        float height = shape.Floor(feet.X);
        if (ramp is not null && !shape.IsSlope &&
            ((feet.X < bounds.X && Joined(ramp, shape, bounds.X)) ||
             (feet.X > bounds.Right && Joined(ramp, shape, bounds.Right))))
          continue;
        bool follow = previous is not null && Connected(previous, shape) &&
          Math.Abs(height - feet.Y) <= Math.Abs(dx) + 0.01f;
        // A ramp can lift the feet horizontally into a separate ceiling.
        if (follow && dx != 0 && height < feet.Y && BlocksRise(body, height)) {
          actor.Feet = feet with { X = feet.X - dx };
          actor.WallNormal = new(-MathF.Sign(dx), 0);
          actor.Velocity = actor.Velocity with { X = 0 };
          MoveVertical(actor, 0, dy);
          return;
        }
        bool crossed = feet.Y <= height + 0.001f && target >= height;
        if ((follow || crossed) && (floor is null || height < floor.Floor(feet.X))) floor = shape;
      }
      if (floor is not null) {
        target = floor.Floor(feet.X);
        actor.Velocity = actor.Velocity with { Y = 0 };
      }
    } else {
      Shape? ceiling = null;
      float rise = actor.Velocity.Y;
      foreach (Shape shape in Geometry) {
        if (shape.Surface != Surface.Solid || !shape.Bounds.OverlapsX(body.X, body.Right)) continue;
        float underside = shape.Bounds.Bottom;
        if (body.Y >= underside && target - body.Height < underside) {
          target = underside + body.Height;
          ceiling = shape;
          actor.CeilingNormal = Vector2.UnitY;
          actor.Velocity = actor.Velocity with { Y = 0 };
        }
      }
      if (ceiling is not null) Environment?.Head(actor, ceiling, rise);
    }
    actor.Support = floor;
    actor.Feet = new(feet.X, target);
    if (actor.IgnoredPlatform is Shape ignored &&
        (actor.Collider.Y >= (Environment?.DropClearance(ignored) ?? ignored.Bounds.Y) ||
         actor.Support is not null || !ignored.Bounds.OverlapsX(body.X, body.Right)))
      actor.IgnoredPlatform = null;
  }

  public bool Safe(Vector2 feet, Vector2 size) {
    var body = new Box(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    return CombatValidation.Safe(Definition, feet, size) &&
      !(Environment?.Objects.Any(o => o.Collider is { } shape &&
      (shape.Surface == Surface.Solid && shape.Bounds.Overlaps(body) ||
       shape.Surface == Surface.OneWay && shape.Bounds.OverlapsX(body.X, body.Right) &&
       body.Y < shape.Bounds.Y && body.Bottom > shape.Bounds.Y)) ?? false);
  }

  public Motor Spawn(Vector2 size) => Spawn(size, Definition.Entry);

  public Motor Spawn(Vector2 size, Vector2 feet) {
    Motor actor = new(feet, size);
    MoveVertical(actor, 0, 0);
    return actor;
  }

  public void TickMovement(Motor actor, Tuning tuning, Actions held, Actions pressed) {
    if (Environment is { } environment) {
      Vector2 size = actor.Size;
      Vector2 entry = Definition.Entry;
      environment.Begin([new(actor, "player")], new(entry.X - size.X / 2, entry.Y - size.Y, size.X, size.Y));
    }
    actor.Tick(this, tuning, held, pressed);
    Environment?.TickSurfaces(_ => true);
    Environment?.Finish(actor, pressed, _ => true);
  }
}
