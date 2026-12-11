using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  private readonly HashSet<string> overlapEvents = new(StringComparer.Ordinal);
  private readonly Dictionary<string, DialoguePlacement> eventNpcs = new(StringComparer.Ordinal);
  private readonly HashSet<string> hiddenEventNpcs = new(StringComparer.Ordinal);
  private SceneInstance? eventRoom;
  private string? eventArrival;
  private TravelArrival? eventTravel;
  private readonly TrackingCamera cinematic = new();
  private bool cameraOverride;
  private Vector2 panStart;
  private Vector2 panTarget;
  private float fadeStart;
  private bool? eventCondition;
  public EventRunner? Event { get; private set; }
  public EventState? EventHistory => Narrative?.Events;
  public string? EventCaption { get; private set; }
  public string? EventStatus { get; private set; }
  public float EventFade { get; private set; }
  public TrackingCamera RenderCamera => cameraOverride ? cinematic : Camera;
  public Box RenderViewport => Viewport with {
    X = Viewport.X + RenderCamera.Center.X - Camera.Center.X,
    Y = Viewport.Y + RenderCamera.Center.Y - Camera.Center.Y
  };
  public IEnumerable<EventTrigger> EventPanels => !content.EventsEnabled(sceneId) ? [] :
    EventMarkers.Where(p => p.Activation == "interact" && EventAvailable(p));
  public string? EventPrompt => Event is null && !Paused && Dialogue is null && ManualPoint is null &&
    DialogueCandidate is null && content.EventsEnabled(sceneId) &&
    EventPanels.Any(p => p.Area.Overlaps(Controller.Collider))
      ? "Interact to start event" : null;
  public bool ShowEventFeedback => content.EventFeedback(sceneId);
  public string EventDebug => $"Event {Event?.Id ?? "-"} / {Event?.Step.Id ?? "-"}  " +
    $"trigger {Event?.Placement ?? "-"}  wait {Event?.Remaining ?? 0}  condition {eventCondition?.ToString() ?? "-"}  " +
    $"camera {(cameraOverride ? "event" : "tracking")}  input {(Dialogue is not null ? "dialogue" : Event is null ? "play" : "event")}  " +
    $"claims {EventHistory?.ClaimCount ?? 0}  {EventStatus ?? Event?.Denial}";
  public string EventClaims => string.Join("   ", EventHistory?.Claims.Take(3) ?? []);
  private IReadOnlyList<EventTrigger> EventMarkers => Scene.Definition.Markers?.Events ?? [];

  private bool AdvanceEvent(double elapsed, Actions command) {
    if (Event is not { } runner) return false;
    var input = gameplay.Consume().Pressed;
    if ((command & Actions.Pause) != 0 || (input & (Actions.Grab | Actions.Context)) != 0) {
      if (runner.CanCancel) {
        ClearEvent();
        EventStatus = "Event cancelled.";
        SuppressModalInput();
        return true;
      }
      EventStatus = "Finish this event to return.";
    }
    clock.Advance(elapsed, () => {
      if (Dialogue is null) runner.Tick(ExecuteEvent, InterpolateEvent);
    });
    if (!runner.Finished) return true;
    var arrival = eventTravel;
    if (runner.Succeeded) {
      EventHistory!.Complete(runner.Id, runner.Placement is { } key &&
        EventMarkers.Any(p => p.Repeat == "placement" && key == $"{sceneId}/{p.Id}") ? key : null);
      ObserveQuests(Scene, Actor);
    }
    ClearEvent();
    EventStatus = runner.Denial;
    SuppressModalInput();
    if (arrival is not null) {
      ApplyArrival(arrival);
      World?.Visit(sceneId, entryId);
      ObserveQuests(Scene, Actor);
      QueueAuto("entry", entryId);
      EvaluateSaveTick(null, false);
    }
    return true;
  }

  private void ClearEvent() {
    Event = null;
    EventCaption = EventStatus = null;
    EventFade = 0;
    eventCondition = null;
    cameraOverride = false;
    eventTravel = null;
    eventNpcs.Clear();
    hiddenEventNpcs.Clear();
  }

  public bool EventNpcVisible(DialoguePlacement placement) => !hiddenEventNpcs.Contains(placement.Id);

  public DialoguePlacement EventNpc(DialoguePlacement placement) => eventNpcs.GetValueOrDefault(placement.Id) ?? placement;

  private bool EventAvailable(EventTrigger marker) => marker.Repeat switch {
    "sequence" => EventHistory?.Completed(marker.Sequence) != true,
    "placement" => EventHistory?.Placed($"{sceneId}/{marker.Id}") != true,
    _ => true
  };

  private Vector2 EventFocus(string target) {
    var markers = Scene.Definition.Markers;
    var npc = markers?.Dialogue?.FirstOrDefault(p => p.Id == target);
    if (npc is not null) return EventNpc(npc).Feet?.Vector ??
      new(npc.Area.X + npc.Area.Width / 2, npc.Area.Y + npc.Area.Height / 2);
    if (markers?.Entries.TryGetValue(target, out var point) == true) return point;
    return Scene.Combat?.Spawns.FirstOrDefault(s => s.Definition.Id == target)?.Actor?.Motor.Center ??
      content.Enemies[sceneId].Single(s => s.Id == target).Feet;
  }

  private ProgressionGrant? EventGrant(string source) {
    if (!source.StartsWith("event:", StringComparison.Ordinal)) return null;
    var path = source[6..].Split('/');
    return path.Length == 2 ? content.Events?.Sequences.GetValueOrDefault(path[0])?.Steps
      .FirstOrDefault(s => s.Id == path[1])?.Grant : null;
  }

  private string? EventPlacementSequence(string key) {
    var path = key.Split('/');
    if (path.Length != 2) return null;
    return content.Definitions.GetValueOrDefault(path[0])?.Markers?.Events?
      .FirstOrDefault(p => p.Id == path[1] && p.Repeat == "placement")?.Sequence;
  }

  private string? EventStartDenial(string id) {
    if (Event is not null) return "An event is already active.";
    if (!content.EventsEnabled(sceneId) || content.Events?.Sequences.ContainsKey(id) != true)
      return "This event is unavailable here.";
    if (worldMode != "play" || Paused || movementRespawnPending || Actor.Beyond(Scene.Definition.Bounds) ||
        Scene.Combat is { Freeze: > 0 } or { GameOver: true } or { RespawnPending: true } or { Player.Hp: <= 0 } or { CanChangeForm: false })
      return "Wait until you have recovered.";
    return Scene.Vehicles?.Occupied is not null || Scene.Physical?.Carried is not null || Scene.Physical?.Grip is not null ||
      Actor.GravitySign < 0 || Actor.Locomotion?.Mode is not (null or "normal") || Actor.IsCrouched ||
      Character?.PendingReturn == true ? "Finish traversal or release your attachment before starting the event." : null;
  }

  private EventResult ExecuteEvent(EventStep step) {
    EventCaption = null;
    if (step.Condition is { } condition) {
      eventCondition = Narrative!.Evaluate(World, condition, Scene, Actor, Party);
      if (eventCondition == false) return step.Action == EventAction.Branch
        ? new(Alternate: true) : new("The event requirement was not met.");
    }
    switch (step.Action) {
      case EventAction.Caption:
        EventCaption = step.Text;
        break;
      case EventAction.Fade:
        fadeStart = EventFade;
        break;
      case EventAction.Focus:
        panStart = RenderCamera.Center;
        panTarget = step.Point?.Vector ?? EventFocus(step.Target!);
        SetCinematic(panStart);
        break;
      case EventAction.Track:
        cameraOverride = false;
        break;
      case EventAction.Dialogue:
        var placement = Scene.Definition.Markers!.Dialogue!.Single(p => p.Id == step.Target);
        if (!VisibleDialogue.Contains(placement) || DialogueGraph(placement) is not { } graph)
          return new("The speaker is unavailable.");
        Dialogue = Narrative!.Start(graph, World, Scene, Actor, Party, placement.Npc);
        if (Dialogue is null) return new("There is no available conversation.");
        activeDialoguePlacement = placement;
        DialogueSelection = DialoguePage = 0;
        // This call runs inside the sequence clock. Reset it after returning.
        gameplay.SuppressHeld();
        commands.SuppressHeld();
        return new(Suspend: true);
      case EventAction.Grant:
        string source = $"event:{Event!.Id}/{step.Id}";
        string? denial = Narrative!.TryGrant(source, step.Grant, false, World, Scene, Actor, Party);
        if (denial is not null) return new(denial);
        EventHistory!.Claim(source);
        RefreshAfterEventGrant();
        break;
      case EventAction.Quest:
        if (Quests is not { } quests) return new("Quests are unavailable.");
        string? questDenial = quests.Apply(step.Quest!, Narrative!, World, Scene, Actor, Party);
        if (questDenial is not null) return new(questDenial);
        RefreshAfterEventGrant();
        break;
      case EventAction.Npc:
        var npc = Scene.Definition.Markers!.Dialogue!.Single(p => p.Id == step.Target);
        var current = EventNpc(npc);
        eventNpcs[npc.Id] = current with { Feet = step.Point ?? current.Feet, Facing = step.Facing ?? current.Facing };
        if (step.Visible == false) hiddenEventNpcs.Add(npc.Id);
        if (step.Visible == true) hiddenEventNpcs.Remove(npc.Id);
        break;
      case EventAction.Face:
        Actor.Look(step.Facing!.Value);
        break;
      case EventAction.Reposition:
        if (!Scene.TryReposition(Actor, step.Point!.Value.Vector)) return new("The scripted mark is blocked or out of reach.");
        break;
      case EventAction.Travel:
        var exit = Scene.Definition.Markers!.Exits.Single(e => e.Id == step.Target);
        if (exit.Facing != 0 && exit.Facing != Controller.Facing) return new("Face the exit before leaving.");
        eventTravel = travel.TryArrival(Scene, Actor, exit, TravelDestination);
        return new(eventTravel is null ? travel.Blocked ?? "Travel was denied." : null);
    }
    return new();
  }

  private void InterpolateEvent(EventStep step, float progress) {
    if (step.Action == EventAction.Focus) SetCinematic(Vector2.Lerp(panStart, panTarget, progress));
    if (step.Action == EventAction.Fade) EventFade = fadeStart + ((step.Text == "out" ? 1 : 0) - fadeStart) * progress;
  }

  private void LatchEventRoom(bool force = false) {
    if (!force && eventRoom == Scene) return;
    eventRoom = Scene;
    eventArrival = null;
    overlapEvents.Clear();
    overlapEvents.UnionWith(EventMarkers.Where(p => p.Activation == "overlap" && p.Area.Overlaps(Controller.Collider))
      .Select(p => p.Id));
  }

  private void RefreshAfterEventGrant() {
    Scene.Combat?.RefreshRpg();
    if (Scene.Combat is null && Character is { } run)
      travel.ClampDormantHp(content.CharacterTarget(sceneId, run.Form)?.EffectiveHp(run));
    Rules = Effective();
    ObserveQuests(Scene, Actor);
  }

  private void SetCinematic(Vector2 target) {
    cameraOverride = true;
    cinematic.Update(zoneCamera.Bounds, target, 0, CameraSettings, true);
  }

  private void StartEvent(string id, string? placement) {
    ClearEvent();
    Event = new EventRunner(id, content.Events!.Sequences[id], placement);
    Actor.ClearJumpInput();
    SuppressModalInput();
  }

  private bool TryEvent(bool interact, string? checkpoint = null) {
    if (!content.EventsEnabled(sceneId) || Event is not null) return false;
    var inside = EventMarkers.Where(p => p.Activation == "overlap" && p.Area.Overlaps(Controller.Collider)).ToArray();
    overlapEvents.IntersectWith(inside.Select(p => p.Id));
    string? arrival = eventArrival;
    eventArrival = null;
    var candidate = EventMarkers.Where(p => EventAvailable(p) && (p.Activation switch {
      "arrival" => p.Event == arrival,
      "checkpoint" => p.Event == checkpoint,
      "overlap" => inside.Contains(p) && !overlapEvents.Contains(p.Id),
      _ => interact && p.Area.Overlaps(Controller.Collider)
    })).OrderByDescending(p => p.Priority).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
    overlapEvents.UnionWith(inside.Select(p => p.Id));
    if (candidate is null) return false;
    EventStatus = EventStartDenial(candidate.Sequence);
    if (EventStatus is null && !Narrative!.Evaluate(World, content.DialogueCondition(candidate.Condition), Scene, Actor, Party))
      EventStatus = "The event requirement was not met.";
    if (EventStatus is not null) return false;
    StartEvent(candidate.Sequence, $"{sceneId}/{candidate.Id}");
    return true;
  }
}
