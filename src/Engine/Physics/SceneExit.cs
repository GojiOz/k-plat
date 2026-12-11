namespace KPlat.Engine;

public sealed record SceneExit(string Id, Box Area, string Scene, string Entry,
  string Activation = "overlap", int Priority = 0, int Facing = 0, string? Signal = null,
  string? Key = null, bool ConsumeKey = false, bool Goal = false, string Held = "reject",
  bool PreserveVelocity = false, string Mounted = "reject", string? Party = null, string? Condition = null, string? Hint = null);
