namespace KPlat.Engine;

public sealed record VehiclePolicy(bool? Enabled = null, float? Range = null, int? Priority = null,
  bool? AirBoard = null, bool? AirExit = null, bool? Transferable = null, bool? VisibleRider = null,
  float? SeatY = null, float? ExitGap = null, float? InheritVelocity = null, int? Cooldown = null,
  string? Attacks = null, string? Damage = null, string? Renewal = null, bool? Plate = null,
  bool? Jump = null, bool? Reverse = null, bool? Brake = null, string[]? Characters = null,
  string[]? Forms = null, bool? Automatic = null, bool? AllowFormChange = null,
  float? ExitLift = null, float? ExitImpulse = null, string? Death = null, float? PlateMass = null) {
  public VehiclePolicy Apply(VehiclePolicy? patch) => patch is null ? this : new(
    patch.Enabled ?? Enabled, patch.Range ?? Range, patch.Priority ?? Priority, patch.AirBoard ?? AirBoard,
    patch.AirExit ?? AirExit, patch.Transferable ?? Transferable, patch.VisibleRider ?? VisibleRider,
    patch.SeatY ?? SeatY, patch.ExitGap ?? ExitGap, patch.InheritVelocity ?? InheritVelocity,
    patch.Cooldown ?? Cooldown, patch.Attacks ?? Attacks, patch.Damage ?? Damage, patch.Renewal ?? Renewal,
    patch.Plate ?? Plate, patch.Jump ?? Jump, patch.Reverse ?? Reverse, patch.Brake ?? Brake,
    patch.Characters ?? Characters, patch.Forms ?? Forms, patch.Automatic ?? Automatic,
    patch.AllowFormChange ?? AllowFormChange, patch.ExitLift ?? ExitLift, patch.ExitImpulse ?? ExitImpulse,
    patch.Death ?? Death, patch.PlateMass ?? PlateMass);

  public bool Allows(CharacterRun? pilot, string? form = null) =>
    (Characters is null || pilot is not null && Characters.Contains(pilot.Id)) &&
    (Forms is null || pilot is not null && Forms.Contains(form ?? pilot.Form));

  public void Validate(string id) {
    CombatValidation.Require((Range is null or >= 0 and <= 512) && (SeatY is null or >= 0 and <= 512) &&
      (ExitGap is null or >= 0 and <= 96) && (InheritVelocity is null or >= 0 and <= 1) &&
      (Cooldown is null or >= 0 and <= 3600) && (ExitLift is null or >= 0 and <= 96) &&
      (ExitImpulse is null or >= 0 and <= 1200) && (PlateMass is null or >= 0 and <= 10000) &&
      (Death is null or "park" or "reset") &&
      (Attacks is null or "vehicle" or "pilot" or "split" or "none") &&
      (Damage is null or "vehicle" or "pilot" or "both") &&
      (Renewal is null or "never" or "checkpoint" or "timed"), $"{id}: invalid vehicle policy.");
    foreach (var list in new[] { Characters, Forms }) {
      if (list is null) continue;
      foreach (string key in list) CombatValidation.Id(key);
      CombatValidation.Require(list.Length > 0 && list.Distinct(StringComparer.Ordinal).Count() == list.Length,
        $"{id}: eligibility lists must contain distinct IDs.");
    }
  }
}
