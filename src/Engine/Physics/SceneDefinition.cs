using System.Numerics;

namespace KPlat.Engine;

public sealed class SceneDefinition {
  public IReadOnlyList<VehicleSpawn>? Vehicles { get; }
  public IReadOnlySet<string> VehicleCatalog { get; }
  public bool VehicleHud { get; }
  public TraversalDefinition? Traversal { get; }
  public string Id { get; }
  public SceneMarkers? Markers { get; }
  public TravelRules? Travel { get; }
  public Box Bounds { get; }
  public IReadOnlyList<Shape> Geometry { get; }
  public Vector2 Entry { get; }
  public CombatCourse? Combat { get; }
  public EnvironmentDefinition? Environment { get; }
  public PhysicalDefinition? Physical { get; }

  public SceneDefinition(string id, Box bounds, IEnumerable<Shape> geometry, Vector2 entry,
    CombatCourse? combat = null, EnvironmentDefinition? environment = null, PhysicalDefinition? physical = null,
    TraversalDefinition? traversal = null, SceneMarkers? markers = null, TravelRules? travel = null,
    IEnumerable<VehicleSpawn>? vehicles = null, bool vehicleHud = true, IReadOnlySet<string>? vehicleCatalog = null) {
    Id = id;
    Vehicles = vehicles is null ? null : Array.AsReadOnly(vehicles.ToArray());
    VehicleHud = vehicleHud;
    VehicleCatalog = vehicleCatalog ?? new HashSet<string>(StringComparer.Ordinal);
    Bounds = bounds;
    Geometry = Array.AsReadOnly(geometry.ToArray());
    Entry = entry;
    Combat = combat;
    Environment = environment;
    Physical = physical;
    Traversal = traversal;
    Markers = markers is null ? null : new(markers.DefaultEntry,
      new System.Collections.ObjectModel.ReadOnlyDictionary<string, Vector2>(new Dictionary<string, Vector2>(markers.Entries, StringComparer.Ordinal)),
      Array.AsReadOnly(markers.Exits.ToArray()),
      new System.Collections.ObjectModel.ReadOnlyDictionary<string, Box>(new Dictionary<string, Box>(markers.CameraZones, StringComparer.Ordinal)),
      markers.EntryFacing is null ? null :
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(new Dictionary<string, int>(markers.EntryFacing, StringComparer.Ordinal)),
      markers.Zones is null ? null : Array.AsReadOnly(markers.Zones.ToArray()),
      markers.Unlocks is null ? null : Array.AsReadOnly(markers.Unlocks.ToArray()),
      markers.LoadoutPickups is null ? null : Array.AsReadOnly(markers.LoadoutPickups.ToArray()),
      markers.PartySpawns is null ? null : Array.AsReadOnly(markers.PartySpawns.ToArray()),
      markers.Progression is null ? null : Array.AsReadOnly(markers.Progression.ToArray()),
      markers.SavePoints is null ? null : Array.AsReadOnly(markers.SavePoints.ToArray()),
      markers.Dialogue is null ? null : Array.AsReadOnly(markers.Dialogue.ToArray()),
      markers.Events is null ? null : Array.AsReadOnly(markers.Events.ToArray()));
    var unlockIds = new HashSet<string>(StringComparer.Ordinal);
    foreach (var unlock in Markers?.Unlocks ?? []) {
      CombatValidation.Id(unlock.Id);
      CombatValidation.Id(unlock.Change.Id);
      CombatValidation.Require(unlockIds.Add(unlock.Id) && Enum.IsDefined(unlock.Change.Kind),
        $"{id}/{unlock.Id}: invalid unlock kind or duplicate marker.");
      EnvironmentValidation.Area(unlock.Area, Bounds, unlock.Id);
    }
    foreach (var pickup in Markers?.LoadoutPickups ?? []) {
      CombatValidation.Id(pickup.Id);
      CombatValidation.Id(pickup.Pickup);
      CombatValidation.Require(unlockIds.Add(pickup.Id) && pickup.Activation is "overlap" or "interact",
        $"{id}/{pickup.Id}: invalid activation or duplicate marker.");
      EnvironmentValidation.Area(pickup.Area, Bounds, pickup.Id);
    }
    foreach (var companion in Markers?.PartySpawns ?? []) {
      CombatValidation.Id(companion.Id);
      CombatValidation.Id(companion.Member);
      CombatValidation.Require(unlockIds.Add(companion.Id) && float.IsFinite(companion.Feet.X) &&
        float.IsFinite(companion.Feet.Y) && companion.Feet.X >= Bounds.X && companion.Feet.X <= Bounds.Right &&
        companion.Feet.Y >= Bounds.Y && companion.Feet.Y <= Bounds.Bottom,
        $"{id}/{companion.Id}: duplicate marker or invalid companion feet.");
      companion.Policy?.Validate(companion.Id);
    }
    foreach (var point in Markers?.SavePoints ?? []) {
      CombatValidation.Id(point.Id);
      CombatValidation.Require(unlockIds.Add(point.Id) && point.Entry is not null &&
        SceneTravel.TryEntry(this, point.Entry, out _) && point.Trigger is "interact" or "overlap" or "checkpoint" or "entry" or "outcome" &&
        ((point.Trigger is "interact" or "overlap") == (point.Event is null)) &&
        (point.Label is null || point.Label.Length is > 0 and <= 80 && !point.Label.Any(char.IsControl)),
        $"{id}/{point.Id}: invalid save point, trigger or resume entry.");
      EnvironmentValidation.Area(point.Area, Bounds, point.Id);
    }
    Travel = travel;
    environment?.ValidateGeometry(Geometry);
    physical?.ValidateGeometry(this);
    traversal?.ValidateGeometry(this);
  }
}
