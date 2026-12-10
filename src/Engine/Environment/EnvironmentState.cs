using System.Numerics;

namespace KPlat.Engine;

public sealed class EnvironmentState {
  public EnvironmentObject Definition { get; }
  public Box Area { get; internal set; }
  public Box Previous { get; internal set; }
  public Vector2 Displacement => new(Area.X - Previous.X, Area.Y - Previous.Y);
  public Shape? Collider { get; private set; }
  public float Hp { get; internal set; }
  public bool Spent { get; internal set; }
  public bool Engaged { get; internal set; }
  public bool Occupied { get; internal set; }
  public bool Blocked { get; internal set; }
  public string Phase { get; internal set; } = "ready";
  public int Deadline { get; internal set; }
  public bool ResetPending { get; internal set; }
  internal bool KeyOpen { get; set; }
  public Box? Drop => RewardPending ? Definition.Placement.Drop : null;
  internal bool RewardClaimed { get; set; }
  internal bool RewardPending { get; set; }
  internal int Waypoint { get; set; } = 1;
  internal int Direction { get; set; } = 1;
  internal int Segment { get; set; }
  internal bool WasSignal { get; set; }
  internal HashSet<Motor> Contacts { get; } = [];
  internal Dictionary<Motor, int> Hits { get; } = [];

  internal EnvironmentState(EnvironmentObject definition) {
    Definition = definition;
    Reset();
  }

  public int HitCooldown(Motor actor, int tick) => Math.Max(0, Hits.GetValueOrDefault(actor) - tick);

  internal void Reset() {
    Area = Previous = Definition.Placement.Area;
    Hp = Definition.Spec.Kind == "reward" ? 1 : Definition.Spec.Hp;
    Occupied = Blocked = ResetPending = WasSignal = false;
    Engaged = KeyOpen;
    Phase = "ready";
    Deadline = 0;
    Waypoint = Direction = 1;
    Segment = 0;
    Contacts.Clear();
    Hits.Clear();
    UpdateCollider();
  }

  internal void UpdateCollider() {
    bool solid = Definition.Spec.Kind switch {
      "platform" or "crusher" or "conveyor" or "ice" => true,
      "spring" => Definition.Spec.Activation == "support",
      "crumble" or "block" => Phase != "absent",
      "reward" => !Spent || Definition.Spec.SpentSolid,
      "gate" => !Engaged,
      _ => false
    };
    Collider = solid ? new(Definition.Placement.Id, Area,
      Definition.Spec.Surface == "oneWay" ? Surface.OneWay : Surface.Solid) : null;
  }
}
