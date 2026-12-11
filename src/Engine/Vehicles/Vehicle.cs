using System.Numerics;

namespace KPlat.Engine;

public sealed class Vehicle {
  public string Origin { get; }
  public VehicleSpawn Definition { get; }
  public CombatActor Actor { get; private set; }
  public VehiclePolicy Policy => Definition.Policy;
  public Motor Motor => Actor.Motor;
  public Vector2 Seat => Motor.Feet - new Vector2(0, Policy.SeatY ?? Motor.Size.Y * 0.5f);
  public int Lifetime { get; private set; } = 1;
  internal bool ResetPending { get; set; }
  internal bool DropGranted { get; set; }
  internal int Recovery { get; set; }

  internal Vehicle(SceneInstance scene, VehicleSpawn definition) {
    Origin = scene.Definition.Id;
    Definition = definition;
    Actor = new(scene, definition.Body with { Id = $"vehicle:{Origin}:{definition.Body.Id}" }, definition.Body.Feet);
  }

  internal void Renew(SceneInstance scene) {
    Actor = new(scene, Definition.Body with { Id = Actor.Spawn.Id }, Definition.Body.Feet);
    Lifetime++;
    Recovery = 0;
    ResetPending = false;
  }
}
