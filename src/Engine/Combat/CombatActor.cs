using System.Numerics;

namespace KPlat.Engine;

public sealed class CombatActor {
  public CombatSpawn Spawn { get; }
  public Motor Motor { get; }
  public ActorSpec Spec => Spawn.Spec;
  public ResolvedActorPolicy Policy => Spawn.Policy;
  public float MaxHp => Policy.Damage == "oneHit" ? 1 : Policy.Hp;
  public float Hp { get; internal set; }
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
  public Box Hurtbox => AtFeet(Spec.Hurt ?? new(-Spec.Width / 2, -Spec.Height, Spec.Width, Spec.Height), Motor.Feet);
  public Box? Hitbox => Attack?.Spec.Volume is Box volume
    ? AtFeet(volume with { X = Attack.Facing > 0 ? volume.X : -volume.Right }, Motor.Feet) : null;
  internal Box PreviousHurtbox { get; set; }
  internal int Hitstun { get; set; }

  internal CombatActor(SceneInstance scene, CombatSpawn spawn, Vector2 feet) {
    Spawn = spawn;
    Motor = scene.Spawn(new(Spec.Width, Spec.Height), feet);
    Hp = MaxHp;
    Ammo = Spec.Ammo;
    PreviousHurtbox = Hurtbox;
  }

  private static Box AtFeet(Box box, Vector2 feet) => box with { X = box.X + feet.X, Y = box.Y + feet.Y };
}
