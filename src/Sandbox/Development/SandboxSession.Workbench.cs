using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  public bool IsWorkbench { get; private init; }
  public long WorkbenchTicks { get; private set; }
  public long WorkbenchActiveTicks => runTicks;
  public string? WorkbenchBlock => Dialogue is not null ? "Dialogue" : Event is not null ? "Event" :
    OpenShop is not null ? "Shop" : JournalOpen ? "Journal" : RpgOpen ? "Character sheet" :
    WorldMode != "play" ? $"World {WorldMode}" : null;
  public string? WorkbenchTickState => WorkbenchBlock ?? (Scene.Combat?.Freeze > 0 ? "Hit-stop" :
    movementRespawnPending || Scene.Combat?.RespawnPending == true ? "Respawn" :
    Scene.Combat?.GameOver == true ? "Game over" : null);
  public string SceneId => sceneId;
  public Box WorkbenchCameraBounds => zoneCamera.Bounds;
  public string AuthoredZoomSource => zoneCamera.Zone?.Settings?.Zoom is not null
    ? $"zone:{zoneCamera.Zone.Id}" : AuthoredRules.Sources["zoom"];
  public string WorkbenchWorldContext { get; private set; } = "";
  private int debugPlacement;
  private readonly Dictionary<string, string> debugCatalog = new(StringComparer.Ordinal);

  public ResolvedRules AuthoredRules => Character is { } run
    ? content.FormRules(sceneId, run.Form) : content.Effective(sceneId, Profile);
  public Tuning WorkbenchMovement => Scene.Vehicles?.Occupied is { } vehicle ? vehicle.Actor.Spawn.Movement :
    Character is { } run ? run.Tune(run.PendingReturn ? content.FormRules(sceneId, run.BaseForm).Movement : Rules.Movement, patch) :
    Rules.Movement;
  public TuningPatch? WorkbenchPatch => patch;
  public float? WorkbenchZoom => zoom;
  public float AuthoredZoom => zoneCamera.Zone?.Settings?.Zoom ?? AuthoredRules.Camera.Zoom;

  public void AdjustWorkbench(string field, int direction, bool reset = false) {
    RequireWorkbench();
    int index = Array.IndexOf(TuningFields, field);
    if (index < 0) throw new ArgumentException("Unknown tuning field.", nameof(field));
    selection = index;
    AdjustTuning(Math.Sign(direction), reset);
  }

  public void AdvanceWorkbench(double elapsed, Actions held, Actions taps, bool focused) {
    Actions hidden = Actions.Reset | Actions.Profile | Actions.Scene | Actions.Debug;
    if (WorkbenchBlock is null) hidden |= Actions.Pause;
    RequireWorkbench();
    Advance(elapsed, held & ~hidden, taps & ~hidden, focused);
  }

  public static SandboxSession CreateWorkbench(SandboxContent content, WorkbenchStart start) {
    var run = new SandboxSession(content, "none", true) { IsWorkbench = true };
    run.InitializeWorkbench(start);
    return run;
  }

  public void DebugOverlay(bool value) {
    RequireWorkbench();
    Debug = value;
  }

  public string InspectExit(SceneExit exit) {
    if (!Scene.TravelEnabled) return "Travel disabled";
    if (exit.Condition is { } condition) {
      bool allowed = content.World?.Conditions?.ContainsKey(condition) == true
        ? World is not { } world || !WorldActive(sceneId) || world.Check(condition, Scene, Actor, Party)
        : Narrative?.Evaluate(World, content.DialogueCondition(condition), Scene, Actor, Party) == true;
      if (!allowed) return exit.Hint ?? $"Condition '{condition}' is unmet";
    }
    if (exit.Signal is { } signal && Scene.Environment?.Signals.Contains(signal) != true)
      return $"Signal '{signal}' is off";
    if (exit.Key is { } key && !(Scene.Environment?.CountKey(key) > 0)) return $"Key '{key}' is required";
    if (exit.Goal && Scene.Environment?.Won != true && Scene.Combat?.Won != true) return "Clear the local goal";
    return ExitPrompt?.Id == exit.Id && ExitError is { } denied ? denied : "Local gates pass";
  }

  private void InitializeWorkbench(WorkbenchStart start) {
    if (!content.Definitions.TryGetValue(start.Scene, out var definition))
      throw new InvalidDataException($"Unknown scene '{start.Scene}'.");
    if (!SceneTravel.TryEntry(definition, start.Entry, out var feet))
      throw new InvalidDataException($"Unknown entry '{start.Entry}'.");
    sceneId = start.Scene;
    FormTarget? target = null;
    CombatSpawn? player = null;
    Vector2 size;
    TraversalSettings? traversal;
    if (content.Characters is { } catalog) {
      if (start.Profile is not null || start.Member is not null && !content.PartyEnabled ||
          start.Character is not null && content.PartyEnabled)
        throw new InvalidDataException("Choose a controller from the active character or party catalog.");
      string? leader = start.Member ?? (content.PartyEnabled ? content.Party!.Leader : null);
      var member = content.Party?.Members.SingleOrDefault(m => m.Id == leader);
      if (leader is not null && (member is not { Controllable: true } ||
          content.PartyPolicy(sceneId).BlockedMembers?.Contains(leader) == true ||
          leader != content.Party?.Leader && content.PartyPolicy(sceneId).Enabled == false))
        throw new InvalidDataException($"Member '{leader}' cannot lead in this room.");
      if (member?.Candidate == true && content.Party!.Members.Count(m => !m.Candidate) >= content.Party.MaxSize)
        throw new InvalidDataException($"Cannot recruit '{leader}' into a full starting party.");
      string id = member?.Character ?? start.Character ?? catalog.Protagonist;
      if (!catalog.Characters.TryGetValue(id, out var spec))
        throw new InvalidDataException($"Unknown character '{id}'.");
      string form = start.Form ?? spec.StartingForm ?? spec.BaseForm;
      target = content.CharacterTarget(sceneId, form);
      if (!spec.Forms.Contains(form) || target is null || content.CharacterTarget(sceneId, spec.BaseForm) is null ||
          form != spec.BaseForm && !content.CharacterFlag(sceneId, r => r.Enabled) ||
          content.CharacterRestrictions(sceneId, r => r.BlockedForms).Contains(form))
        throw new InvalidDataException($"Form '{form}' is incompatible with '{sceneId}' or '{id}'.");
      CreateIdentities(id, leader, start.Form);
      size = target.Size;
      traversal = target.Traversal;
      player = target.Combat;
      if (player is not null && Party is { } party)
        player = PartyRun.Spawn(party.Active, player, feet);
    } else {
      if (start.Character is not null || start.Form is not null || start.Member is not null)
        throw new InvalidDataException("This game uses movement profiles.");
      profileIndex = Array.FindIndex(content.Profiles, p =>
        (start.Profile is null || p.Id == start.Profile) && content.Eligible(sceneId, p));
      if (profileIndex < 0) throw new InvalidDataException($"Profile '{start.Profile}' is incompatible with '{sceneId}'.");
      if (content.CombatRules[sceneId].Enabled) player = content.Player(sceneId, Profile);
      size = player is null ? (profileIndex % 2 == 0 ? new(44, 104) : new(52, 110)) :
        new(player.Spec.Width, player.Spec.Height);
      traversal = player?.Traversal ?? content.Traversal(sceneId, Profile);
    }
    ResetWorld(restoring: true);
    if (World is { } world) {
      var node = world.Catalog.Nodes.OrderBy(n => n.Key, StringComparer.Ordinal)
        .FirstOrDefault(n => world.Catalog.Stages[n.Value.Stage].Rooms.Contains(sceneId));
      if (node.Key is { } owner) {
        world.Begin(owner, 0, 0);
        WorkbenchWorldContext = $"Stage {world.StageId} / node {owner}. Direct entry bypasses node and arrival gates.";
      } else {
        world.Begin(world.Node, 0, 0);
        WorkbenchWorldContext = $"No owning stage. Scratch world starts at {world.Node}.";
      }
    }
    Scene = new(definition) { TravelEnabled = travel.Enabled(definition) };
    if (player is not null) {
      Scene.EnableCombat(content.Catalog!, content.CombatRules[sceneId], content.Enemies[sceneId], player with { Feet = feet });
      if (Character is { } character) Scene.Combat!.SeedCharacterAmmo(character);
    }
    movementActor = Scene.StartAtEntry(start.Entry, size, traversal, Party);
    Rules = Effective();
    ApplyArrival(new(Scene, movementActor, Scene.ArrivalId!));
    travel.RegisterInitialArrival(Scene, Controller);
    World?.Visit(sceneId, entryId);
    ObserveQuests(Scene, Actor);
    SaveStatus = "Test run / saving disabled";
  }

  public string InspectSpawn(CombatSpawn spawn) =>
    debugCatalog.GetValueOrDefault(spawn.Id) ??
    Scene.Definition.Combat?.Actors.FirstOrDefault(a => a.Id == spawn.Id)?.Actor ??
    spawn.Spec.Art;

  private void RequireWorkbench() {
    if (!IsWorkbench) throw new InvalidOperationException("This command requires a test run.");
  }

  public void SuspendWorkbench(Actions held) {
    RequireWorkbench();
    CancelInput();
    SuppressLauncherInput(held);
  }

  public bool StepWorkbench(Actions held, Actions taps) {
    RequireWorkbench();
    if (WorkbenchBlock is not null) return false;
    long before = WorkbenchTicks;
    clock.Reset();
    AdvanceWorkbench(FixedStep.Seconds, held, taps, true);
    clock.Reset();
    return WorkbenchTicks != before;
  }

  public bool SelectWorkbenchWorldPoint(Vector2 point) {
    RequireWorkbench();
    if (WorldMode != "map") return false;
    SelectWorldPointer(point.X, point.Y);
    if (worldMode == "play") TryEvent(false);
    return true;
  }

  public string SpawnWorkbench(string catalogId, Vector2 feet, bool prop) {
    RequireWorkbench();
    if (WorkbenchBlock is not null || Scene.Vehicles?.Occupied is not null || Scene.Physical?.Carried is not null)
      throw new InvalidOperationException("Close the gameplay modal and release attachments before spawning.");
    string id;
    do {
      id = $"workbench:debug-{++debugPlacement}";
    } while (content.WorkbenchPlacementExists(id));
    if (prop) {
      if (Scene.Physical is not { } physical) throw new InvalidOperationException("Physical props are unavailable here.");
      physical.SpawnChecked(new(id, catalogId, feet.X, feet.Y), Controller);
    } else {
      if (Scene.Combat is not { } combat) throw new InvalidOperationException("Combat is unavailable here.");
      combat.SpawnChecked(content.WorkbenchEnemy(sceneId, catalogId, id, feet), Controller);
    }
    debugCatalog.Add(id, catalogId);
    return id;
  }
}
