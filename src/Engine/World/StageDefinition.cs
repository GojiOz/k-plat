namespace KPlat.Engine;

public sealed record StageDefinition(string Scene, IReadOnlyList<string> Rooms,
  IReadOnlyDictionary<string, StageOutcome> Outcomes, string Entry = "default",
  string Attempt = "retain", bool Replay = true, bool Records = true, bool? ShowHud = null,
  string? Hint = null, string? Failure = null, int? RefillLives = null, float? RefillHp = null,
  int? RefillAmmo = null, bool RefillAbilities = false, bool Retry = true,
  string Held = "reject", string Mounted = "reject", string? Party = null, bool? Enabled = null, bool? Rpg = null);
