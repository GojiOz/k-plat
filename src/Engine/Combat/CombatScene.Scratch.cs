namespace KPlat.Engine;

public sealed partial class CombatScene {
  public void SpawnChecked(CombatSpawn spawn, Motor controller) {
    CombatValidation.ActorTraversal(spawn.Id, spawn.Spec, spawn.Traversal);
    if (spawn.Spec.Team == "player" || spawn.Spec.Phases is not null ||
        spawn.Id == Player.Spawn.Id || Spawns.Any(s => s.Definition.Id == spawn.Id) ||
        !scene.CanAddBody(spawn.Feet, new(spawn.Spec.Width, spawn.Spec.Height), controller))
      throw new InvalidDataException("This enemy is incompatible or the spawn is obstructed.");
    var actor = new CombatActor(scene, spawn, spawn.Feet);
    spawns.Add(new(spawn, actor));
    scene.Physical?.AddActor(actor);
  }
}
