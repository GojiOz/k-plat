using System.Numerics;

namespace KPlat.Engine;

public sealed class CombatActor {
  public CombatSpawn Spawn { get; }
  public Motor Motor { get; }
  public ActorSpec Spec => Spawn.Spec;
  public ResolvedActorPolicy Policy => Spawn.Policy;
  public float MaxHp => Policy.Damage == "oneHit" ? 1 : Motor.Character?.Rpg?.Resolve("hp", Policy.Hp, 1, 100000) ?? Policy.Hp;
  public float Hp { get; internal set; }
  internal CharacterRun? DefeatedBy { get; set; }
  public bool Alive => Hp > 0;
  public int? Ammo { get; internal set; }
  public int Iframes { get; internal set; }
  public int Flash { get; internal set; }
  public int Cooldown { get; internal set; }
  public int Charge { get; internal set; }
  public AttackState? Attack { get; internal set; }
  public int? StoredAmmo { get; internal set; }
  public bool Aggro { get; internal set; }
  public int Direction { get; internal set; } = 1;
  public int PhaseIndex { get; internal set; }
  public int PhaseAge { get; internal set; }
  public BossPhase? Boss => Spec.Phases?[PhaseIndex];
  public bool Vulnerable => Boss is not { } phase || PhaseAge % phase.Period >= phase.Period - phase.OpenTicks;
  public Box Hurtbox {
    get {
      if (Motor.Locomotion?.Exotic.Face is not null) return Motor.Collider;
      Box shape = Spec.Hurt ?? new(-Spec.Width / 2, -Spec.Height, Spec.Width, Spec.Height);
      if (Motor.IsCrouched && Motor.Locomotion?.Settings.CrouchHurtHeight is > 0 and var height)
        shape = shape with { Y = shape.Bottom - height, Height = height };
      return WorldBox(shape);
    }
  }
  public Box? Hitbox => Attack?.Spec.Volume is Box volume
    ? WorldBox(volume with { X = Attack.Facing > 0 ? volume.X : -volume.Right }) : null;
  internal Box PreviousHurtbox { get; set; }
  internal int Hitstun { get; set; }

  internal CombatActor(SceneInstance scene, CombatSpawn spawn, Vector2 feet) {
    Spawn = spawn;
    Motor = scene.Spawn(new(Spec.Width, Spec.Height), feet, spawn.Traversal);
    if (Spec.Abilities is { } loadout) Motor.BindAbilities(loadout);
    Hp = MaxHp;
    Ammo = Spec.Ammo;
    PreviousHurtbox = Hurtbox;
  }

  private Box WorldBox(Box box) {
    if (Motor.GravitySign > 0 && Motor.Locomotion?.Exotic.Face is null)
      return box with { X = box.X + Motor.Feet.X, Y = box.Y + Motor.Feet.Y };
    Vector2 a = Motor.LocalPoint(new(box.X, box.Y));
    Vector2 b = Motor.LocalPoint(new(box.Right, box.Bottom));
    return new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
  }
}
