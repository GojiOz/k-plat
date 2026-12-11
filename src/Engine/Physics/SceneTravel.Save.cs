namespace KPlat.Engine;

public sealed record TravelSave(ControlledState? Controlled, int PreCombatDeaths, Dictionary<string, int> Visits);

public sealed partial class SceneTravel {
  public TravelSave CaptureSave() => new(State, preCombatDeaths, new(visits));

  public void RestoreSave(TravelSave save, Func<string, bool> sceneExists) {
    CombatScene.ValidateControlled(save.Controlled);
    SaveData.Check(save.PreCombatDeaths >= 0);
    State = save.Controlled;
    preCombatDeaths = save.PreCombatDeaths;
    SaveData.Map(visits, save.Visits, (scene, count) => sceneExists(scene) && count > 0);
  }
  public void SuppressResumeTriggers(SceneInstance scene, Motor actor) {
    if (scene.Definition.Markers is not { } markers) return;
    latched[scene] = markers.Exits.Where(e => e.Activation == "overlap" && e.Area.Overlaps(actor.Collider)).Select(e => e.Id)
      .Concat((markers.Progression ?? []).Where(p => p.Activation == "overlap" && p.Area.Overlaps(actor.Collider))
        .Select(p => p.Id)).ToHashSet(StringComparer.Ordinal);
  }
}
