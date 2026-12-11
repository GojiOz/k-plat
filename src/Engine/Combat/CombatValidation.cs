using System.Numerics;

namespace KPlat.Engine;

public static class CombatValidation {
  public static void ActorTraversal(string id, ActorSpec spec, TraversalSettings? traversal) {
    if (traversal is { GravityStartsUp: true } or { GravityZones: true })
      Require(spec.Behavior != "airborne" && spec.Phases?.Any(p => p.Behavior == "airborne") != true,
        $"{id}: scripted airborne AI cannot use a gravity zone or inverted spawn.");
  }

  public static void Catalog(CombatCatalog catalog) {
    Require(catalog.Actors is not null && catalog.Moves is not null && catalog.Projectiles is not null,
      "Catalog requires actors, moves and projectiles.");
    foreach (var (id, p) in catalog.Projectiles!) {
      Id(id);
      Id(p.Art);
      Require(p.Speed is > 0 and <= 48000 && p.Lifetime is >= 1 and <= 3600 &&
        p.Radius is > 0 and <= 128 && p.Aim is "horizontal" or "eightWay", $"{id}: invalid projectile.");
    }
    foreach (var (id, m) in catalog.Moves!) {
      Id(id);
      Id(m.DamageType);
      Require(m.Startup is >= 0 and <= 3600 && m.Active is >= 1 and <= 3600 &&
        m.Recovery is >= 0 and <= 3600 && m.Cooldown is >= 0 and <= 3600 &&
        m.Restriction is "any" or "ground" or "air" && m.Damage is >= 0 and <= 10000 &&
        m.Targets is "opponents" or "allies" or "all" && m.AmmoCost is >= 0 and <= 9999 &&
        m.KnockX is >= 0 and <= 2400 && m.KnockY is >= 0 and <= 2400 &&
        m.HitStop is >= 0 and <= 120 &&
        (m.Volume.HasValue ^ (m.Projectile is not null)), $"{id}: invalid move.");
      if (m.Volume is Box volume) Rectangle(volume);
      if (m.Projectile is string projectile) Require(catalog.Projectiles!.ContainsKey(projectile), $"{id}: unknown projectile '{projectile}'.");
      if (m.Chain is string chain)
        Require(catalog.Moves.ContainsKey(chain) && m.Recovery > 0, $"{id}: chain requires a known move and recovery.");
    }
    foreach (var (id, a) in catalog.Actors!) {
      Require(a.Abilities is null || a.Team != "player", $"{id}: controlled abilities belong in the character catalog.");
      _ = a.Abilities?.Create();
      _ = PhysicalSettings.Resolve(null, null, a.Physical);
      if (a.Traversal is { } traversal) TraversalSettings.Validate(traversal, id);
      Id(id);
      Id(a.Team);
      Id(a.Art);
      Require(a.Width is >= 1 and <= 512 && a.Height is >= 1 and <= 512 &&
        Behavior(a.Behavior) && a.Sight is >= 0 and <= 4096 && a.Deaggro >= a.Sight && a.Deaggro <= 4096 &&
        a.Range is >= 0 and <= 4096 && a.Roam is >= 0 and <= 1024 &&
        a.Contact is >= 0 and <= 10000 && a.Stomp is >= 0 and <= 10000 && a.Bounce is > 0 and <= 2400 &&
        a.ChargeTicks is >= 1 and <= 3600 && a.Ammo is null or >= 0 and <= 9999 &&
        a.MuzzleX is >= -512 and <= 512 && a.MuzzleY is >= -512 and <= 512 &&
        a.Score is >= 0 and <= 100000, $"{id}: invalid actor.");
      if (a.Hurt is Box hurt) Rectangle(hurt);
      if (a.Movement is { } movement) RuleResolver.ValidateMovementPatch(movement);
      CombatRuleResolver.Actor(false, a.Rules, null);
      foreach (string? move in new[] { a.Attack, a.Melee, a.AirMelee, a.Shot, a.Charged })
        Require(move is null || catalog.Moves!.ContainsKey(move), $"{id}: unknown move '{move}'.");
      foreach (string move in new[] { a.Melee, a.AirMelee }.OfType<string>())
        Require(catalog.Moves![move].Volume.HasValue, $"{id}: melee requires a volume.");
      foreach (string move in new[] { a.Shot, a.Charged }.OfType<string>())
        Require(catalog.Moves![move].Projectile is not null, $"{id}: shot requires a projectile.");
      Require(a.Charged is null || a.Shot is not null, $"{id}: charged move needs a normal shot.");
      if (a.Resistance is not null)
        foreach (var (type, factor) in a.Resistance) {
          Id(type);
          Require(factor is >= 0 and <= 10, $"{id}: invalid resistance for {type}.");
        }
      if (a.Phases is { } phases) {
        Require(phases.Length == 2 && phases[0].Threshold == 1 &&
          phases[1].Threshold is > 0 and < 1, $"{id}: expected two descending phase thresholds starting at 1.");
        foreach (BossPhase p in phases)
          Require(p.Attack is not null && catalog.Moves!.ContainsKey(p.Attack) && Behavior(p.Behavior) &&
            p.Period is >= 2 and <= 3600 && p.OpenTicks > 0 && p.OpenTicks < p.Period, $"{id}: invalid boss phase.");
      }
    }
  }

  private static bool Behavior(string behavior) => behavior is "stationary" or "patrol" or "pursue" or "airborne";

  public static void Course(SceneDefinition scene, CombatCatalog catalog) {
    CombatCourse course = scene.Combat!;
    Require(course.Actors is not null, "Combat course requires actors.");
    HashSet<string> ids = new(StringComparer.Ordinal) { "player" };
    foreach (ActorPlacement p in course.Actors!) {
      Id(p.Id);
      Require(ids.Add(p.Id), $"Duplicate placement '{p.Id}'.");
      Require(p.Actor is not null && catalog.Actors.ContainsKey(p.Actor), $"{p.Id}: unknown actor '{p.Actor}'.");
      Position(scene.Bounds, p.X, p.Y);
      ActorSpec a = catalog.Actors[p.Actor!];
      Require(Safe(scene, new(p.X, p.Y), new(a.Width, a.Height)), $"{p.Id}: unsafe actor spawn.");
    }
    foreach (CheckpointSpec c in course.Checkpoints ?? []) {
      Id(c.Id);
      Require(ids.Add(c.Id), $"Duplicate checkpoint '{c.Id}'.");
      Rectangle(c.Area, scene.Bounds);
      Position(scene.Bounds, c.X, c.Y);
    }
    foreach (PickupSpec p in course.Pickups ?? []) {
      Id(p.Id);
      Require(ids.Add(p.Id) && p.Hp is >= 0 and <= 10000 && p.Ammo is >= 0 and <= 9999,
        $"{p.Id}: invalid pickup or duplicate ID.");
      Rectangle(p.Area, scene.Bounds);
    }
    if (course.Goal is Box goal) Rectangle(goal, scene.Bounds);
  }

  public static void Id(string value) => Require(!string.IsNullOrWhiteSpace(value) &&
    value.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '.' or '_' or '-'), $"Invalid ID '{value}'.");

  private static void Position(Box bounds, float x, float y) => Require(
    x >= bounds.X && x < bounds.Right && y >= bounds.Y && y < bounds.Bottom, "Spawn outside scene bounds.");

  private static void Rectangle(Box box, Box? bounds = null) {
    Box area = bounds ?? new(-1024, -1024, 2048, 2048);
    Require(box.Width > 0 && box.Height > 0 && box.X >= area.X && box.Y >= area.Y &&
      box.Right <= area.Right && box.Bottom <= area.Bottom, "Invalid or out-of-bounds box.");
  }

  public static void Require(bool condition, string message) {
    if (!condition) throw new InvalidDataException(message);
  }

  public static bool Safe(SceneDefinition scene, Vector2 feet, Vector2 size) {
    Box body = new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    Box bounds = scene.Bounds;
    return body.X >= bounds.X && body.Right <= bounds.Right && body.Y >= bounds.Y && body.Bottom <= bounds.Bottom &&
      !scene.Geometry.Any(s => s.Surface == Surface.Solid && s.Bounds.Overlaps(body) ||
        s.IsSlope && feet.X >= s.Bounds.X && feet.X <= s.Bounds.Right &&
        body.Bottom > s.Floor(feet.X) && body.Y < s.Bounds.Bottom ||
        s.Surface == Surface.OneWay && s.Bounds.OverlapsX(body.X, body.Right) &&
        body.Y < s.Bounds.Y && body.Bottom > s.Bounds.Y);
  }
}
