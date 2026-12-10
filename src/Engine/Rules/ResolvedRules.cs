namespace KPlat.Engine;

public sealed record ResolvedRules(bool ShowHud, CameraSettings Camera, Tuning Movement,
  IReadOnlyDictionary<string, string> Sources);
