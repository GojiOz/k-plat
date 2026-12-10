namespace KPlat.Engine;

internal sealed class SceneMemory {
  private readonly EnvironmentMemory? environment;
  private readonly HashSet<string> collected;
  private readonly HashSet<string> rewarded;
  private readonly HashSet<string> defeated;
  private readonly PhysicalTarget[] travelledProps;

  public SceneMemory(SceneInstance scene) {
    environment = scene.Environment?.Remember();
    collected = scene.Combat?.Collected.ToHashSet(StringComparer.Ordinal) ?? [];
    rewarded = scene.Combat?.Spawns.Where(s => s.Rewarded).Select(s => s.Definition.Id)
      .ToHashSet(StringComparer.Ordinal) ?? [];
    defeated = scene.Combat?.Spawns.Where(s => s.Defeated && s.Definition.Policy.Respawn is "never" or "reentry")
      .Select(s => s.Definition.Id).ToHashSet(StringComparer.Ordinal) ?? [];
    travelledProps = scene.Physical?.Targets.Where(t => t.Prop is not null && t.Travelled).ToArray() ?? [];
  }

  public void Apply(SceneInstance scene) {
    if (environment is not null) scene.Environment?.Restore(environment);
    scene.Combat?.Restore(collected, rewarded, defeated);
    foreach (var prop in travelledProps) scene.Physical?.RestoreProp(prop);
  }
}
