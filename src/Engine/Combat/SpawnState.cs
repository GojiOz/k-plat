namespace KPlat.Engine;

public sealed class SpawnState(CombatSpawn definition, CombatActor actor) {
  public CombatSpawn Definition { get; } = definition;
  public CombatActor? Actor { get; internal set; } = actor;
  public bool Defeated => Actor is null || !Actor.Alive;
  public int Remaining { get; internal set; }
  public bool CameraExited { get; internal set; }
  public bool Pending { get; internal set; }
  internal bool Rewarded { get; set; }
  internal bool NewlyDefeated { get; set; }
}
