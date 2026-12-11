using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  private readonly HashSet<string> overlapDialogue = new(StringComparer.Ordinal);
  private SceneInstance? dialogueRoom;
  private DialoguePlacement? activeDialoguePlacement;
  private DialoguePlacement? deniedDialoguePlacement;
  public NarrativeRun? Narrative { get; private set; }
  public DialogueSession? Dialogue { get; private set; }
  public bool CanCancelDialogue => Dialogue?.CanCancel == true && (Event?.CanCancel ?? true);
  public string? DialogueStatus { get; private set; }
  public string? DialogueFeedback => !Paused && content.DialoguePrompt(sceneId) && dialogueRoom == Scene &&
    deniedDialoguePlacement is { } denied && NarrativeRun.InRange(denied, Controller, false) ? DialogueStatus : null;
  public int DialoguePage { get; private set; }
  public int DialogueSelection { get; private set; }
  public IReadOnlyList<(DialogueChoice Choice, bool Enabled)> DialogueOptions =>
    Dialogue?.Options(World, Scene, Actor, Party).ToArray() ?? [];
  public IEnumerable<DialoguePlacement> VisibleDialogue => !content.DialogueEnabled(sceneId) ? [] :
    (Scene.Definition.Markers?.Dialogue ?? []).Where(p =>
      Narrative!.Evaluate(World, content.DialogueCondition(p.Condition), Scene, Actor, Party));
  public DialoguePlacement? DialogueCandidate => NarrativeRun.Candidate(
    VisibleDialogue.Where(p => DialogueGraph(p) is not null), Controller, "interact");
  public string? DialoguePrompt => content.DialoguePrompt(sceneId) && ManualPoint is null && Event is null && !Paused &&
    DialogueCandidate is { } marker ? marker.Prompt ??
      (DialogueIdentity(marker) is { } npc ? $"Talk to {npc.Name}" : "Inspect") : null;
  public string DialogueDebug => $"{sceneId}/{activeDialoguePlacement?.Id ?? DialogueCandidate?.Id ?? "-"}  " +
    $"{Dialogue?.Conversation ?? "-"} / {Dialogue?.Node ?? "-"}  entry {Dialogue?.EntryNode ?? "-"}  modal {Dialogue is not null}  " +
    $"visits {Narrative?.VisitCount(Dialogue?.Conversation ?? "") ?? 0}  " +
    $"seen {Narrative?.SeenCount ?? 0}  choices {Narrative?.ChoiceCount ?? 0}  " +
    $"claims {(World?.Claims.Count(id => id.StartsWith("dialogue:", StringComparison.Ordinal)) ?? Narrative?.ClaimCount ?? 0)}  " +
    $"option {DialogueOptions.ElementAtOrDefault(DialogueSelection).Choice?.Id ?? "-"}  {DialogueStatus}";

  private bool AdvanceDialogue(Actions command) {
    if (Dialogue is not { } dialogue) return false;
    var input = gameplay.Consume().Pressed;
    if ((command & Actions.Pause) != 0 || (input & (Actions.Grab | Actions.Context)) != 0) {
      if (CanCancelDialogue) CloseDialogue();
      else DialogueStatus = "Finish this conversation to return.";
      return true;
    }
    var options = DialogueOptions;
    bool lastPage = DialoguePage + 1 >= DialogueView.PageCount(dialogue.Line.Text);
    if (lastPage)
      DialogueSelection = Math.Clamp(DialogueSelection + Step(input, Actions.Down, Actions.Up), 0, Math.Max(0, options.Count - 1));
    if ((input & (Actions.Jump | Actions.Interact)) == 0) return true;
    if (!lastPage) {
      DialoguePage++;
      return true;
    }
    string? choice = options.Count == 0 ? null : options[DialogueSelection].Choice.Id;
    if (options.Count > 0 && options.All(option => !option.Enabled)) choice = null;
    dialogue.Advance(choice, World, Scene, Actor, Party);
    DialogueStatus = dialogue.Denial;
    if (dialogue.Denial is not null) return true;
    Scene.Combat?.RefreshRpg();
    if (Scene.Combat is null && Character is { } run)
      travel.ClampDormantHp(content.CharacterTarget(sceneId, run.Form)?.EffectiveHp(run));
    Rules = Effective();
    if (dialogue.Ended) CloseDialogue();
    if (dialogue.StartedEvent is { } sequence) StartEvent(sequence, null);
    if (dialogue.OpenedShop is { } shop) StartShop(shop);
    else if (!dialogue.Ended) DialogueSelection = DialoguePage = 0;
    return true;
  }

  private void CloseDialogue() {
    if (Dialogue is null) return;
    Event?.Resume(Dialogue.ConfirmedEnd ? null : Dialogue.Ended
      ? "The conversation ended without a committed choice." : "The conversation was cancelled.");
    Dialogue = null;
    activeDialoguePlacement = null;
    DialogueStatus = null;
    SuppressModalInput();
  }

  private string? DialogueGraph(DialoguePlacement placement) => placement.Conversation ?? DialogueIdentity(placement)?.Conversation;

  public DialogueNpc? DialogueIdentity(DialoguePlacement placement) =>
    content.Dialogue?.Npcs?.GetValueOrDefault(placement.Npc ?? "");

  public string DialoguePath(string file) => content.DialogueArt(file);

  public (string Name, string? Portrait, bool Right) DialogueSpeaker() {
    var line = Dialogue!.Line;
    var npc = DialogueIdentity(activeDialoguePlacement!);
    string name = line.Name ?? (line.Speaker switch {
      "npc" => npc?.Name ?? "",
      "protagonist" => Identity?.Name ?? "Traveler",
      _ => ""
    });
    string? portraitId = line.Portrait ?? (line.Speaker == "npc" ? npc?.Portrait : null);
    string? file = content.Dialogue?.Portraits?.GetValueOrDefault(portraitId ?? "");
    string? portrait = portraitId == "none" ? null : file is not null ? DialoguePath(file) :
      line.Speaker == "protagonist" && Identity?.Portrait is { } hero ? Path.Combine(content.ArtPath, hero + ".png") : null;
    return (name, portrait, (line.Side ?? (line.Speaker == "protagonist" ? "right" : "left")) == "right");
  }

  private void ResetDialogue() {
    ClearEvent();
    eventRoom = null;
    eventArrival = null;
    overlapEvents.Clear();
    CloseDialogue();
    OpenShop = null;
    JournalOpen = false;
    var quests = content.Quests is { Available: true } questCatalog ? new QuestRun(questCatalog) : null;
    var shops = content.Shops is { Available: true } shopCatalog ? new ShopRun(shopCatalog) : null;
    var catalog = content.Dialogue;
    var events = content.Events is { Available: true } ? new EventState() : null;
    if (catalog is null && (quests is not null || shops is not null || events is not null))
      catalog = new(new Dictionary<string, Conversation>(), Flags: content.Quests?.Flags ?? content.Events?.Flags, Counters: content.Quests?.Counters ?? content.Events?.Counters);
    Narrative = catalog is null ? null : new(catalog, content.World, quests, shops, events) { EventDenial = EventStartDenial };
    dialogueRoom = null;
    deniedDialoguePlacement = null;
    overlapDialogue.Clear();
    DialogueStatus = null;
  }

  private bool TryDialogue(bool manualSaveFree, ref (Actions Held, Actions Pressed, Actions Released) input) {
    if (!content.DialogueEnabled(sceneId)) return false;
    var markers = Scene.Definition.Markers?.Dialogue ?? [];
    var inside = markers.Where(p => p.Activation == "overlap" && NarrativeRun.InRange(p, Controller, false))
      .Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
    if (dialogueRoom != Scene) {
      dialogueRoom = Scene;
      deniedDialoguePlacement = null;
      overlapDialogue.Clear();
      overlapDialogue.UnionWith(inside);
    }
    overlapDialogue.IntersectWith(inside);
    if (!manualSaveFree) return false;
    var interact = input.Pressed & (Actions.Interact | Actions.Context);
    var placement = interact != 0 ? DialogueCandidate : null;
    placement ??= NarrativeRun.Candidate(VisibleDialogue.Where(p => !overlapDialogue.Contains(p.Id)), Controller, "overlap");
    if (placement is null) return false;
    if (placement.Activation == "overlap") overlapDialogue.Add(placement.Id);
    else input.Pressed &= ~interact;
    DialogueStatus = Scene.Combat is { Freeze: > 0 } or { GameOver: true } or { RespawnPending: true } or { Player.Hp: <= 0 } ||
      movementRespawnPending || Actor.Beyond(Scene.Definition.Bounds) ? "Wait until you have recovered." :
      Scene.Vehicles?.Occupied is not null || Scene.Physical?.Carried is not null || Scene.Physical?.Grip is not null ||
        Actor.GravitySign < 0 || Actor.Locomotion?.Mode is not (null or "normal") || Character?.PendingReturn == true
        ? "Finish traversal or release your attachment before talking." : null;
    deniedDialoguePlacement = placement;
    if (DialogueStatus is not null) return false;
    Dialogue = Narrative!.Start(DialogueGraph(placement)!, World, Scene, Actor, Party, placement.Npc);
    if (Dialogue is null) {
      DialogueStatus = "No conversation is available here.";
      return false;
    }
    deniedDialoguePlacement = null;
    activeDialoguePlacement = placement;
    DialogueSelection = DialoguePage = 0;
    CancelInput();
    gameplay.SuppressHeld();
    commands.SuppressHeld();
    return true;
  }
}
