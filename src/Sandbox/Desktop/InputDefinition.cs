namespace KPlat.Sandbox;

internal sealed record InputDefinition(Dictionary<string, string[]> Keyboard,
  Dictionary<string, string[]> Buttons, Dictionary<string, string[]> Axes,
  float StickThreshold = 0.28f, float TriggerThreshold = 0.35f, Dictionary<string, string[]>? Chords = null);
