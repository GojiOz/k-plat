using System.Numerics;

namespace KPlat.Engine;

public sealed class PhysicalDefinition {
  public bool Enabled { get; }
  public string Source { get; }
  public PhysicalSettings Player { get; }
  public IReadOnlyList<PhysicalProp> Props { get; }
  public IEnumerable<string> PropIds => catalog.Keys;
  private readonly IReadOnlyDictionary<string, PhysicalSpec> catalog;
  private readonly bool combat;
  private readonly PhysicalRulesPatch? game;
  private readonly PhysicalRulesPatch? scene;

  public PhysicalDefinition(PhysicalRulesPatch? game, PhysicalRulesPatch? scene,
    IReadOnlyDictionary<string, PhysicalSpec> catalog, IEnumerable<PhysicalPlacement> placements,
    bool combat, PhysicalPolicy? playerPlacement = null) {
    this.game = game;
    this.catalog = catalog;
    this.combat = combat;
    this.scene = scene;
    CombatValidation.Require(scene?.Available is null, "physical.available is game-only.");
    CombatValidation.Require(game?.Available == true || scene?.Enabled != true && game?.Enabled != true,
      "Physical interactions cannot be enabled when unavailable.");
    Enabled = game?.Available == true && (scene?.Enabled ?? game.Enabled ?? false);
    Source = game?.Available != true ? "availability" : scene?.Enabled != null ? "scene" :
      game.Enabled != null ? "game" : "engine";
    Player = Actor(true, null, playerPlacement);
    _ = Actor(false, null, null);
    _ = PhysicalSettings.Resolve(game?.Props, scene?.Props);
    foreach (var (id, spec) in catalog) {
      CombatValidation.Id(id);
      CombatValidation.Id(spec.Team);
      CombatValidation.Id(spec.Art);
      CombatValidation.Require(!spec.Art.Contains(':') && spec.Width is >= 1 and <= 512 &&
        spec.Height is >= 1 and <= 512 && spec.Gravity is >= 0 and <= 16000 &&
        spec.Friction is >= 0 and <= 16000 && spec.Traction is >= 0 and <= 4 &&
        spec.Surface is "solid" or "oneWay" && spec.FallDamage is >= 0 and <= 10000 &&
        spec.FallThreshold is >= 0 and <= 2400 &&
        (spec.Hp is null or (> 0 and <= 10000)), $"{id}: invalid physical prop definition.");
      _ = PhysicalSettings.Resolve(null, null, spec.Rules);
    }
    var ids = new HashSet<string>(StringComparer.Ordinal);
    Props = Array.AsReadOnly(placements.OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => {
      CombatValidation.Id(p.Id);
      CombatValidation.Require(ids.Add(p.Id), $"{p.Id}: duplicate physical placement.");
      return ResolveProp(p);
    }).ToArray());
  }

  public PhysicalSettings Actor(bool player, PhysicalPolicy? archetype, PhysicalPolicy? placement, PhysicalPolicy? form = null) =>
    form is null
      ? PhysicalSettings.Resolve(player ? game?.Player : game?.Actors, player ? scene?.Player : scene?.Actors, archetype, placement)
      : PhysicalSettings.Resolve(player ? game?.Player : game?.Actors, player ? scene?.Player : scene?.Actors, archetype, form, placement);

  internal bool Accepts(PhysicalProp prop) =>
    catalog.TryGetValue(prop.Placement.Prop, out var spec) && spec == prop.Spec &&
    (combat || prop.Settings.Values.ThrowDamage == 0 && spec.FallDamage == 0);

  internal PhysicalProp ResolveProp(PhysicalPlacement p) {
    CombatValidation.Require(catalog.TryGetValue(p.Prop, out PhysicalSpec? spec), $"{p.Id}: unknown prop {p.Prop}.");
    var settings = PhysicalSettings.Resolve(game?.Props, scene?.Props, spec!.Rules, p.Rules);
    var rule = settings.Values;
    CombatValidation.Require(!Enabled || rule.Enabled != true || combat || rule.ThrowDamage == 0 && spec.FallDamage == 0,
      $"{p.Id}: damaging throws and falls require combat.");
    CombatValidation.Require(!spec.Rooted || rule.Lift == true && rule.Push == false && rule.Pull == false,
      $"{p.Id}: rooted props require lift and cannot push or pull.");
    CombatValidation.Require(spec.Surface != "oneWay" || rule.Push == false && rule.Pull == false,
      $"{p.Id}: one-way prop bodies cannot be pushed or pulled.");
    CombatValidation.Require(rule.BlocksPlatforms == true || spec.Surface == "oneWay",
      $"{p.Id}: solid props must block moving geometry.");
    CombatValidation.Require(rule.SelfDamage == 0 || spec.Hp.HasValue, $"{p.Id}: self damage requires HP.");
    return new PhysicalProp(p, spec, settings);
  }

  internal void ValidateGeometry(SceneDefinition definition) {
    var initial = new List<Box>();
    foreach (var item in Props) {
      var p = item.Placement;
      var spec = item.Spec;
      var size = new Vector2(spec.Width, spec.Height);
      var feet = new Vector2(p.X, p.Y);
      var box = new Box(p.X - spec.Width / 2, p.Y - spec.Height, spec.Width, spec.Height);
      EnvironmentValidation.Area(box, definition.Bounds, p.Id);
      CombatValidation.Require(!definition.Geometry.Any(s => s.Id == p.Id) &&
        definition.Environment?.Objects.Any(o => o.Placement.Id == p.Id) != true &&
        definition.Combat?.Actors?.Any(a => a.Id == p.Id) != true && p.Id != "player",
        $"{p.Id}: physical placement ID conflicts with another placement.");
      if (!Enabled || item.Settings.Values.Enabled != true) continue;
      CombatValidation.Require(CombatValidation.Safe(definition, feet, size) && !initial.Any(b => b.Overlaps(box)) &&
        !(definition.Environment?.Enabled == true && definition.Environment.Objects.Where(o => o.Enabled)
          .Select(o => new EnvironmentState(o).Collider).OfType<Shape>()
          .Any(s => s.Surface == Surface.Solid && s.Bounds.Overlaps(box) ||
            s.Surface == Surface.OneWay && s.Bounds.OverlapsX(box.X, box.Right) &&
              box.Y < s.Bounds.Y && box.Bottom > s.Bounds.Y)),
        $"{p.Id}: unsafe initial prop placement.");
      initial.Add(box);
    }
  }
}
