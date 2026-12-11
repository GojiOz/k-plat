using System.Numerics;

namespace KPlat.Engine;

public sealed class PhysicalTarget {
  public string Id { get; }
  internal bool Travelled { get; set; }
  public string? Origin { get; internal set; }
  public int Lifetime { get; internal set; }
  public PhysicalProp? Prop { get; }
  public CombatActor? Actor { get; }
  public Motor Motor { get; }
  public PhysicalSettings Settings { get; }
  public string Team => Actor?.Spec.Team ?? Prop!.Spec.Team;
  public bool Held { get; internal set; }
  public bool Settling { get; internal set; }
  public bool Separating => SeparatingFrom is not null;
  public bool Thrown { get; internal set; }
  public string? Thrower { get; internal set; }
  public string? ThrowTeam { get; internal set; }
  public IReadOnlySet<string> Hits => Registry;
  public bool Present { get; internal set; } = true;
  public float? Hp { get; internal set; }
  public bool ResetPending { get; internal set; }
  public bool Rooted { get; internal set; }
  public int Rearm { get; internal set; }
  public int Recovery { get; internal set; }
  public int Flight { get; internal set; }
  internal CharacterRun? ThrowCredit { get; set; }
  internal bool FallingAttack { get; set; }
  internal Motor? SeparatingFrom { get; set; }
  internal bool WasThrown { get; set; }
  internal Box Previous { get; set; }
  internal HashSet<string> Registry { get; } = new(StringComparer.Ordinal);
  internal string ShapeId => Id;
  internal string HitId => $"{Id}/{Lifetime}";
  internal Shape? Collider => Present && !Held && (Actor is null || Actor.Alive && !Settling) ?
    Actor is null ? new(ShapeId, Motor.Collider, Prop!.Spec.Surface == "oneWay" ? Surface.OneWay : Surface.Solid) :
    Settings.Values.Rideable == true && Settings.Values.Top == "ride" ? new(ShapeId, Motor.Collider, Surface.OneWay) : null : null;

  internal PhysicalTarget(PhysicalProp prop) {
    Prop = prop;
    Id = prop.Placement.Id;
    Lifetime = 1;
    Settings = prop.Settings;
    Motor = new(new(prop.Placement.X, prop.Placement.Y), new(prop.Spec.Width, prop.Spec.Height));
    Hp = prop.Spec.Hp;
    Rooted = prop.Spec.Rooted;
    Previous = Motor.Collider;
  }

  internal PhysicalTarget(CombatActor actor, PhysicalSettings settings, int lifetime) {
    Actor = actor;
    Id = actor.Spawn.Id;
    Lifetime = lifetime;
    Settings = settings;
    Motor = actor.Motor;
    Previous = Motor.Collider;
  }
}
