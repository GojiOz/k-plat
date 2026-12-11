using System.Numerics;

namespace KPlat.Engine;

public sealed record SceneMarkers(string DefaultEntry, IReadOnlyDictionary<string, Vector2> Entries,
  IReadOnlyList<SceneExit> Exits, IReadOnlyDictionary<string, Box> CameraZones,
  IReadOnlyDictionary<string, int>? EntryFacing = null, IReadOnlyList<CameraZone>? Zones = null,
  IReadOnlyList<UnlockMarker>? Unlocks = null, IReadOnlyList<LoadoutMarker>? LoadoutPickups = null, IReadOnlyList<PartySpawn>? PartySpawns = null,
  IReadOnlyList<WorldMarker>? Progression = null, IReadOnlyList<SavePoint>? SavePoints = null, IReadOnlyList<DialoguePlacement>? Dialogue = null, IReadOnlyList<EventTrigger>? Events = null);
