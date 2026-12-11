namespace KPlat.Engine;

public static class RuleResolver {
  public static ResolvedRules Resolve(SceneRules game, SceneRules scene, TuningPatch archetype,
    TuningPatch placement, TuningPatch? session = null, TuningPatch? profile = null, TuningPatch? form = null) {
    Dictionary<string, string> sources = new();
    string[] names = ["engine", "game", "scene", "archetype", "profile", "form", "placement", "session"];
    var defaults = new Tuning();
    var camera = new CameraSettings();
    float Pick(string name, float min, float max, float fallback, params float?[] patches) {
      float result = fallback;
      sources[name] = names[0];
      for (int i = 0; i < patches.Length; i++) {
        if (patches[i] is not float value) continue;
        if (!float.IsFinite(value) || value < min || value > max)
          throw new InvalidDataException($"{names[i + 1]}.{name} must be between {min} and {max}.");
        result = value;
        sources[name] = names[i + 1];
      }
      return result;
    }

    float Movement(string name, float min, float max, float fallback, Func<TuningPatch, float?> field) =>
      Pick(name, min, max, fallback, field(game.Movement ?? new()), field(scene.Movement ?? new()),
        field(archetype), field(profile ?? new()), field(form ?? new()), field(placement), field(session ?? new()));

    var movement = new Tuning(
      Movement("acceleration", 0, 24000, defaults.Acceleration, p => p.Acceleration),
      Movement("deceleration", 0, 24000, defaults.Deceleration, p => p.Deceleration),
      Movement("walkSpeed", 0, 2400, defaults.WalkSpeed, p => p.WalkSpeed),
      Movement("runSpeed", 0, 2400, defaults.RunSpeed, p => p.RunSpeed),
      Movement("gravity", 100, 16000, defaults.Gravity, p => p.Gravity),
      Movement("jumpSpeed", 0, 2400, defaults.JumpSpeed, p => p.JumpSpeed),
      Movement("holdGravity", 0, 1, defaults.HoldGravity, p => p.HoldGravity),
      Movement("holdTime", 0, 1, defaults.HoldTime, p => p.HoldTime),
      Movement("releaseSpeed", 0, 2400, defaults.ReleaseSpeed, p => p.ReleaseSpeed),
      Movement("fallSpeed", 100, 2400, defaults.FallSpeed, p => p.FallSpeed),
      Movement("airControl", 0, 1, defaults.AirControl, p => p.AirControl),
      Movement("coyote", 0, 0.5f, defaults.Coyote, p => p.Coyote),
      Movement("buffer", 0, 0.5f, defaults.Buffer, p => p.Buffer));
    if (movement.RunSpeed < movement.WalkSpeed)
      throw new InvalidDataException("Effective runSpeed must be at least walkSpeed.");

    sources["showHud"] = scene.ShowHud.HasValue ? "scene" : game.ShowHud.HasValue ? "game" : "engine";
    return new(scene.ShowHud ?? game.ShowHud ?? true,
      new(Pick("zoom", 0.25f, 4, camera.Zoom, game.Camera?.Zoom, scene.Camera?.Zoom),
        Pick("deadX", 0, 960, camera.DeadX, game.Camera?.DeadX, scene.Camera?.DeadX),
        Pick("deadY", 0, 540, camera.DeadY, game.Camera?.DeadY, scene.Camera?.DeadY),
        Pick("lookAhead", 0, 0.75f, camera.LookAhead, game.Camera?.LookAhead, scene.Camera?.LookAhead)),
      movement, new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(sources));
  }

  public static void ValidateMovementPatch(TuningPatch patch) {
    // Resolve against permissive companion speeds so a partial patch can inherit either field.
    Resolve(new(), new(), patch,
      new(WalkSpeed: patch.WalkSpeed is null ? 0 : null, RunSpeed: patch.RunSpeed is null ? 2400 : null));
  }
}
