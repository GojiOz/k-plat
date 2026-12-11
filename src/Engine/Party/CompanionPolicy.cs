namespace KPlat.Engine;

public sealed record CompanionPolicy(float? FollowDistance = null, float? Leash = null, float? AttackRange = null,
  int? Reaction = null, float? Speed = null, bool? Aggressive = null, bool? Ranged = null, bool? Plate = null,
  float? PlateMass = null, float? Formation = null, bool? EnemyTarget = null) {
  public CompanionPolicy Apply(CompanionPolicy? patch) => patch is null ? this : new(
    patch.FollowDistance ?? FollowDistance, patch.Leash ?? Leash, patch.AttackRange ?? AttackRange,
    patch.Reaction ?? Reaction, patch.Speed ?? Speed, patch.Aggressive ?? Aggressive, patch.Ranged ?? Ranged,
    patch.Plate ?? Plate, patch.PlateMass ?? PlateMass, patch.Formation ?? Formation, patch.EnemyTarget ?? EnemyTarget);

  public void Validate(string id) => CombatValidation.Require(
    (FollowDistance ?? 0) is >= 0 and <= 1000 && (Leash ?? 0) is >= 0 and <= 4000 &&
    (AttackRange ?? 0) is >= 0 and <= 2000 && (Reaction ?? 0) is >= 0 and <= 600 &&
    (Speed ?? 0) is >= 0 and <= 2400 && (PlateMass ?? 0) is >= 0 and <= 1000 &&
    (Formation ?? 0) is >= -1000 and <= 1000, $"{id}: invalid companion policy.");

  public static CompanionPolicy Default { get; } = new(150, 650, 130, 12, 240, true, false, true, 1, 0, true);
}
