using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class TiledImporter {
  private TiledMap Placements(string id) {
    Dictionary<int, TiledObject> byNumber = [];
    Dictionary<string, TiledObject> byId = new(StringComparer.Ordinal);
    foreach (var obj in objects) {
      obj.Node.Require(byNumber.TryAdd(obj.Number, obj), "duplicate Tiled object ID");
      AddId(obj.Node, obj.Id);
      byId.Add(obj.Id, obj);
    }

    TiledObject? Target(TiledObject obj, string property, string kind) {
      var (number, key) = obj.Reference(property);
      if (number is null && key is null) return null;
      var target = number.HasValue ? byNumber.GetValueOrDefault(number.Value) : byId.GetValueOrDefault(key!);
      obj.Node.Require(target?.Kind == kind, $"property '{property}' must reference a {kind} object");
      return target;
    }

    Box Area(TiledObject obj) {
      Box area = obj.Area();
      Rectangle(obj.Node, area);
      return area;
    }

    T? Patch<T>(TiledObject obj) where T : class => obj.File("patch") is string file
      ? ContentJson.Read<T>(ContentPath.Resolve(root, path, file)) : null;

    Dictionary<string, Vector2> entries = new(StringComparer.Ordinal);
    Dictionary<string, Box> cameraZones = new(StringComparer.Ordinal);
    Dictionary<string, int> facings = new(StringComparer.Ordinal);
    List<CameraZone> zones = [];
    List<SceneExit> exits = [];
    List<WorldMarker> progression = [];
    List<SavePoint> savePoints = [];
    List<DialoguePlacement> dialogue = [];
    List<EventTrigger> events = [];
    List<UnlockMarker> unlocks = [];
    List<LoadoutMarker> loadout = [];
    List<ActorPlacement> actors = [];
    List<CheckpointSpec> checkpoints = [];
    List<PickupSpec> pickups = [];
    List<EnvironmentPlacement> environment = [];
    List<VehiclePlacement> vehicles = [];
    List<PartySpawn> companions = [];
    List<PhysicalPlacement> props = [];
    List<TraversalRegion> regions = [];
    List<GrapplePoint> grapples = [];
    List<GravityZone> gravity = [];
    string? defaultEntry = null;
    Box? goal = null;
    foreach (var obj in objects) {
      switch (obj.Kind) {
        case "Entry":
          string name = obj.Required("entry");
          CombatValidation.Id(name);
          obj.Node.Require(entries.TryAdd(name, CheckedPosition(obj.Node, obj.Point())), $"duplicate entry '{name}'");
          facings.Add(name, obj.Int("facing"));
          if (obj.Bool("default", false)) {
            obj.Node.Require(defaultEntry is null, "multiple default entries");
            defaultEntry = name;
          }
          break;
        case "Npc":
        case "DialogueTrigger":
          obj.RequireProperties("npc", "conversation", "range", "priority", "facing", "requireFacing", "condition", "prompt", "activation");
          bool npc = obj.Kind == "Npc";
          bool isPoint = obj.Node.At("point").Bool();
          obj.Node.Require(npc || !obj.Has("npc") && !obj.Has("facing"), "only Npc supports npc and facing");
          Vector2? npcFeet = npc ? CheckedPosition(obj.Node, obj.Feet()) : null;
          var interactionArea = npc && isPoint && npcFeet is { } foot
            ? new Box(foot.X - 24, foot.Y - 96, 48, 96) : Area(obj);
          dialogue.Add(new(obj.Id, interactionArea, npc ? obj.Required("npc") : null,
            npc ? obj.Text("conversation") : obj.Required("conversation"),
            npcFeet is { } position ? new(position.X, position.Y) : null,
            obj.NumberValue("range", npc ? 40 : 0), obj.Int("priority"),
            obj.Has("facing") ? obj.Int("facing") : null, obj.Int("requireFacing"),
            obj.Text("condition"), obj.Text("prompt"), obj.Text("activation") ?? "interact"));
          break;
        case "EventTrigger":
          obj.RequireProperties("sequence", "activation", "priority", "condition", "repeat", "event");
          events.Add(new(obj.Required("id"), Area(obj), obj.Required("sequence"), obj.Text("activation") ?? "interact",
            obj.Int("priority"), obj.Text("condition"), obj.Text("repeat") ?? "placement", obj.Text("event")));
          break;
        case "SavePoint":
          savePoints.Add(new(obj.Id, Area(obj), obj.Required("entry"), obj.Text("trigger") ?? "interact",
            obj.Text("event"), obj.Text("condition"), obj.Text("label")));
          break;
        case "Exit":
          string destination = obj.Required("scene");
          string destinationEntry = obj.Required("entry");
          CombatValidation.Id(destination);
          CombatValidation.Id(destinationEntry);
          exits.Add(new(obj.Id, Area(obj), destination, destinationEntry,
            obj.Text("activation") ?? "overlap", obj.Int("priority"), obj.Int("facing"), obj.Text("signal"),
            obj.Text("key"), obj.Bool("consumeKey", false), obj.Bool("goal", false),
            obj.Text("held") ?? "reject", obj.Bool("preserveVelocity", false), obj.Text("mounted") ?? "reject", obj.Text("party"),
            obj.Text("condition"), obj.Text("hint")));
          break;
        case "StageOutcome":
        case "Progression":
        case "StagePortal":
        case "WorldMenu":
          obj.RequireProperties("target", "activation", "priority", "condition", "hint", "goal", "boss");
          progression.Add(new(obj.Id, Area(obj), obj.Kind, obj.Required("target"),
            obj.Text("activation") ?? "overlap", obj.Int("priority"), obj.Text("condition"),
            obj.Text("hint"), obj.Bool("goal", false), obj.Text("boss")));
          break;
        case "Pickup" when obj.Has("pickup"):
        case "RpgPickup":
          obj.RequireProperties("pickup", "activation");
          goto case "PowerUp";
        case "PowerUp":
        case "Loadout":
          obj.Node.Require(!obj.Has("hp") && !obj.Has("ammo"), "typed pickup cannot also specify hp or ammo");
          string pickup = obj.Required("pickup");
          CombatValidation.Id(pickup);
          string activationMode = obj.Text("activation") ?? "overlap";
          obj.Node.Require(activationMode is "overlap" or "interact", "invalid pickup activation");
          loadout.Add(new(obj.Id, Area(obj), pickup, activationMode, RequiresRpg: obj.Kind == "RpgPickup"));
          break;
        case "Unlock":
          string kind = obj.Required("kind");
          string unlock = obj.Required("target");
          CombatValidation.Id(unlock);
          obj.Node.Require(kind is "form" or "ability", "unlock kind must be form or ability");
          unlocks.Add(new(obj.Id, Area(obj), new(kind == "form" ? UnlockKind.Form : UnlockKind.Ability, unlock)));
          break;
        case "CameraZone":
          Box activation = Area(obj);
          cameraZones.Add(obj.Id, activation);
          zones.Add(new(obj.Id, activation, Target(obj, "bounds", "CameraBounds") is { } limit ? Area(limit) : activation,
            obj.Int("priority"), obj.Text("mode") ?? "track",
            new(Optional("zoom"), Optional("deadX"), Optional("deadY"), Optional("lookAhead")),
            new(obj.NumberValue("directionX"), obj.NumberValue("directionY")), obj.NumberValue("speed")));
          float? Optional(string field) => obj.Has(field) ? obj.NumberValue(field) : null;
          break;
        case "CameraBounds":
          Area(obj);
          break;
        case "Solid":
        case "OneWay":
        case "SlopeUp":
        case "SlopeDown":
          Box area = Area(obj);
          Surface surface = SurfaceOf(obj.Node, char.ToLowerInvariant(obj.Kind[0]) + obj.Kind[1..]);
          obj.Node.Require(surface is not (Surface.RiseLeft or Surface.RiseRight) || area.Width == 64 && area.Height == 64,
            "slope collision must be 64×64");
          geometry.Add(new(obj.Id, area, surface, obj.Bool("traversable", true)));
          break;
        case "Actor":
          Vector2 actor = CheckedPosition(obj.Node, obj.Feet());
          var actorPatch = Patch<TiledActorPatch>(obj);
          actors.Add(new(obj.Id, obj.Required("catalog"), actor.X, actor.Y,
            actorPatch?.Rules, actorPatch?.Movement, actorPatch?.Physical, actorPatch?.Traversal));
          break;
        case "Companion":
          string member = obj.Required("member");
          CombatValidation.Id(member);
          companions.Add(new(obj.Id, member, CheckedPosition(obj.Node, obj.Feet()), Patch<CompanionPolicy>(obj), obj.Text("entry")));
          break;
        case "Vehicle":
          Vector2 feet = CheckedPosition(obj.Node, obj.Feet());
          var vehiclePatch = Patch<VehiclePolicy>(obj);
          if (obj.Has("transferable"))
            vehiclePatch = (vehiclePatch ?? new()) with { Transferable = obj.Bool("transferable", false) };
          vehicles.Add(new(obj.Id, obj.Required("catalog"), feet.X, feet.Y, vehiclePatch));
          break;
        case "Prop":
          Vector2 prop = CheckedPosition(obj.Node, obj.Feet());
          props.Add(new(obj.Id, obj.Required("catalog"), prop.X, prop.Y, Patch<PhysicalPolicy>(obj), obj.Bool("transferable", false)));
          break;
        case "Checkpoint":
          Vector2 spawn = CheckedPosition(obj.Node, (Target(obj, "spawn", "Spawn") ??
            throw new InvalidDataException($"{obj.Node.Context}: missing property 'spawn'.")).Point());
          checkpoints.Add(new(obj.Id, Area(obj), spawn.X, spawn.Y));
          break;
        case "Pickup":
          pickups.Add(new(obj.Id, Area(obj), obj.NumberValue("hp"), obj.Int("ammo")));
          break;
        case "Goal":
          obj.Node.Require(goal is null, "duplicate goal");
          goal = Area(obj);
          break;
        case "Environment":
          Box box = Area(obj);
          var route = Target(obj, "path", "Path")?.Polyline();
          var drop = Target(obj, "drop", "Drop");
          var policy = Patch<EnvironmentPolicy>(obj);
          if (obj.Has("enabled")) policy = (policy ?? new()) with { Enabled = obj.Bool("enabled", true) };
          environment.Add(new(obj.Id, obj.Required("catalog"), box, route, obj.Text("signal"),
            obj.Text("key"), policy, drop is null ? null : Area(drop)));
          break;
        case "Traversal":
          regions.Add(new(obj.Id, obj.Required("kind"), Area(obj), obj.Int("priority"), obj.NumberValue("currentX"),
            obj.NumberValue("currentY"), obj.Bool("align", false), obj.Bool("automatic", false),
            obj.Bool("topEntry", true), obj.Bool("bottomEntry", true)));
          break;
        case "Grapple":
          Vector2 point = CheckedPosition(obj.Node, obj.Point());
          var platform = Target(obj, "platform", "Environment");
          if (platform is not null) point -= platform.Position;
          grapples.Add(new(obj.Id, point.X, point.Y, platform?.Id, obj.Text("mode"),
            obj.Bool("enabled", true), obj.Text("tag")));
          break;
        case "GravityZone":
          obj.Node.Require(obj.Has("up"), "missing property 'up'");
          gravity.Add(new(obj.Id, Area(obj), obj.Bool("up", false), obj.Int("priority"), obj.Bool("returnOnExit", true)));
          break;
        case "Path":
          var waypoints = obj.Polyline();
          obj.Node.Require(waypoints.Length >= 2, "a path needs at least two vertices");
          foreach (var waypoint in waypoints) CheckedPosition(obj.Node, waypoint.Vector);
          break;
        case "Drop":
          Area(obj);
          break;
        case "Spawn":
          CheckedPosition(obj.Node, obj.Point());
          break;
        default:
          obj.Node.Require(false, $"unknown gameplay class '{obj.Kind}'");
          break;
      }
    }
    map.Require(defaultEntry is not null, "one Entry needs boolean default=true");
    SceneMarkers markers = new(defaultEntry!, new System.Collections.ObjectModel.ReadOnlyDictionary<string, Vector2>(entries),
      exits.AsReadOnly(), new System.Collections.ObjectModel.ReadOnlyDictionary<string, Box>(cameraZones), facings, zones.AsReadOnly(), unlocks.AsReadOnly(), loadout.AsReadOnly(), companions.AsReadOnly(), progression.AsReadOnly(), savePoints.AsReadOnly(), dialogue.AsReadOnly(), events.AsReadOnly());
    SceneDefinition scene = new(id, bounds, geometry, entries[defaultEntry!], markers: markers);
    CombatCourse? combat = actors.Count + checkpoints.Count + pickups.Count > 0 || goal is not null
      ? new(actors.ToArray(), checkpoints.ToArray(), pickups.ToArray(), goal) : null;
    MapVisuals presentation = new(Path.GetRelativePath(root, path),
      new(map.At("parallaxoriginx").Number(), map.At("parallaxoriginy").Number()), visuals.AsReadOnly(), Array.AsReadOnly(atlases));
    return new(scene, presentation, combat, environment.Count == 0 ? null : new(environment.ToArray()),
      props.ToArray(), regions.ToArray(), new(grapples.ToArray(), gravity.ToArray()), ids, vehicles.ToArray());
  }
}
