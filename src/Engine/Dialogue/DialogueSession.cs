namespace KPlat.Engine;

public sealed class DialogueSession {
  private readonly NarrativeRun run;
  private readonly Conversation graph;
  public string Conversation { get; }
  public string EntryNode { get; }
  public string Node { get; private set; }
  public DialogueNode Line => graph.Nodes[Node];
  public bool CanCancel => graph.Cancel;
  public bool ConfirmedEnd { get; private set; }
  public bool Ended { get; private set; }
  public string? StartedEvent { get; private set; }
  public string? OpenedShop { get; private set; }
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
    Denial = null;
    string path = $"{Conversation}/{Node}";
    string? next;
    AdventureAction? action;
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
      action = choice.Action;
      Denial = Commit(action, path, choice.Grant, choice.Repeat, world, scene, actor, party);
      if (Denial is not null) return;
      run.VisitChoice(path);
      run.Quests?.Observe(run, world, scene, actor, party);
      next = choice.Target;
    } else {
      action = Line.Action;
      Denial = Commit(action, path, Line.Grant, Line.Repeat, world, scene, actor, party);
      if (Denial is not null) return;
      run.Quests?.Observe(run, world, scene, actor, party);
      next = Line.Next?.FirstOrDefault(route => run.Evaluate(world, route.Condition, scene, actor, party))?.Target;
    }
    if (action?.Kind == "startEvent") StartedEvent = action.Id;
    if (action?.Kind == "openShop") OpenedShop = action.Id;
    if (next is null) {
      ConfirmedEnd = Ended = true;
      return;
    }
    Node = next;
    run.VisitNode($"{Conversation}/{Node}");
  }

  private string? Commit(AdventureAction? action, string path, ProgressionGrant? grant, bool repeat,
    WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    if (run.ActionDenial(action, world, scene, actor, party) is { } denial) return denial;
    return action is { Kind: "acceptQuest" or "turnInQuest" }
      ? run.Quests!.Apply(action, run, world, scene, actor, party)
      : run.TryGrant($"dialogue:{path}", grant, repeat, world, scene, actor, party);
  }

  public IEnumerable<(DialogueChoice Choice, bool Enabled)> Options(WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    foreach (var choice in Line.Choices ?? []) {
      bool enabled = run.Evaluate(world, choice.Condition, scene, actor, party) &&
        run.ActionDenial(choice.Action, world, scene, actor, party) is null;
      if (enabled || choice.Locked is not null) yield return (choice, enabled);
    }
  }
}
