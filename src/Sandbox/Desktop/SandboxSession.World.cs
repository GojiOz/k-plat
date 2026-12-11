using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  public WorldRun? World { get; private set; }
  public string WorldMode => worldMode;
  public string? WorldError { get; private set; }
  public string? SelectedNode { get; private set; }
  public string WorldEntry => entryId;
  public string? WorldRegionId { get; private set; }
  public bool WorldControls => WorldActive(sceneId);
  public bool WorldHud => World is { } world && WorldActive(sceneId) && content.WorldHud(sceneId, world.Stage);
  public bool CanRetry => World is { } world && world.Stage.Retry && WorldActive(sceneId) &&
    (Scene.Combat?.GameOver != true || world.Stage.RefillLives is > 0 && world.Stage.RefillHp is > 0);
  public WorldMarker? WorldPrompt => World is null || !WorldActive(sceneId) ? null :
    Scene.Definition.Markers?.Progression?.Where(m => m.Area.Overlaps(Controller.Collider) &&
      (m.Kind != "Progression" || !World.Claimed(Placement(Scene, m))))
      .OrderByDescending(m => m.Priority).ThenBy(m => m.Id, StringComparer.Ordinal).FirstOrDefault();
  private string worldMode = "play";
  private string? resultRegion;
  private string? failurePending;
  private readonly Stack<string> mapTrail = new();
  private readonly HashSet<string> pendingRebuild = new(StringComparer.Ordinal);
  private long WorldScore => Scene.Combat?.Score ?? travel.State?.Score ?? 0;
  private int WorldDeaths => Scene.Combat?.Deaths ?? travel.DormantDeaths;

  private bool AdvanceWorld(Actions commandsPressed) {
    if (SelectingCharacter) return false;
    if (worldMode == "play") {
      if (commandsPressed.HasFlag(Actions.WorldRetry) && !Paused) {
        WorldError = null;
        if (CanRetry) StartNode(World!.Node, retry: true);
        else WorldError = "Retry is unavailable.";
        return true;
      }
      return false;
    }
    var input = gameplay.Consume().Pressed;
    if (worldMode == "map") {
      if (commandsPressed.HasFlag(Actions.WorldRetry) && CanRetry) StartNode(World!.Node, retry: true);
      else if (input.HasFlag(Actions.Primary) || commandsPressed.HasFlag(Actions.Pause)) {
        if (mapTrail.TryPop(out var previous)) {
          SelectedNode = previous;
          WorldRegionId = World!.Catalog.Nodes[previous].Region;
          WorldError = null;
        } else {
          WorldModeChange(Scene.Combat?.GameOver == true ? "failed" : "play");
        }
      } else if ((input & (Actions.Jump | Actions.Interact)) != 0 && SelectedNode is { } id) {
        StartNode(id);
      } else {
        NavigateWorld(input);
      }
    } else if (worldMode != "end") {
      if (commandsPressed.HasFlag(Actions.WorldRetry) && CanRetry) StartNode(World!.Node, retry: true);
      else if ((input & (Actions.Jump | Actions.Interact | Actions.Primary)) != 0) {
        if (failurePending is { } pending) CompleteWorldOutcome(pending, true);
        else if (resultRegion is { } region) OpenWorld(region);
        else if (worldMode == "results") WorldModeChange("play");
      }
    }
    return true;
  }

  private bool CanLeaveStage() {
    if (Scene.Vehicles?.Occupied is not null) WorldError = "Dismount before leaving the stage.";
    else if (Scene.Physical?.Carried is not null) WorldError = "Put down the held entity first.";
    else return true;
    return false;
  }

  private void CommitNode(string id, TravelArrival arrival) {
    var world = World!;
    var target = world.Catalog.Stages[world.Catalog.Nodes[id].Stage];
    if (target.Attempt == "fresh")
      foreach (var room in target.Rooms)
        if (room != arrival.Scene.Definition.Id) pendingRebuild.Add(room);
    world.Begin(id, arrival.Scene.Combat?.Score ?? travel.State?.Score ?? 0,
      arrival.Scene.Combat?.Deaths ?? travel.DormantDeaths);
    ApplyArrival(arrival);
    movementRespawnPending = false;
    world.Visit(sceneId, entryId);
    ObserveQuests(Scene, Actor);
  }

  private void CompleteWorldOutcome(string id, bool failure = false) {
    var world = World!;
    var outcome = world.Stage.Outcomes[id];
    long score = WorldScore;
    int deaths = WorldDeaths;
    string region = world.Catalog.Nodes[world.Node].Region;
    string stage = world.StageId;
    WorldError = null;
    if ((!world.Claimed($"outcome:{world.StageId}/{id}") || outcome.RepeatReward) &&
        !world.CanGrant(outcome.Grant, Actor, Party, Scene)) {
      WorldError = RpgDenial(outcome.Grant, Scene) ?? "The controlled character cannot receive the reward here.";
      return;
    }
    string? destination = outcome.Destination == "retry" ? world.Node : outcome.Node;
    TravelArrival? arrival = null;
    if (destination is not null) {
      arrival = ProbeNode(destination, outcome.Entry, failure);
      if (arrival is null) return;
    } else if ((outcome.Destination is "map" or "end" || outcome.Results) && !CanLeaveStage()) return;

    world.Complete(id, outcome, score, deaths, arrival?.Actor ?? Actor, Party, arrival?.Scene ?? Scene);
    ObserveQuests(Scene, Actor);
    failurePending = null;
    if (arrival is not null) CommitNode(destination!, arrival);
    resultRegion = outcome.Destination == "map" ? outcome.Region ?? region : null;
    if (outcome.Destination == "end") WorldModeChange("end");
    else if (outcome.Results) WorldModeChange("results");
    else if (resultRegion is not null) OpenWorld(resultRegion);
    else WorldModeChange("play");
    if (!failure) {
      if (arrival is not null) QueueAuto("entry", entryId);
      QueueAuto("outcome", $"{stage}/{id}");
    }
  }

  private string? GateExit(SceneInstance room, Motor actor, SceneExit exit) {
    ObserveQuests(room, actor);
    if (exit.Condition is not { } id) return null;
    bool allowed = content.World?.Conditions?.ContainsKey(id) == true
      ? World is not { } world || !WorldActive(room.Definition.Id) || world.Check(id, room, actor, Party)
      : Narrative?.Evaluate(World, content.DialogueCondition(id), room, actor, Party) == true;
    return allowed ? null : exit.Hint ?? $"Requirement '{id}' is unmet.";
  }

  private void HandleGameOver() {
    if (World is not { InAttempt: true } world || !WorldActive(sceneId) || world.Stage.Failure is not { } failure)
      return;
    failurePending = failure;
    CompleteWorldOutcome(failure, true);
    if (failurePending is not null) WorldModeChange("failed", clearError: false);
  }

  private void NavigateWorld(Actions input) {
    var world = World!;
    var region = world.Catalog.Regions[WorldRegionId!];
    if (SelectedNode is not { } current) return;
    var nodes = world.Visible(WorldRegionId!).ToArray();
    int dx = (input.HasFlag(Actions.Right) ? 1 : 0) - (input.HasFlag(Actions.Left) ? 1 : 0);
    int dy = (input.HasFlag(Actions.Down) ? 1 : 0) - (input.HasFlag(Actions.Up) ? 1 : 0);
    if (dx == 0 && dy == 0) return;
    int index = Array.IndexOf(nodes, current);
    if (region.Presentation == "list") {
      SelectedNode = nodes[(index + (dy != 0 ? dy : dx) + nodes.Length) % nodes.Length];
    } else if (region.Presentation == "grid") {
      SelectedNode = nodes[Math.Clamp(index + dx + dy * 4, 0, nodes.Length - 1)];
    } else {
      var origin = world.Catalog.Nodes[current];
      var next = (origin.Links ?? []).Where(world.Discovered).Select(id => (Id: id, Node: world.Catalog.Nodes[id]))
        .Where(n => world.Catalog.Regions[n.Node.Region].Presentation is "map" or "list" or "grid")
        .Select(n => (n.Id, Along: (n.Node.X - origin.X) * dx + (n.Node.Y - origin.Y) * dy,
          Across: Math.Abs((n.Node.X - origin.X) * dy - (n.Node.Y - origin.Y) * dx)))
        .Where(n => n.Along > 0).OrderBy(n => (double)n.Across / n.Along).ThenBy(n => n.Along)
        .ThenBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
      if (next.Id is not null) {
        string destination = world.Catalog.Nodes[next.Id].Region;
        if (WorldRegionId != destination) mapTrail.Push(current);
        SelectedNode = next.Id;
        WorldRegionId = destination;
      }
    }
    WorldError = null;
  }

  internal string? NodeDenial(string id) => World?.Denial(id, Scene, Actor, Party);

  private void OpenWorld(string region) {
    mapTrail.Clear();
    WorldRegionId = region;
    SelectedNode = World!.Catalog.Nodes[World.Node].Region == region ? World.Node : World.Visible(region).FirstOrDefault();
    WorldModeChange("map");
  }

  private static string Placement(SceneInstance scene, WorldMarker marker) => $"placement:{scene.Definition.Id}/{marker.Id}";

  private TravelArrival? ProbeNode(string id, string? entry, bool failure) {
    var world = World!;
    var stage = world.Catalog.Stages[world.Catalog.Nodes[id].Stage];
    bool fresh = stage.Attempt == "fresh";
    var policy = new StageArrivalPolicy(fresh, stage.RefillLives, stage.RefillHp, stage.RefillAmmo,
      stage.RefillAbilities, failure);
    if (!content.WorldEnabled(stage.Scene, stage)) {
      WorldError = "The destination disables world progression.";
      return null;
    }
    var route = new SceneExit($"stage:{id}", default, stage.Scene, entry ?? stage.Entry,
      Held: stage.Held, Mounted: stage.Mounted, Party: stage.Party);
    var arrival = travel.TryArrival(Scene, Actor, route,
      (room, reentry) => TravelDestination(room, reentry, fresh || pendingRebuild.Contains(room)), policy);
    if (arrival is null) WorldError = travel.Blocked;
    return arrival;
  }

  private void ProgressMarker(SceneInstance scene, Motor actor, WorldMarker marker) {
    var world = World!;
    ObserveQuests(scene, actor);
    if (scene.Combat is null) movementCache[sceneId] = movementActor = actor;
    WorldError = null;
    if (marker.Goal && scene.Environment?.Won != true && scene.Combat?.Won != true ||
        marker.Boss is { } boss && scene.Combat?.Spawns.Any(s => s.Definition.Id == boss && s.Defeated) != true ||
        !world.Check(marker.Condition, scene, actor, Party)) {
      WorldError = marker.Hint ?? "The local requirements are unmet.";
      return;
    }
    switch (marker.Kind) {
      case "StageOutcome":
        CompleteWorldOutcome(marker.Target);
        break;
      case "StagePortal":
        StartNode(marker.Target);
        break;
      case "WorldMenu" when CanLeaveStage():
        OpenWorld(marker.Target);
        break;
      case "Progression":
        string claim = Placement(scene, marker);
        var grant = world.Catalog.Discoveries![marker.Target];
        if (!world.Claimed(claim)) {
          if (world.CanGrant(grant, actor, Party, scene)) world.Grant(claim, grant, actor, party: Party, scene: scene);
          else WorldError = RpgDenial(grant, scene) ?? "The controlled character cannot receive this grant here.";
        }
        break;
    }
  }

  private void ResetWorld(bool restoring = false) {
    pendingRebuild.Clear();
    mapTrail.Clear();
    resultRegion = failurePending = WorldError = WorldRegionId = SelectedNode = null;
    worldMode = "play";
    World = content.World is { Available: true } definition && definition.Stages.Values.Any(stage =>
      stage.Rooms.Any(room => content.WorldEnabled(room, stage))) ? new(definition, partyClaims, Narrative) : null;
    travel.ActiveTick = World is { } world ? () => {
      if (WorldActive(sceneId) && !movementRespawnPending) world.Advance();
    } : null;
    travel.ExitGate = World is null && Narrative is null ? null : GateExit;
    travel.Progression = World is null ? null : ProgressMarker;
    travel.ProgressionEnabled = World is null ? null : (room, marker) =>
      WorldActive(room.Definition.Id) &&
      (marker.Kind != "StageOutcome" || World!.InAttempt) &&
      (marker.Kind != "Progression" || !World!.Claimed(Placement(room, marker)));
    if (World is null || restoring) return;
    var boot = World.Stage;
    if (WorldActive(sceneId) && (boot.Entry != "default" && boot.Entry != entryId || boot.RefillLives.HasValue ||
        boot.RefillHp.HasValue || boot.RefillAmmo.HasValue || boot.RefillAbilities)) {
      if (ProbeNode(World.Node, boot.Entry, false) is not { } arrival)
        throw new InvalidDataException($"World start could not arrive: {WorldError}");
      ApplyArrival(arrival);
    }
    World.Begin(World.Node, WorldScore, WorldDeaths);
    if (Character is { Rpg: not null } run) AttachCharacter(content.CharacterTarget(sceneId, run.Form));
    World.Visit(sceneId, entryId);
    ObserveQuests(Scene, Actor);
    if (World.Catalog.OpenAtStart && !SelectingCharacter && WorldActive(sceneId)) OpenWorld(World.Catalog.Nodes[World.Node].Region);
  }

  private void SelectWorldPointer(float x, float y) {
    var entry = WorldMenuLayout.Entries(World!, WorldRegionId!, SelectedNode)
      .FirstOrDefault(n => x >= n.Area.X && x < n.Area.Right && y >= n.Area.Y && y < n.Area.Bottom);
    if (entry.Id is null) return;
    if (entry.Id == SelectedNode) StartNode(entry.Id);
    else {
      SelectedNode = entry.Id;
      WorldError = null;
    }
  }

  private void StartNode(string id, bool retry = false) {
    WorldError = retry ? null : NodeDenial(id);
    if (WorldError is not null) return;
    if (ProbeNode(id, null, Scene.Combat?.GameOver == true) is not { } arrival) return;
    failurePending = resultRegion = null;
    CommitNode(id, arrival);
    WorldModeChange("play");
    QueueAuto("entry", entryId);

  }

  private bool WorldActive(string scene) => World is { } world && content.WorldEnabled(scene, world.Stage);

  public string? WorldArt(string? file) => file is null ? null : content.WorldArt(file);

  private void WorldModeChange(string mode, bool clearError = true) {
    worldMode = mode;
    if (clearError) WorldError = null;
    CancelInput();
    gameplay.SuppressHeld();
    commands.SuppressHeld();
    clock.Reset();
  }
}
