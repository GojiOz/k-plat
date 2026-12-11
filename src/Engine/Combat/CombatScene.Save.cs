namespace KPlat.Engine;



public sealed partial class CombatScene {
  private readonly HashSet<string> resumeCheckpointOverlaps = new(StringComparer.Ordinal);

  public long CheckpointActivations { get; private set; }

  public ControlledState CaptureSave(ControlledState? dormant) => Capture(dormant);

  public void RestoreSave(ControlledState state, string? checkpoint) {
    ValidateControlled(state);
    SaveData.Check(state is not null && state.Hp > 0 && state.Hp <= Player.MaxHp && (Rules.Lives == 0 || state.Lives > 0));
    RestoreCheckpoint(checkpoint);
    UseControlled(state);
    resumeCheckpointOverlaps.UnionWith((course.Checkpoints ?? []).Where(p => p.Area.Overlaps(Player.Motor.Collider)).Select(p => p.Id));
  }

  internal void RestoreCheckpoint(string? checkpoint) {
    Checkpoint = checkpoint is null ? null : course.Checkpoints?.FirstOrDefault(p => p.Id == checkpoint);
    SaveData.Check(checkpoint is null || Checkpoint is not null);
  }

  internal static void ValidateControlled(ControlledState? state) =>
    SaveData.Check(state is null || float.IsFinite(state.Hp) && state.Hp >= 0 &&
      (state.Hp <= 100000 || state.Hp == float.MaxValue) && state.Ammo is null or (>= 0 and <= 9999) &&
      state.Lives is >= 0 and <= 1000000 && state.Score is >= 0 && state.Deaths is >= 0 &&
      state.Iframes is >= 0 and <= 216001 && state.LoadoutCooldown is >= 0 and <= 216001);
}
