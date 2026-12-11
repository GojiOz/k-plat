namespace KPlat.Engine;

public sealed class DialogueSession {
  private readonly NarrativeRun run;
  private readonly Conversation graph;
  public string Conversation { get; }
  public string EntryNode { get; }
  public string Node { get; private set; }
  public DialogueNode Line => graph.Nodes[Node];
  public bool CanCancel => graph.Cancel;
  public bool Ended { get; private set; }
  public string? Denial { get; private set; }

  internal DialogueSession(NarrativeRun run, string conversation, Conversation graph, string node) {
    this.run = run;
    this.graph = graph;
    Conversation = conversation;
    EntryNode = Node = node;
    run.VisitNode($"{Conversation}/{Node}");
  }

  public void Advance(string? choiceId, WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    if (Ended) return;
    string path = $"{Conversation}/{Node}";
    string? next;
    if (Line.Choices is { } choices) {
      var choice = choices.FirstOrDefault(c => c.Id == choiceId);
      if (choice is null) {
        if (Options(world, scene, actor, party).Any(option => option.Enabled)) return;
        Ended = true;
        return;
      }
      if (!run.Evaluate(world, choice.Condition, scene, actor, party)) {
        Denial = choice.Locked ?? "This choice is unavailable.";
        return;
      }
      path += $"/{choice.Id}";
      Denial = run.TryGrant($"dialogue:{path}", choice.Grant, choice.Repeat, world, scene, actor, party);
      if (Denial is not null) return;
      run.VisitChoice(path);
      next = choice.Target;
    } else {
      Denial = run.TryGrant($"dialogue:{path}", Line.Grant, Line.Repeat, world, scene, actor, party);
      if (Denial is not null) return;
      next = Line.Next?.FirstOrDefault(route => run.Evaluate(world, route.Condition, scene, actor, party))?.Target;
    }
    if (next is null) {
      Ended = true;
      return;
    }
    Node = next;
    run.VisitNode($"{Conversation}/{Node}");
  }

  public IEnumerable<(DialogueChoice Choice, bool Enabled)> Options(WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    foreach (var choice in Line.Choices ?? []) {
      bool enabled = run.Evaluate(world, choice.Condition, scene, actor, party);
      if (enabled || choice.Locked is not null) yield return (choice, enabled);
    }
  }
}
