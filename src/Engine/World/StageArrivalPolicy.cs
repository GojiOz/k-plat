namespace KPlat.Engine;

public sealed record StageArrivalPolicy(bool Fresh = false, int? Lives = null, float? Hp = null,
  int? Ammo = null, bool Abilities = false, bool Failure = false);
