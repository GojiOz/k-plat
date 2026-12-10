namespace KPlat.Engine;

public sealed class EnvironmentDefinition {
  public bool Enabled { get; }
  public string Source { get; }
  public IReadOnlyList<EnvironmentObject> Objects { get; }
  public Box? Goal { get; }

  public EnvironmentDefinition(EnvironmentRulesPatch? game, EnvironmentRulesPatch? scene,
    IReadOnlyDictionary<string, EnvironmentSpec> catalog, IEnumerable<EnvironmentPlacement> placements,
    Box bounds, Box? goal = null) {
    CombatValidation.Require(scene?.Available is null, "environment.available is game-only.");
    CombatValidation.Require(game?.Available == true || scene?.Enabled != true && game?.Enabled != true,
      "Environment cannot be enabled when unavailable.");
    Enabled = game?.Available == true && (scene?.Enabled ?? game.Enabled ?? false);
    Source = game?.Available != true ? "availability" : scene?.Enabled != null ? "scene" :
      game.Enabled != null ? "game" : "engine";
    Goal = goal;
    if (goal is Box area) EnvironmentValidation.Area(area, bounds, "environment goal");

    foreach (var (id, spec) in catalog) EnvironmentValidation.Spec(id, spec);
    var objects = new List<EnvironmentObject>();
    var ids = new HashSet<string>(StringComparer.Ordinal);
    foreach (EnvironmentPlacement placement in placements.OrderBy(p => p.Id, StringComparer.Ordinal)) {
      CombatValidation.Id(placement.Id);
      CombatValidation.Require(ids.Add(placement.Id), $"Duplicate environment placement '{placement.Id}'.");
      CombatValidation.Id(placement.Object);
      CombatValidation.Require(catalog.TryGetValue(placement.Object, out var spec), $"{placement.Id}: unknown environment object '{placement.Object}'.");
      EnvironmentValidation.Placement(placement, spec!, bounds);
      var sources = new Dictionary<string, string>(StringComparer.Ordinal);
      var layers = new[] { game?.Objects, scene?.Objects, spec!.Rules, placement.Rules };
      bool Resolve(string field, Func<EnvironmentPolicy, bool?> get, bool fallback) {
        string[] names = ["game", "scene", "archetype", "placement"];
        for (int i = layers.Length - 1; i >= 0; i--) {
          if (layers[i] is not { } layer || get(layer) is not bool value) continue;
          sources[field] = names[i];
          return value;
        }
        sources[field] = "engine";
        return fallback;
      }
      objects.Add(new(placement with { Path = Copy(placement.Path) },
        spec with { Teams = Copy(spec.Teams), Hits = Copy(spec.Hits) },
        Resolve("enabled", r => r.Enabled, true), Resolve("damage", r => r.Damage, true),
        Resolve("reset", r => r.Reset, false), new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(sources)));
    }
    EnvironmentValidation.References(objects);
    Objects = objects.AsReadOnly();
  }

  private static IReadOnlyList<T>? Copy<T>(IReadOnlyList<T>? values) =>
    values is null ? null : Array.AsReadOnly(values.ToArray());

  public void ValidateGeometry(IEnumerable<Shape> geometry) {
    var shapes = geometry.ToArray();
    foreach (var obj in Objects) {
      var placement = obj.Placement;
      CombatValidation.Require(shapes.All(s => s.Id != placement.Id), $"{placement.Id}: duplicates a terrain ID.");
      if (!Enabled || !obj.Enabled) continue;
      var state = new EnvironmentState(obj);
      CombatValidation.Require(state.Collider is null || !shapes.Any(s => s.Surface == Surface.Solid &&
        s.Bounds.Overlaps(state.Area)), $"{placement.Id}: collider starts inside static terrain.");
      if (placement.Drop is Box drop)
        CombatValidation.Require(!shapes.Any(s => s.Surface == Surface.Solid && s.Bounds.Overlaps(drop)),
          $"{placement.Id}: reward drop starts inside static terrain.");
    }
    var active = Objects.Where(o => Enabled && o.Enabled).Select(o => new EnvironmentState(o))
      .Where(o => o.Collider?.Surface == Surface.Solid).ToArray();
    for (int i = 0; i < active.Length; i++)
      for (int j = i + 1; j < active.Length; j++)
        CombatValidation.Require(!active[i].Area.Overlaps(active[j].Area),
          $"{active[i].Definition.Placement.Id}: overlaps {active[j].Definition.Placement.Id}.");
  }

  public void ValidatePaths(IEnumerable<Shape> geometry) {
    Shape[] solids = geometry.Where(shape => shape.Surface == Surface.Solid).ToArray();
    foreach (var obj in Objects.Where(obj => Enabled && obj.Enabled && obj.Placement.Path is not null)) {
      var placement = obj.Placement;
      var path = placement.Path!;
      int segments = obj.Spec.Travel == "loop" ? path.Count : path.Count - 1;
      for (int i = 0; i < segments; i++) {
        Box from = placement.Area with { X = path[i].X, Y = path[i].Y };
        var delta = path[(i + 1) % path.Count].Vector - path[i].Vector;
        foreach (var shape in solids)
          CombatValidation.Require(EnvironmentSweep.Time(from, delta, shape.Bounds) > 1,
            $"{placement.Id}: path segment {i + 1} crosses solid '{shape.Id}'.");
      }
    }
  }

  public void ValidateRespawn(Box body) {
    foreach (var obj in Objects.Where(o => Enabled && o.Enabled)) {
      var p = obj.Placement;
      bool hazardous = obj.Damage && obj.Spec.Kind is ("hazard" or "trap" or "crusher") &&
        (obj.Spec.Damage > 0 || obj.Spec.Lethal) && (obj.Spec.Teams?.Contains("player") ?? true);
      if (hazardous) CombatValidation.Require(!p.Area.Overlaps(body), $"{p.Id}: dangerous respawn position.");
      if (p.Path is not { } path) continue;
      int segments = obj.Spec.Travel == "loop" ? path.Count : path.Count - 1;
      for (int i = 0; i < segments; i++) {
        var area = p.Area with { X = path[i].X, Y = path[i].Y };
        var shift = path[(i + 1) % path.Count].Vector - path[i].Vector;
        CombatValidation.Require(EnvironmentSweep.Time(area, shift, body) > 1,
          $"{p.Id}: mobile collider crosses a respawn position.");
      }
    }
  }
}
