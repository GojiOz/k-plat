using System.Numerics;

namespace KPlat.Engine;

public sealed class AttackState(string id, MoveSpec spec, Vector2 aim, int facing) {
  public string Id { get; } = id;
  public MoveSpec Spec { get; } = spec;
  public Vector2 Aim { get; } = aim;
  internal WeaponSpec? Weapon { get; init; }
  public int Facing { get; } = facing;
  public int Age { get; internal set; }
  public string Phase => Age < Spec.Startup ? "startup" : Age < Spec.Startup + Spec.Active ? "active" : "recovery";
  internal HashSet<string> Hits { get; } = new(StringComparer.Ordinal);
  internal bool ChainQueued { get; set; }
}
