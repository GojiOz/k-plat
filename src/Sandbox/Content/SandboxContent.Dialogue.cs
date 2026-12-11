using KPlat.Engine;
using static KPlat.Engine.CombatValidation;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public DialogueCatalog? Dialogue { get; private set; }
  private string? dialoguePath;

  public ProgressionCondition? DialogueCondition(string? id) => id is null ? null :
    Dialogue?.Conditions?.GetValueOrDefault(id) ?? World?.Conditions?.GetValueOrDefault(id);

  public string DialogueArt(string file) => Resolve(dialoguePath!, file);

  public bool DialogueEnabled(string scene) => Dialogue is { Available: true } catalog &&
    (Scenes[scene].Rules?.Dialogue?.Enabled ?? Rules.Dialogue?.Enabled ?? catalog.Enabled);

  public bool DialoguePrompt(string scene) => Scenes[scene].Rules?.Dialogue?.ShowPrompt ??
    Rules.Dialogue?.ShowPrompt ?? Scenes[scene].Rules?.ShowHud ?? Rules.ShowHud ?? true;

  private IEnumerable<ProgressionGrant?> DialogueGrants() =>
    (Dialogue?.Conversations?.Values ?? []).SelectMany(graph => (graph.Nodes?.Values ?? [])
      .SelectMany(node => (node.Choices ?? []).Select(choice => choice.Grant).Prepend(node.Grant)));

  private void ReadDialogue(string manifest) {
    if (Manifest.Dialogue is not { } file) return;
    dialoguePath = Resolve(manifest, file);
    Dialogue = ContentJson.Read<DialogueCatalog>(dialoguePath);
    Require(Dialogue.Conversations is { Count: > 0 and <= 64 }, "Expected 1–64 conversations.");
  }

  private void ValidateDialogue() {
    if (Dialogue is not { } catalog) {
      Require(Rules.Dialogue is null && Scenes.Values.All(scene => scene.Rules?.Dialogue is null) &&
        Definitions.Values.All(scene => scene.Markers?.Dialogue?.Count is not > 0),
        "Dialogue rules and markers require a dialogue catalog.");
      return;
    }
    Require(catalog.Available || !catalog.Enabled && Rules.Dialogue?.Enabled != true &&
      Scenes.Values.All(s => s.Rules?.Dialogue?.Enabled != true), "Cannot enable unavailable dialogue.");
    Require(World is null || catalog.Flags is null && catalog.Counters is null,
      "Declare shared flags and counters in the world catalog when present.");
    Require(catalog.Flags?.Count is null or <= 128 && catalog.Counters?.Count is null or <= 128 &&
      catalog.Portraits?.Count is null or <= 128 && catalog.Npcs?.Count is null or <= 128, "Dialogue catalog limit exceeded.");
    Unique(catalog.Flags);
    Unique(catalog.Counters);
    Require(catalog.Conditions?.Count is null or <= 128, "Dialogue condition limit exceeded.");
    foreach (var (id, condition) in catalog.Conditions ?? new Dictionary<string, ProgressionCondition>()) {
      DialogueId(id);
      Require(World?.Conditions?.ContainsKey(id) != true, $"Dialogue condition '{id}' shadows a world condition.");
      ValidateCondition(World, condition);
    }

    foreach (var (id, file) in catalog.Portraits ?? new Dictionary<string, string>()) {
      DialogueId(id);
      Art(file);
    }
    foreach (var (id, npc) in catalog.Npcs ?? new Dictionary<string, DialogueNpc>()) {
      DialogueId(id);
      Label(npc.Name, 80);
      Require(npc.Facing is -1 or 1 && npc.Height is >= 16 and <= 256 &&
        (npc.Conversation is null || catalog.Conversations.ContainsKey(npc.Conversation)), $"Invalid NPC '{id}'.");
      Art(npc.Sprite);
      Portrait(npc.Portrait, false);
    }
    int choiceCount = 0;
    int nodeCount = 0;
    foreach (var (id, graph) in catalog.Conversations) {
      DialogueId(id);
      Require(graph.Nodes is { Count: > 0 and <= 256 }, $"'{id}': expected 1–256 nodes.");
      nodeCount += graph.Nodes.Count;
      Routes(graph, graph.Entry);
      foreach (var (key, node) in graph.Nodes) {
        DialogueId(key);
        Require(!string.IsNullOrWhiteSpace(node.Text) && node.Text.Length <= 4096 &&
          !node.Text.Any(c => char.IsControl(c) && c != '\n'), $"'{id}/{key}': invalid line text.");
        Require(node.Speaker is "npc" or "protagonist" or "narrator" ||
          node.Speaker == "named" && node.Name is not null, $"'{id}/{key}': invalid speaker.");
        if (node.Name is { } name) Label(name, 80);
        Portrait(node.Portrait, true);
        Require(node.Side is null or "left" or "right", $"'{id}/{key}': invalid portrait side.");
        Require(node.Choices is null || node.Next is null && node.Grant is null && node.Action is null &&
          node.Choices.Count is > 0 and <= 24, $"'{id}/{key}': choices cannot share next routes or a grant.");
        Require(!node.Repeat || node.Grant is not null, $"'{id}/{key}': repeat requires a grant.");
        ValidateGrant(World, node.Grant);
        ValidateAdventureAction(node.Action, node.Grant, node.Next is not null);
        if (node.Next is { } next) Routes(graph, next);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var choice in node.Choices ?? []) {
          choiceCount++;
          DialogueId(choice.Id);
          Label(choice.Label, 100);
          if (choice.Locked is { } locked) Label(locked, 160);
          Require(ids.Add(choice.Id) && (choice.Target is null || graph.Nodes.ContainsKey(choice.Target)) &&
            (!choice.Repeat || choice.Grant is not null), $"'{id}/{key}': invalid choice target, repeat or duplicate ID.");
          if (choice.Condition is { } condition) ValidateCondition(World, condition);
          ValidateGrant(World, choice.Grant);
          ValidateAdventureAction(choice.Action, choice.Grant, choice.Target is not null);
        }
      }
      var reachable = new HashSet<string>(StringComparer.Ordinal);
      var pending = new Stack<string>(graph.Entry.Select(r => r.Target));
      while (pending.TryPop(out string? key)) {
        if (!reachable.Add(key)) continue;
        var node = graph.Nodes[key];
        foreach (var route in node.Next ?? []) pending.Push(route.Target);
        foreach (var choice in node.Choices ?? []) if (choice.Target is { } target) pending.Push(target);
      }
      Require(reachable.Count == graph.Nodes.Count, $"'{id}' has unreachable dialogue nodes.");
    }
    Require(nodeCount + choiceCount <= 2048, "Dialogue catalog exceeds 2048 total nodes and choices.");

    foreach (var scene in Definitions.Values) {
      var ids = new HashSet<string>((scene.Markers?.Exits ?? []).Select(p => p.Id)
        .Concat((scene.Markers?.SavePoints ?? []).Select(p => p.Id))
        .Concat((scene.Markers?.Progression ?? []).Select(p => p.Id)), StringComparer.Ordinal);
      foreach (var marker in scene.Markers?.Dialogue ?? []) {
        DialogueId(marker.Id);
        var npc = catalog.Npcs?.GetValueOrDefault(marker.Npc ?? "");
        string? conversation = marker.Conversation ?? npc?.Conversation;
        Require(ids.Add(marker.Id) && (marker.Npc is null || npc is not null) &&
          (conversation is null ? npc is not null && marker.Activation == "interact" : catalog.Conversations.ContainsKey(conversation)) &&
          marker.Activation is "interact" or "overlap" && marker.Range is >= 0 and <= 512 &&
          marker.Facing is null or -1 or 0 or 1 && marker.RequireFacing is -1 or 0 or 1 &&
          (marker.Condition is null || DialogueCondition(marker.Condition) is not null) &&
          (npc is null ? marker.Feet is null && marker.Facing is null : marker.Feet is { } feet &&
            feet.X >= scene.Bounds.X && feet.X <= scene.Bounds.Right && feet.Y >= scene.Bounds.Y && feet.Y <= scene.Bounds.Bottom),
          $"'{scene.Id}/{marker.Id}': invalid dialogue placement.");
        var area = marker.Area;
        Require(area.Width > 0 && area.Height > 0 && area.X >= scene.Bounds.X && area.Y >= scene.Bounds.Y &&
          area.Right <= scene.Bounds.Right && area.Bottom <= scene.Bounds.Bottom, $"'{scene.Id}/{marker.Id}': invalid area.");
        if (marker.Prompt is { } label) Label(label, 80);
        Local(DialogueCondition(marker.Condition), scene);
        if (conversation is null) continue;
        var graph = catalog.Conversations[conversation];
        foreach (var condition in graph.Entry.Select(r => r.Condition).Concat(graph.Nodes.Values.SelectMany(n =>
          (n.Next ?? []).Select(r => r.Condition).Concat((n.Choices ?? []).Select(c => c.Condition)))))
          Local(condition, scene);
        foreach (var action in graph.Nodes.Values.SelectMany(n => (n.Choices ?? []).Select(c => c.Action).Prepend(n.Action)))
          if (action is { Kind: "openShop" } && Shops?.Shops.GetValueOrDefault(action.Id)?.Offers is { } offers)
            foreach (var offer in offers.Values) Local(offer.Condition, scene);
        Require(npc is not null || graph.Nodes.Values.All(n => n.Speaker != "npc"),
          $"'{scene.Id}/{marker.Id}': NPC speaker requires an NPC placement.");
      }
    }

    Dialogue = catalog.Freeze();

    void Art(string file) {
      Require(!string.IsNullOrWhiteSpace(file), "Dialogue art requires a PNG path.");
      DialogueArtwork.Validate(DialogueArt(file));
    }

    void Portrait(string? id, bool allowNone) => Require(id is null || allowNone && id == "none" ||
      catalog.Portraits?.ContainsKey(id) == true, $"Unknown dialogue portrait '{id}'.");

    void Routes(Conversation graph, IReadOnlyList<DialogueRoute> routes) {
      Require(routes is { Count: > 0 and <= 32 } && routes.Take(routes.Count - 1).All(r => r.Condition is not null),
        "Dialogue routes require 1–32 entries with an optional unconditional fallback last.");
      foreach (var route in routes) {
        Require(route.Target is not null && graph.Nodes.ContainsKey(route.Target), $"Unknown dialogue node '{route.Target}'.");
        if (route.Condition is { } condition) ValidateCondition(World, condition);
      }
    }
  }

  private static void DialogueId(string id) {
    Id(id);
    Require(id.Length <= 64, "Dialogue IDs are limited to 64 characters.");
  }

  private static void Label(string text, int limit) => Require(!string.IsNullOrWhiteSpace(text) &&
    text.Length <= limit && !text.Any(char.IsControl), $"Dialogue label must contain 1–{limit} characters.");
}
