namespace KPlat.Engine;

public static class CombatRuleResolver {
  public static ResolvedActorPolicy Actor(bool player, ActorPolicy? game, ActorPolicy? scene,
    ActorPolicy? archetype = null, ActorPolicy? placement = null, ActorPolicy? form = null) {
    Dictionary<string, string> sources = new();
    string[] layers = ["game", "scene", "archetype", "form", "placement"];
    ActorPolicy[] patches = [game ?? new(), scene ?? new(), archetype ?? new(), form ?? new(), placement ?? new()];
    T Pick<T>(string name, T fallback, Func<ActorPolicy, T?> read, Func<T, bool> valid) where T : struct {
      sources[name] = "engine";
      for (int i = 0; i < patches.Length; i++) {
        if (read(patches[i]) is not T value) continue;
        CombatValidation.Require(valid(value), $"{layers[i]}.{name}: invalid value {value}");
        fallback = value;
        sources[name] = layers[i];
      }
      return fallback;
    }
    string Mode(string name, string fallback, Func<ActorPolicy, string?> read, params string[] valid) {
      sources[name] = "engine";
      for (int i = 0; i < patches.Length; i++) {
        if (read(patches[i]) is not string value) continue;
        CombatValidation.Require(valid.Contains(value), $"{layers[i]}.{name}: unsupported mode '{value}'");
        fallback = value;
        sources[name] = layers[i];
      }
      return fallback;
    }

    CombatValidation.Require(!player || patches.All(p => p.Respawn is null && p.Delay is null && p.Margin is null),
      "Enemy renewal fields are invalid on player policy.");
    return new(Mode("damage", "numericHp", p => p.Damage, "numericHp", "oneHit"),
      Pick<float>("hp", 5, p => p.Hp, n => n is >= 1 and <= 10000),
      Pick<int>("iframes", player ? 48 : 6, p => p.Iframes, n => n is >= 0 and <= 3600),
      Mode("respawn", "never", p => p.Respawn, "never", "timed", "camera", "checkpoint", "reentry"),
      Pick<int>("delay", 480, p => p.Delay, n => n is >= 0 and <= 36000),
      Pick<float>("margin", 128, p => p.Margin, n => n is >= 0 and <= 2048), sources);
  }

  public static CombatRules Scene(CombatRulesPatch? game, CombatRulesPatch? scene) {
    game ??= new();
    scene ??= new();
    bool gate = game.Enabled ?? false;
    CombatValidation.Require(gate || scene.Enabled != true, "scene.enabled cannot bypass the game combat gate.");
    foreach (CombatRulesPatch p in new[] { game, scene }) {
      CombatValidation.Require(p.Death is null or "checkpoint" or "restart", "death must be checkpoint or restart.");
      CombatValidation.Require(p.Lives is null or >= 0 and <= 99, "lives must be in [0,99].");
      CombatValidation.Require(p.SpawnIframes is null or >= 0 and <= 3600, "spawnIframes must be in [0,3600].");
      Actor(true, p.Player, null);
      Actor(false, p.Enemies, null);
    }
    Dictionary<string, string> sources = new();
    T Pick<T>(string field, T fallback, T? a, T? b) {
      sources[field] = b is not null ? "scene" : a is not null ? "game" : "engine";
      return b is not null ? b : a is not null ? a : fallback;
    }
    return new(Pick<bool?>("enabled", false, game.Enabled, scene.Enabled)!.Value,
      Pick<string?>("death", "checkpoint", game.Death, scene.Death)!,
      Pick<int?>("lives", 0, game.Lives, scene.Lives)!.Value,
      Pick<bool?>("checkpoints", true, game.Checkpoints, scene.Checkpoints)!.Value,
      Pick<int?>("spawnIframes", 60, game.SpawnIframes, scene.SpawnIframes)!.Value,
      Pick<bool?>("healthHud", true, game.HealthHud, scene.HealthHud)!.Value,
      Pick<bool?>("livesHud", true, game.LivesHud, scene.LivesHud)!.Value,
      Pick<bool?>("chargeHud", true, game.ChargeHud, scene.ChargeHud)!.Value,
      Pick<bool?>("ammoHud", true, game.AmmoHud, scene.AmmoHud)!.Value,
      Pick<bool?>("scoreHud", true, game.ScoreHud, scene.ScoreHud)!.Value,
      Pick<bool?>("bossHud", true, game.BossHud, scene.BossHud)!.Value, sources);
  }
}
