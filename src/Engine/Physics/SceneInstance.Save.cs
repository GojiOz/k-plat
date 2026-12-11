namespace KPlat.Engine;



public sealed partial class SceneInstance {
  public RoomSave CaptureSave() => new(Definition.Id, Environment?.CaptureSave(), [.. (Combat?.Collected ?? new HashSet<string>()).Order()],
    Combat?.Spawns.Where(s => s.Rewarded).Select(s => s.Definition.Id).ToArray() ?? [],
    Combat?.Spawns.Where(s => s.Defeated && s.Definition.Policy.Respawn == "never").Select(s => s.Definition.Id).ToArray() ?? [],
    Combat?.Checkpoint?.Id);

  public Motor ResumeAt(string entry, System.Numerics.Vector2 feet, System.Numerics.Vector2 size,
    TraversalSettings? traversal, CombatSpawn? spawn, CharacterRun? character) {
    SaveData.Check(SafeArrival(feet, size));
    var actor = spawn is null ? Spawn(size, feet, traversal) : Combat!.Arrive(spawn with { Feet = feet }, null, 0, character);
    Arrival = feet;
    ArrivalId = entry;
    ArrivalFacing = Definition.Markers?.EntryFacing?.GetValueOrDefault(entry) == -1 ? -1 : 1;
    ConfigureArrival(actor, ArrivalFacing);
    SaveData.Check(actor.Grounded && actor.GravitySign > 0);
    return actor;
  }

  public void PublishSaveOccupancy(Motor motor) => TravelOccupancy(motor);

  public void RestoreSave(RoomSave save, IReadOnlyList<CombatSpawn> spawns) {
    SaveData.Check(Definition.Id == save.Scene && (Environment is null) == (save.Environment is null));
    if (save.Environment is { } environment) Environment!.RestoreSave(environment);
    HashSet<string> pickups = new(StringComparer.Ordinal);
    HashSet<string> rewarded = new(StringComparer.Ordinal);
    HashSet<string> defeated = new(StringComparer.Ordinal);
    SaveData.Set(pickups, save.Collected, id => Definition.Combat?.Pickups?.Any(p => p.Id == id) == true);
    SaveData.Set(rewarded, save.Rewarded, id => spawns.Any(s => s.Id == id));
    SaveData.Set(defeated, save.Defeated, id => spawns.Any(s => s.Id == id && s.Policy.Respawn == "never"));
    SaveData.Check(save.Checkpoint is null || Definition.Combat?.Checkpoints?.Any(p => p.Id == save.Checkpoint) == true);
    Combat?.Restore(pickups, rewarded, defeated);
    Combat?.RestoreCheckpoint(save.Checkpoint);
  }
}
