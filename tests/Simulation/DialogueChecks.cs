using System.Numerics;
using System.Text.Json.Nodes;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class DialogueChecks {
  public static readonly (string, Action)[] All = [
    ("dialogue movement-only Tiled placements, optional HUD, modal freeze and held edges", Walk),
    ("dialogue combat interaction arbitration, gate, auto latch, repeat and room/death continuity", Connected),
    ("dialogue atomic cost, capacity, history and reserve recruitment", Rewards),
    ("dialogue schema 2 disk restore preserves gate and one-shot reward; rejects invalid narrative", Disk),
    ("dialogue candidate ordering and choice conditions rechecked at commit", Recheck),
    ("dialogue validates disabled data, assets, graph bounds and controlled cycles", Validation)
  ];
  private static string Root => Path.Combine(AppContext.BaseDirectory, "content");

  private static void Connected() {
    var (_, run) = Open("dialogue");
    Require(run.Scene.Combat is not null && run.World is not null, "Expected a world/combat run.");
    Move(run, 310);
    Require(run.DialogueCandidate is not null && run.ManualPoint is not null, "Expected competing markers.");
    Step(run, Actions.Context);
    Require(run.PendingManualSave is not null && run.Dialogue is null, "Manual save must take precedence.");
    run.ClearManualSave();
    Move(run, 1730);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-hub", "Unapproved dispatch gate opened.");
    Move(run, 239);
    OpenDesk(run);
    Choose(run, "approve");
    Finish(run);
    Move(run, 1730);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-path", "World exit did not read the dialogue flag.");
    Step(run);
    Move(run, 390);
    Require(run.Dialogue?.Conversation == "sensor", "Imported automatic trigger did not open.");
    Finish(run);
    Step(run);
    Require(run.Dialogue is null, "Auto latch reopened while still inside.");
    Move(run, 600);
    Move(run, 390);
    Require(run.Dialogue?.Conversation == "sensor", "Auto trigger failed to rearm on leave.");
    Finish(run);
    Require(run.World!.Counters.Contains("wind-readings=2"), "Repeatable node grant did not run twice.");
    Move(run, 675);
    Step(run, Actions.Interact);
    Require(run.Dialogue?.Node == "return" && run.Narrative?.NpcVisitCount("mara") == 2,
      "Same NPC across rooms did not share history.");
    Finish(run);
    Move(run, 110);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-hub" && run.Narrative!.VisitCount("dispatch") == 1, "Travel lost history.");

    Move(run, 240, 2400);
    Require(run.Narrative!.VisitCount("dispatch") == 1, "Death lost dialogue history.");
    Move(run, 2250);
    Step(run, Actions.Interact);
    Require(run.World!.StageId == "vault", "Could not enter the fresh-attempt stage.");
    var beforeRetry = run.Scene;
    Step(run, Actions.WorldRetry);
    Require(run.Scene != beforeRetry && run.Narrative!.VisitCount("dispatch") == 1,
      "Fresh stage replay lost dialogue history.");
    Step(run, Actions.Reset);
    Require(run.Narrative!.VisitCount("dispatch") == 0 && !run.World!.Flags.Contains("dispatch-approved"), "F2 did not clear history.");
  }

  private static void Disk() {
    var (content, run) = Open("dialogue");
    Move(run, 239);
    OpenDesk(run);
    Choose(run, "approve");
    Finish(run);
    OpenDesk(run, "cleared-return");
    Choose(run, "supplies");
    Finish(run);
    Move(run, 345);
    Step(run, Actions.Interact);
    var state = run.CaptureAdventure(run.PendingManualSave!);
    var temp = Directory.CreateTempSubdirectory("kplat-dialogue-save-");
    try {
      var store = new SaveStore(temp.FullName, Root, "dialogue", "dialogue-test");
      store.Write(1, new(SaveStore.AdventureSchema, "dialogue", "dialogue-test", DateTimeOffset.UtcNow, "Station", null, state), false);
      string slot = Path.Combine(temp.FullName, "dialogue", "slot-1.json");
      byte[] before = File.ReadAllBytes(slot);
      var read = new SaveStore(temp.FullName, Root, "dialogue", "dialogue-test").Read(1).Adventure!;
      var loaded = SandboxSession.RestoreAdventure(content, "both", read);
      Require(loaded.Dialogue is null && loaded.Narrative?.VisitCount("dispatch") == 2 &&
        loaded.World!.Flags.Contains("dispatch-approved") && loaded.Character!.Rpg!.Run.Currency == 5,
        "Restore lost or replayed dialogue state.");
      Move(loaded, 239);
      OpenDesk(loaded, "cleared-return");
      Choose(loaded, "supplies");
      Finish(loaded);
      Require(loaded.Character!.Rpg!.Run.Currency == 5, "Claim repeated after restore.");
      Move(loaded, 1730);
      Step(loaded, Actions.Interact);
      Require(loaded.Scene.Definition.Id == "rpg-path", "Restored gate flag was ignored.");
      Reject(() => SandboxSession.RestoreAdventure(content, "both", read with {
        Narrative = read.Narrative! with { Choices = ["dispatch/desk/unknown"] }
      }));
      Require(before.SequenceEqual(File.ReadAllBytes(slot)) && run.Narrative?.VisitCount("dispatch") == 2,
        "Failed restore mutated the slot or current run.");
    } finally {
      temp.Delete(true);
    }
  }

  private static void Recheck() {
    var (_, run) = Open("dialogue");
    Move(run, 239);
    var actor = run.Actor;
    var area = actor.Collider;
    DialoguePlacement[] markers = [
      new("out-of-range", new Box(900, 700, 20, 50), Priority: 10),
      new("wrong-facing", area, Priority: 9, RequireFacing: -actor.Facing),
      new("lower", area, Priority: 2),
      new("z-tie", area, Priority: 3),
      new("a-tie", area, Priority: 3)
    ];
    Require(NarrativeRun.Candidate(markers, actor, "interact")?.Id == "a-tie" &&
      NarrativeRun.Candidate(markers, actor, "overlap") is null, "Candidate priority, facing, range or ID order failed.");
    int combatTicks = run.Scene.Combat!.TickIndex;
    long worldTicks = run.World!.Ticks;
    OpenDesk(run);
    Require(run.Scene.Combat.TickIndex == combatTicks && run.World.Ticks == worldTicks, "Dialogue ticked combat or world clocks.");
    var unlocked = new ProgressionGrant(Flags: new Dictionary<string, bool> { ["archive-opened"] = true });
    run.World.Grant("test-authorize", unlocked, actor);
    Require(run.DialogueOptions.Any(o => o.Choice.Id == "archive" && o.Enabled), "Choice did not evaluate live flags.");
    run.World.Grant("test-revoke", unlocked with {
      Flags = new Dictionary<string, bool> { ["archive-opened"] = false }
    }, actor);
    run.Dialogue!.Advance("archive", run.World, run.Scene, actor, run.Party);
    Require(run.Dialogue.Denial is not null && run.Dialogue.Node == "desk" &&
      run.Narrative!.ChoiceCount == 0, "Stale UI choice bypassed commit recheck.");
  }

  private static void Rewards() {
    var (_, run) = Open("dialogue");
    Move(run, 535);
    Step(run, Actions.Interact);
    Choose(run, "recruit");
    Require(run.Dialogue?.Denial?.Contains("Insufficient") == true && run.Narrative?.ChoiceCount == 0 &&
      run.Party?.Members.Single(m => m.Id == "rivet").Recruited == false, "Cost denial was not atomic.");
    Step(run, Actions.Grab);
    foreach (int x in new[] { 835, 935, 1035, 1135 }) Move(run, x);
    Move(run, 239);
    OpenDesk(run);
    var member = run.Character!.Rpg!;
    Require(member.Inventory.UsedSlots == 4 && run.DialogueOptions.Any(o => o.Choice.Id == "ion" && !o.Enabled) &&
      run.DialogueOptions.All(o => o.Choice.Id != "archive"), "Expected full inventory and visible/hidden locks.");
    int xp = member.Experience;
    int money = member.Run.Currency;
    Choose(run, "supplies");
    Require(run.Dialogue?.Denial?.Contains("full") == true && member.Experience == xp && member.Run.Currency == money &&
      run.Narrative?.ChoiceCount == 0 && run.World!.Claims.All(c => !c.StartsWith("dialogue:", StringComparison.Ordinal)),
      "Full inventory incorrectly committed a partial grant.");
    Step(run, Actions.Context);
    var (_, fresh) = Open("dialogue");
    Move(fresh, 239);
    OpenDesk(fresh);
    Choose(fresh, "supplies");
    Finish(fresh);
    Move(fresh, 535);
    Step(fresh, Actions.Interact);
    Choose(fresh, "recruit");
    Finish(fresh);
    Require(fresh.Character!.Rpg!.Run.Currency == 2 && fresh.Party!.Members.Single(m => m.Id == "rivet").Recruited,
      "Checked recruitment did not apply once.");
    Step(fresh, Actions.NextMember);
    Require(fresh.Party!.Active.Id == "rivet" && fresh.Narrative?.VisitCount("dispatch") == 1, "Switch lost shared history.");
    Move(fresh, 535);
    Step(fresh, Actions.Interact);
    Require(fresh.Dialogue?.Node == "return", "Choice history did not route repeat recruitment.");
  }

  private static void Walk() {
    var (content, run) = Open("dialogue-walk");
    Require(run.World is null && run.Party is null && run.Scene.Combat is null && run.Character is null,
      "Movement-only demo acquired an unrelated subsystem.");
    Require(!run.Rules.ShowHud && run.DialoguePrompt is not null, "Explicit prompt override was lost.");
    Step(run, Actions.Interact);
    Require(run.Dialogue?.Node == "first", "Imported NPC did not open.");
    var feet = run.Actor.Feet;
    double seconds = run.ActiveSeconds;
    run.Advance(.2, Actions.Right | Actions.Primary, Actions.None, true);
    Require(feet == run.Actor.Feet && seconds == run.ActiveSeconds, "Dialogue advanced gameplay.");
    Step(run, Actions.Jump);
    Step(run, Actions.Jump);
    Choose(run, "light");
    Require(run.Dialogue is null && run.Narrative!.CaptureSave().Flags.Contains("lamp") &&
      run.VisibleDialogue.Any(p => p.Id == "mara-lookout"), "Standalone flag did not change placement visibility.");
    Move(run, 470);
    run.Advance(FixedStep.Seconds, Actions.Interact, Actions.None, true);
    Require(run.Dialogue?.Conversation == "notice", "Imported inspectable did not open.");
    run.Advance(FixedStep.Seconds, Actions.Jump | Actions.Interact, Actions.None, true);
    run.Advance(.1, Actions.Jump | Actions.Interact, Actions.None, true);
    Require(run.Dialogue is null && run.Actor.Grounded, "Held edge leaked on close.");
    Require(new SandboxSession(content).Narrative?.VisitCount("dispatch") == 0, "Narrative leaked across sessions.");
    Require(Open("movement").Session.Narrative is null, "Legacy game created narrative state.");
  }

  private static void Validation() {
    var temp = Directory.CreateTempSubdirectory("kplat-dialogue-content-");
    try {
      foreach (string path in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)) {
        string target = Path.Combine(temp.FullName, Path.GetRelativePath(Root, path));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
      }
      string manifest = Path.Combine(temp.FullName, "games", "dialogue-walk", "manifest.json");
      string catalog = Path.Combine(temp.FullName, "dialogue", "walk.json");
      string original = File.ReadAllText(catalog);
      JsonNode Definition() => JsonNode.Parse(original)!;
      void Write(JsonNode data) => File.WriteAllText(catalog, data.ToJsonString());
      SandboxContent Load() => new(manifest, temp.FullName);
      var graph = Definition();
      graph["enabled"] = false;
      Write(graph);
      var run = new SandboxSession(Load());
      Step(run, Actions.Interact);
      Require(run.Dialogue is null && !run.VisibleDialogue.Any(), "Explicit false ignored.");
      graph["conversations"]!["dispatch"]!["entry"]![0]!["target"] = "unknown";
      Write(graph);
      Reject(() => Load());
      graph = Definition();
      graph["portraits"]!["mara"] = "art/rivet.png/missing.png";
      Write(graph);
      Reject(() => Load());
      graph = Definition();
      graph["conversations"]!["dispatch"]!["nodes"]!["answer"]!["text"] = new string('x', 4097);
      Write(graph);
      Reject(() => Load());
      graph = Definition();
      graph["conversations"]!["dispatch"]!["nodes"]!["switch"]!["choices"]![0]!["target"] = "answer";
      Write(graph);
      Require(Load().Dialogue is not null, "Player-driven cycle was rejected.");
      string map = Path.Combine(temp.FullName, "tiled", "maps", "dialogue-walk.tmj");
      File.WriteAllText(map, File.ReadAllText(map).Replace("\"value\": \"mara\"", "\"value\": \"missing-npc\""));
      Reject(() => Load());
    } finally {
      temp.Delete(true);
    }
  }

  private static void Choose(SandboxSession run, string id) {
    var options = run.DialogueOptions;
    int index = Array.FindIndex(options.ToArray(), o => o.Choice.Id == id);
    Require(index >= 0, $"Missing choice {id}.");
    while (run.DialogueSelection < index) Step(run, Actions.Down);
    while (run.DialogueSelection > index) Step(run, Actions.Up);
    Step(run, Actions.Jump);
  }

  private static void Finish(SandboxSession run) {
    Require(run.Dialogue is not null, "Expected dialogue to finish.");
    for (int i = 0; i < 40 && run.Dialogue is not null; i++) Step(run, Actions.Jump);
    Require(run.Dialogue is null, "Conversation did not finish.");
  }

  private static void Move(SandboxSession run, float x, float y = 768) {
    run.Actor.Feet = new Vector2(x, y);
    run.Actor.Velocity = Vector2.Zero;
    Step(run);
  }

  private static (SandboxContent Content, SandboxSession Session) Open(string id) {
    var game = new GameLibrary(Root).Find(id);
    var content = new SandboxContent(game.ManifestPath, Root);
    return (content, new(content, game.Descriptor.SavePolicy));
  }

  private static void OpenDesk(SandboxSession run, string first = "hello") {
    Step(run, Actions.Interact);
    Require(run.Dialogue?.Node == first, $"Expected greeting '{first}', saw '{run.Dialogue?.Node}'.");
    for (int i = 0; i < 25 && run.Dialogue?.Node != "desk"; i++) Step(run, Actions.Jump);
    Require(run.Dialogue?.Node == "desk", "Never reached the dispatch choices.");
  }

  private static void Reject(Action operation) {
    try {
      operation();
    } catch (Exception error) when (error is InvalidDataException or IOException or InvalidOperationException) {
      return;
    }
    throw new Exception("Invalid dialogue data was accepted.");
  }

  private static void Require(bool valid, string detail) {
    if (!valid) throw new Exception(detail);
  }

  private static void Step(SandboxSession run, Actions action = Actions.None) => run.Advance(FixedStep.Seconds, Actions.None, action, true);
}
