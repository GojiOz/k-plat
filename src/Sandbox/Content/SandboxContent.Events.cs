using KPlat.Engine;
using static KPlat.Engine.CombatValidation;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public EventCatalog? Events { get; private set; }

  public bool EventsEnabled(string scene) => Events is { Available: true } catalog &&
    (Scenes[scene].Rules?.Events?.Enabled ?? Rules.Events?.Enabled ?? catalog.Enabled);

  public bool EventFeedback(string scene) => Scenes[scene].Rules?.Events?.ShowFeedback ??
    Rules.Events?.ShowFeedback ?? true;

  private void ReadEvents(string manifest) {
    if (Manifest.Events is not { } file) return;
    Events = ContentJson.Read<EventCatalog>(Resolve(manifest, file));
    Require(Events.Sequences is { Count: > 0 and <= 64 }, "Expected 1–64 event sequences.");
  }

  private void ValidateEvents() {
    if (Events is not { } catalog) {
      Require(Rules.Events is null && Scenes.Values.All(s => s.Rules?.Events is null) &&
        Definitions.Values.All(s => s.Markers?.Events?.Count is not > 0), "Event rules and markers require a catalog.");
      return;
    }
    Require(catalog.Available || !catalog.Enabled && Rules.Events?.Enabled != true &&
      Scenes.Values.All(s => s.Rules?.Events?.Enabled != true), "Cannot enable unavailable events.");
    Require(catalog.Flags?.Count is null or <= 128 && catalog.Counters?.Count is null or <= 128 &&
      (World is null && Dialogue is null && Quests is null || catalog.Flags is null && catalog.Counters is null),
      "Declare shared flags and counters in the world, dialogue or quest catalog when present.");
    Unique(catalog.Flags);
    Unique(catalog.Counters);

    var contexts = catalog.Sequences.Keys.ToDictionary(id => id, _ => new HashSet<string>(StringComparer.Ordinal));
    foreach (var scene in Definitions.Values) {
      var markers = scene.Markers;
      var ids = new HashSet<string>((markers?.Exits ?? []).Select(p => p.Id)
        .Concat((markers?.SavePoints ?? []).Select(p => p.Id))
        .Concat((markers?.Progression ?? []).Select(p => p.Id))
        .Concat((markers?.Dialogue ?? []).Select(p => p.Id)), StringComparer.Ordinal);
      Require(markers?.Events?.Count is null or <= 128, "A room supports at most 128 event triggers.");
      foreach (var trigger in markers?.Events ?? []) {
        DialogueId(trigger.Id);
        Require(ids.Add(trigger.Id) && trigger.Sequence is not null && contexts.ContainsKey(trigger.Sequence) &&
          trigger.Priority is >= -1000 and <= 1000 && trigger.Repeat is "placement" or "sequence" or "always" &&
          trigger.Activation is "interact" or "overlap" or "arrival" or "checkpoint" &&
          (trigger.Condition is null || DialogueCondition(trigger.Condition) is not null) &&
          Inside(scene.Bounds, trigger.Area), $"Invalid event trigger '{scene.Id}/{trigger.Id}'.");
        Require(trigger.Activation switch {
          "arrival" => trigger.Event is not null && markers!.Entries.ContainsKey(trigger.Event) &&
            new SceneTravel(Rules.Travel).Enabled(scene),
          "checkpoint" => CombatRules[scene.Id] is { Enabled: true, Checkpoints: true } &&
            scene.Combat?.Checkpoints?.Any(p => p.Id == trigger.Event) == true,
          _ => trigger.Event is null
        }, $"Invalid event notification for '{scene.Id}/{trigger.Id}'.");
        Local(DialogueCondition(trigger.Condition), scene);
        contexts[trigger.Sequence!].Add(scene.Id);
      }

      foreach (var placement in markers?.Dialogue ?? []) {
        var graph = PlacementGraph(placement);
        if (graph?.Nodes is null) continue;
        foreach (var action in GraphActions(graph))
          if (action is { Kind: "startEvent" } && action.Id is not null && contexts.TryGetValue(action.Id, out var rooms)) rooms.Add(scene.Id);
      }
    }

    foreach (var (id, sequence) in catalog.Sequences) {
      DialogueId(id);
      Require(sequence.Steps is { Count: > 0 and <= 64 }, $"'{id}' requires 1–64 steps.");
      var indices = new Dictionary<string, int>(StringComparer.Ordinal);
      for (int i = 0; i < sequence.Steps.Count; i++) {
        DialogueId(sequence.Steps[i].Id);
        Require(indices.TryAdd(sequence.Steps[i].Id, i), $"'{id}' has a duplicate step ID.");
      }
      var reachable = new HashSet<int> { 0 };
      for (int i = 0; i < sequence.Steps.Count; i++) {
        var step = sequence.Steps[i];
        Require(reachable.Contains(i), $"Unreachable event step '{id}/{step.Id}'.");
        ValidateEventStep(step);
        bool terminal = step.Action is EventAction.End or EventAction.Travel;
        Require(!terminal || step.Next is null, $"Terminal event step '{step.Id}' cannot have a next target.");
        Require(step.Failure is null || step.Condition is not null ||
          step.Action is EventAction.Grant or EventAction.Quest or EventAction.Dialogue or EventAction.Travel or EventAction.Reposition,
          $"Step '{step.Id}' cannot fail.");
        Link(step.Failure);
        if (!terminal && step.Next is null) {
          Require(i + 1 < sequence.Steps.Count, $"'{id}/{step.Id}' falls off the sequence.");
          reachable.Add(i + 1);
        }
        Link(step.Next);
        bool localTarget = step.Target is not null || step.Point is not null;
        Require(!localTarget || contexts[id].Count > 0, $"'{id}/{step.Id}' needs an authored scene context.");
        foreach (var sceneId in contexts[id])
          ValidateEventContext(Definitions[sceneId], step, sequence.Cancel);

        void Link(string? target) {
          if (target is null) return;
          Require(indices.TryGetValue(target, out int next) && next > i,
            $"'{id}/{step.Id}' must target a later step, got '{target}'.");
          reachable.Add(next);
        }
      }
    }

    Events = catalog.Freeze();
  }

  private static bool DialogueCanFinish(Conversation graph) {
    var incoming = graph.Nodes.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
    var pending = new Queue<string>();
    foreach (var (id, node) in graph.Nodes) {
      if (node.Choices is { } choices) {
        if (choices.Any(c => c.Target is null)) pending.Enqueue(id);
        foreach (var choice in choices)
          if (choice.Target is { } target) incoming[target].Add(id);
      } else {
        if (node.Next is null || node.Next.All(route => route.Condition is not null)) pending.Enqueue(id);
        foreach (var route in node.Next ?? []) incoming[route.Target].Add(id);
      }
    }
    var reachable = new HashSet<string>(StringComparer.Ordinal);
    while (pending.TryDequeue(out string? id))
      if (reachable.Add(id))
        foreach (var from in incoming[id]) pending.Enqueue(from);
    return reachable.Count == graph.Nodes.Count;
  }

  private static IEnumerable<AdventureAction?> GraphActions(Conversation graph) =>
    graph.Nodes.Values.SelectMany(n => (n.Choices ?? []).Select(c => c.Action).Prepend(n.Action));

  private static bool Inside(Box bounds, Box area) => area.Width > 0 && area.Height > 0 &&
    area.X >= bounds.X && area.Y >= bounds.Y && area.Right <= bounds.Right && area.Bottom <= bounds.Bottom;

  private Conversation? PlacementGraph(DialoguePlacement placement) {
    string? name = placement.Conversation ?? Dialogue?.Npcs?.GetValueOrDefault(placement.Npc ?? "")?.Conversation;
    return Dialogue?.Conversations.GetValueOrDefault(name ?? "");
  }

  private void ValidateEventContext(SceneDefinition scene, EventStep step, bool canCancel) {
    Local(step.Condition, scene);
    var markers = scene.Markers;
    if (step.Point is { } point)
      Require(point.X >= scene.Bounds.X && point.X <= scene.Bounds.Right &&
        point.Y >= scene.Bounds.Y && point.Y <= scene.Bounds.Bottom, $"'{scene.Id}/{step.Id}': point outside room.");
    if (step.Action == EventAction.Travel)
      Require(new SceneTravel(Rules.Travel).Enabled(scene) && markers?.Exits.Any(e => e.Id == step.Target) == true,
        $"'{scene.Id}/{step.Id}': travel needs a local exit.");
    if (step.Action == EventAction.Focus && step.Target is { } target)
      Require(markers?.Entries.ContainsKey(target) == true || markers?.Dialogue?.Any(p => p.Id == target) == true ||
        Enemies.GetValueOrDefault(scene.Id)?.Any(e => e.Id == target) == true, $"'{scene.Id}/{step.Id}': unknown focus target.");
    if (step.Action is not (EventAction.Dialogue or EventAction.Npc)) return;
    var placement = markers?.Dialogue?.SingleOrDefault(p => p.Id == step.Target);
    Require(placement is not null && Dialogue is not null, $"'{scene.Id}/{step.Id}': unknown dialogue placement.");
    if (step.Action == EventAction.Npc) {
      Require(placement!.Npc is not null, $"'{scene.Id}/{step.Id}': expected an NPC placement.");
      return;
    }
    var graph = PlacementGraph(placement!);
    Require(graph?.Nodes is not null && GraphActions(graph).All(a => a is null ||
      a.Kind is "acceptQuest" or "turnInQuest"), $"'{scene.Id}/{step.Id}': dialogue must exist and cannot open a shop or an event.");
    Require(canCancel && graph!.Cancel || DialogueCanFinish(graph!),
      $"'{scene.Id}/{step.Id}': each dialogue node needs a route to finish or cancellation must be allowed.");
  }

  private void ValidateEventStep(EventStep step) {
    var action = step.Action;
    bool timed = action is EventAction.Wait or EventAction.Caption or EventAction.Focus or EventAction.Fade;
    Require(timed ? step.Ticks is >= 1 and <= 1800 : step.Ticks is null, $"'{step.Id}': invalid ticks.");
    Require((step.Text is not null) == (action is EventAction.Caption or EventAction.Fade) &&
      (action == EventAction.Reposition ? step.Point is not null : step.Point is null || action is EventAction.Focus or EventAction.Npc) &&
      (step.Visible is null || action == EventAction.Npc) &&
      (action != EventAction.Npc || step.Point is not null || step.Facing is not null || step.Visible is not null) &&
      (step.Facing is null || step.Facing is -1 or 1 && action is EventAction.Face or EventAction.Npc) &&
      (action != EventAction.Face || step.Facing is not null) &&
      (step.Grant is not null) == (action == EventAction.Grant) &&
      (step.Quest is not null) == (action == EventAction.Quest) &&
      (action != EventAction.Branch || step.Condition is not null && step.Failure is not null) &&
      (action != EventAction.End || step.Condition is null), $"'{step.Id}': invalid event fields.");
    Require(action switch {
      EventAction.Focus => (step.Target is null) != (step.Point is null),
      EventAction.Travel or EventAction.Dialogue or EventAction.Npc => step.Target is not null,
      _ => step.Target is null
    }, $"'{step.Id}': invalid target.");
    if (step.Target is { } target) DialogueId(target);
    if (step.Text is { } text) Label(text, 100);
    Require(action != EventAction.Fade || step.Text is "in" or "out", $"'{step.Id}': fade expects in or out.");
    if (step.Condition is { } condition) ValidateCondition(World, condition);
    if (step.Quest is { } quest) {
      Require(quest.Kind is "acceptQuest" or "turnInQuest", $"'{step.Id}': invalid quest action.");
      ValidateAdventureAction(quest, null, false);
    }
    ValidateGrant(World, step.Grant);
  }
}
