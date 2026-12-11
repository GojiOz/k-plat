using System.Numerics;

namespace KPlat.Engine;

public sealed class PartyMember(string id, CharacterRun character, bool controllable, bool companion, CompanionPolicy policy, bool recruited = true, bool reserveFallback = false) {
  public string Id { get; } = id;
  public CharacterRun Character { get; } = character;
  public bool Controllable { get; } = controllable;
  public bool Companion { get; } = companion;
  public CompanionPolicy Policy { get; } = policy;
  public string Order { get; internal set; } = "follow";
  public bool Recruited { get; internal set; } = recruited;
  public bool ReserveFallback { get; } = reserveFallback;
  internal bool WaitingInReserve { get; set; }
  internal bool Follows => Companion && !WaitingInReserve;
  public string Status => !Recruited ? "unrecruited" : Downed ? "downed" : Parked ? "parked" : Body is null ? "reserve" : "live";
  public bool Downed { get; internal set; }
  public bool Parked { get; internal set; }
  public long Ticks { get; internal set; }
  public int Lifetime { get; internal set; }
  public string Navigation { get; internal set; } = "";
  public CombatActor? Body { get; internal set; }
  internal string? Scene { get; set; }
  internal Motor? PriorMotor { get; set; }
  internal ControlledState? State { get; set; }
  internal int Facing { get; set; } = 1;
  internal int AttackAt { get; set; }
  internal int JumpAt { get; set; }
  internal int HoldJumpUntil { get; set; }
  internal Vector2? Landing { get; set; }
  public float? Hp => Body?.Hp ?? State?.Hp;
  public int? Ammo => Body?.Ammo ?? State?.Ammo;
  public int Cooldown => Body?.Cooldown ?? State?.LoadoutCooldown ?? 0;
}
