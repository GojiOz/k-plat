using System.Numerics;

namespace KPlat.Engine;

public sealed partial class SceneInstance {
  public Motor StartAtEntry(string entry, Vector2 size, TraversalSettings? traversal, PartyRun? party) {
    if (!SceneTravel.TryEntry(Definition, entry, out var feet))
      throw new InvalidDataException($"Unknown entry '{entry}'.");
    string id = entry == "default" ? Definition.Markers?.DefaultEntry ?? entry : entry;
    var actor = Combat?.Player.Motor ?? Spawn(size, feet, traversal);
    if (actor.Feet != feet || actor.Size != size || !SafeArrival(feet, size))
      throw new InvalidDataException($"Entry '{id}' is obstructed for the selected controller.");

    Arrival = feet;
    ArrivalId = id;
    ArrivalFacing = Definition.Markers?.EntryFacing?.GetValueOrDefault(id) is -1 ? -1 : 1;
    ConfigureArrival(actor, ArrivalFacing);
    if (party is null) TravelOccupancy(actor);
    else {
      var empty = new SceneInstance(Definition);
      var route = new SceneExit("initial-entry", default, Definition.Id, id);
      var formation = party.PrepareTravel(empty, actor, route, this, feet, size, false, out var denial);
      if (formation is null) throw new InvalidDataException(denial ?? "Party formation is unavailable.");
      formation(actor);
    }
    return actor;
  }

  internal bool CanAddBody(Vector2 feet, Vector2 size, Motor controller) {
    var body = new Box(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    return SafeArrival(feet, size) && !body.Overlaps(controller.Collider) &&
      (Combat is null || !body.Overlaps(Combat.Player.Motor.Collider)) &&
      Physical?.Targets.Any(target => target.Present && target.Motor.Collider.Overlaps(body)) != true;
  }
}
