using System.Numerics;
using System.Text.Json.Nodes;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class EventChecks {
  public static readonly (string, Action)[] All = [
    ("event runner fixed waits, branches, suspension and transition budget", Runner),
    ("event reposition rejects a swept obstruction without moving the body", Reposition),
    ("movement-only event lifecycle, once placement, overlap latch, interrupted grant, save and reset", Movement),
    ("imported Copperline events arbitrate input, freeze gameplay, branch on denial and roundtrip claims", Copperline),
    ("checkpoint notification fires once after the actual activation and autosave", Checkpoint),
    ("vault reveal, named arrival and restore preserve defeated boss provenance", Vault),
    ("event content validates disabled definitions, fields, routes, markers and local references", Validation)
  ];

  private static string Root => Path.Combine(AppContext.BaseDirectory, "content");
  private const string Catalog = """
    {
      "counters": ["checks"],
      "sequences": {
        "test": {
          "cancel": true,
          "steps": [
            { "id": "reward", "action": "grant", "grant": { "add": { "checks": 1 } } },
            { "id": "caption", "action": "caption", "text": "Movement fixture", "ticks": 5 },
            { "id": "move", "action": "reposition", "point": { "x": 205, "y": 1536 }, "failure": "blocked" },
            { "id": "done", "action": "end" },
            { "id": "blocked", "action": "caption", "text": "Blocked mark", "ticks": 3 },
            { "id": "recovered", "action": "end" }
          ]
        }
      }
    }
    """;

  private static void Checkpoint() => Fixture((root, _, _) => {
    string map = Path.Combine(root, "tiled", "maps", "rpg-field.tmj");
    var data = JsonNode.Parse(File.ReadAllText(map))!;
    var layer = data["layers"]!.AsArray().Single(row => row!["type"]!.GetValue<string>() == "objectgroup");
    var marker = JsonNode.Parse("""
      {
        "name": "test-checkpoint", "type": "EventTrigger", "x": 510, "y": 616, "width": 72, "height": 152,
        "properties": [
          { "name": "id", "type": "string", "value": "test-checkpoint" },
          { "name": "sequence", "type": "string", "value": "checkpoint" },
          { "name": "activation", "type": "string", "value": "checkpoint" },
          { "name": "event", "type": "string", "value": "training-checkpoint" },
          { "name": "repeat", "type": "string", "value": "always" }
        ]
      }
      """)!;
    marker["id"] = data["nextobjectid"]!.GetValue<int>();
    data["nextobjectid"] = data["nextobjectid"]!.GetValue<int>() + 1;
    layer!["objects"]!.AsArray().Add(marker);
    File.WriteAllText(map, data.ToJsonString());
    string catalog = Path.Combine(root, "events", "copperline.json");
    var story = JsonNode.Parse(File.ReadAllText(catalog))!;
    story["sequences"]!["checkpoint"] = JsonNode.Parse("""
      { "steps": [{ "id": "wait", "action": "wait", "ticks": 5 }, { "id": "done", "action": "end" }] }
      """);
    File.WriteAllText(catalog, story.ToJsonString());
    var content = new SandboxContent(Path.Combine(root, "copperline-errand-game.json"), root);
    var run = new SandboxSession(content, "both");
    Require(run.Quests!.Apply(new("acceptQuest", "wind-survey"), run.Narrative!, run.World, run.Scene, run.Actor, run.Party)
      is null, "Could not prepare survey clearance.");
    Move(run, 1730);
    Step(run, Actions.Interact);
    Move(run, 2280);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-field", "Could not enter the field.");
    var calls = new List<string>();
    run.Autosave = point => {
      Require(run.Event is null && !run.EventHistory!.Completed("checkpoint"), "Checkpoint autosave ran mid-event.");
      calls.Add(point.Id);
      run.CaptureAdventure(point);
    };
    Move(run, 545);
    Require(run.Event?.Id == "checkpoint" && calls.SequenceEqual(["training-checkpoint-autosave"]),
      "Checkpoint did not dispatch once after the authored autosave.");
    Until(run, () => run.Event is null);
    for (int i = 0; i < 15; i++) Step(run);
    Require(run.Event is null && run.EventHistory!.Completed("checkpoint") && calls.Count == 1,
      "Continuous checkpoint contact replayed the event.");
  });

  private static void Copperline() {
    var content = new SandboxContent(Path.Combine(Root, "copperline-errand-game.json"), Root);
    var run = new SandboxSession(content, "both");
    Move(run, 345);
    Step(run, Actions.Interact);
    Require(run.PendingManualSave is { Id: "station-post" } && run.Event is null, "Save interaction was stolen.");
    run.ClearManualSave();
    Move(run, 1435);
    Step(run, Actions.Interact);
    Until(run, () => run.Event is null);
    Require(run.Scene.Definition.Id == "rpg-hub" && run.EventStatus?.Contains("signal test") == true &&
      !run.EventHistory!.Completed("signal-transfer"), "Denied travel changed the room or marked completion.");
    Move(run, 420);
    Step(run, Actions.Interact);
    Require(run.Dialogue?.Conversation == "board" && run.Event is null, "Event started before confirmation.");
    Step(run, Actions.Jump);
    Require(run.Dialogue is null && run.Event?.Id == "signal-test", "Board did not hand off a committed choice.");
    var ticks = run.World!.Ticks;
    int combatTicks = run.Scene.Combat!.TickIndex;
    int environmentTicks = run.Scene.Environment!.TickIndex;
    var feet = run.Actor.Feet;
    var viewport = run.Viewport;
    var camera = run.Camera.Center;
    Until(run, () => run.Dialogue is not null, Actions.Right | Actions.Jump | Actions.Primary);
    Require(run.Event?.Suspended == true && run.Dialogue?.Conversation == "signal-brief" &&
      run.RenderCamera.Center != camera && run.Camera.Center == camera && run.Viewport == viewport,
      "Pan changed the gameplay viewport or failed to suspend for dialogue.");
    var mara = run.VisibleDialogue.Single(p => p.Id == "mara-signal");
    Require(run.EventNpc(mara).Feet?.X == 925, "NPC temporary placement was not applied.");
    run.Advance(.2, Actions.Jump, Actions.None, true);
    Require(run.Dialogue is not null && run.World.Ticks == ticks && run.Actor.Feet == feet &&
      run.Scene.Combat.TickIndex == combatTicks && run.Scene.Environment.TickIndex == environmentTicks,
      "Held confirm escaped suppression or an active gameplay clock advanced.");
    Reject(() => run.CaptureAdventure(run.SavePoints.First()));
    Step(run, Actions.Grab);
    Require(run.Dialogue is null, "Event dialogue did not cancel.");
    Step(run);
    Require(run.Event is null && run.RenderCamera == run.Camera && run.EventNpc(mara).Feet == mara.Feet &&
      !run.EventHistory!.Completed("signal-test"), "Cancelled dialogue leaked transient event state.");

    Move(run, 675);
    Step(run, Actions.Context);
    Require(run.Event?.Placement == "rpg-hub/signal-test-panel", "Imported rectangle did not start the event.");
    Until(run, () => run.Dialogue is not null);
    Step(run, Actions.Jump);
    Until(run, () => run.EventCaption is not null);
    Require(run.EventCaption!.Contains("free calibration") && !run.World.Flags.Contains("signal-paid") &&
      run.Character!.Rpg!.Run.Currency == 0, "Denied event charge partially committed.");
    Until(run, () => run.Event is null);
    Require(run.EventHistory!.Completed("signal-test") && run.World.Flags.Contains("signal-cleared") &&
      run.Character!.Rpg!.Run.Currency == 2 && run.World.Claimed("event:signal-test/record") &&
      run.QuestStatus("signal-report") == "ready",
      "Event did not commit completion, flag and reward.");
    Move(run, 345);
    Step(run, Actions.Interact);
    var save = run.CaptureAdventure(run.PendingManualSave!);
    var loaded = Roundtrip(content, "copperline-errand", "both", save);
    Require(loaded.Event is null && loaded.EventHistory!.Completed("signal-test") &&
      loaded.Character!.Rpg!.Run.Currency == 2 && loaded.QuestStatus("signal-report") == "ready",
      "Restore dropped event or quest state or replayed the reward.");
    Reject(() => SandboxSession.RestoreAdventure(content, "both", save with {
      Events = save.Events! with { Claims = ["event:signal-test/brief"] }
    }));
    Move(loaded, 420);
    Step(loaded, Actions.Interact);
    Require(loaded.Dialogue?.Node == "passed", "Completed event did not change the board dialogue.");
    Step(loaded, Actions.Down);
    Step(loaded, Actions.Jump);
    Require(loaded.QuestStatus("signal-report") == "completed", "Board could not file the event objective.");
    Move(loaded, 675);
    Step(loaded, Actions.Context);
    Until(loaded, () => loaded.Dialogue is not null);
    Step(loaded, Actions.Jump);
    Until(loaded, () => loaded.Event is null);
    Require(loaded.Character!.Rpg!.Run.Currency == 2, "Repeat granted currency or charged the branch again.");
    Move(loaded, 1435);
    Step(loaded, Actions.Interact);
    Until(loaded, () => loaded.Event is null);
    Require(loaded.Scene.Definition.Id == "rpg-path", "Terminal event did not use named travel.");
    Require(new SandboxSession(content).EventHistory?.Completed("signal-test") == false, "Event leaked across sessions.");
  }

  private static void Fixture(Action<string, string, string> check) {
    var temp = Directory.CreateTempSubdirectory("kplat-events-");
    try {
      foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)) {
        string path = Path.Combine(temp.FullName, Path.GetRelativePath(Root, file));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(file, path);
      }
      string movement = Path.Combine(temp.FullName, "games", "movement");
      string manifest = Path.Combine(movement, "manifest.json");
      string catalog = Path.Combine(movement, "events.json");
      var data = JsonNode.Parse(File.ReadAllText(manifest))!;
      data.AsObject().Remove("combat");
      var profiles = data["profiles"]!.AsArray();
      for (int i = 0; i < profiles.Count; i++) {
        string file = profiles[i]!.GetValue<string>();
        var profile = JsonNode.Parse(File.ReadAllText(Path.Combine(movement, file)))!;
        profile.AsObject().Remove("actor");
        profiles[i] = Path.GetFileName(file);
        File.WriteAllText(Path.Combine(movement, Path.GetFileName(file)), profile.ToJsonString());
      }
      data["events"] = "events.json";
      File.WriteAllText(manifest, data.ToJsonString());
      File.WriteAllText(catalog, Catalog);
      string scene = Path.Combine(movement, "course.json");
      var patch = JsonNode.Parse(File.ReadAllText(scene))!;
      patch["events"] = JsonNode.Parse("""
        [
          { "id": "overlap", "sequence": "test", "activation": "overlap",
            "area": { "x": 104, "y": 1350, "width": 130, "height": 186 } },
          { "id": "interact", "sequence": "test", "priority": 1,
            "area": { "x": 640, "y": 1350, "width": 100, "height": 186 } },
          { "id": "lower", "sequence": "test", "priority": -1,
            "area": { "x": 640, "y": 1350, "width": 100, "height": 186 } }
        ]
        """);
      File.WriteAllText(scene, patch.ToJsonString());
      check(temp.FullName, manifest, catalog);
    } finally {
      temp.Delete(true);
    }
  }

  private static void Move(SandboxSession run, float x, float y = 768) {
    run.Actor.Feet = new Vector2(x, y);
    run.Actor.Velocity = Vector2.Zero;
    Step(run);
  }

  private static void Movement() => Fixture((root, manifest, _) => {
    var content = new SandboxContent(manifest, root);
    var run = new SandboxSession(content, "savePoints");
    Move(run, 160, 1536);
    Require(run.Event is null && run.Scene.Combat is null && run.World is null && run.Character is null,
      "Starting inside overlap fired automatically or initialized unrelated systems.");
    Move(run, 275, 1536);
    Move(run, 160, 1536);
    Require(run.Event?.Placement == "course/overlap", "Leaving failed to arm overlap.");
    Step(run);
    int wait = run.Event!.Remaining;
    run.Advance(.25, Actions.None, Actions.None, false);
    run.Advance(.25, Actions.None, Actions.None, false);
    run.Advance(.25, Actions.None, Actions.None, true);
    Require(run.Event.Remaining == wait, "Focus transition accumulated sequence ticks.");
    Step(run, Actions.Pause);
    Require(run.Event is null && run.EventHistory!.ClaimCount == 1 && !run.EventHistory.Completed("test"),
      "Cancel lost an earlier grant or marked the placement complete.");
    Step(run, Actions.Interact);
    Require(run.Event is null, "Cancelled overlap re-fired without leaving.");
    Move(run, 275, 1536);
    Move(run, 160, 1536);
    Until(run, () => run.Event is null);
    Require(run.Actor.Feet.X == 205, "Checked short reposition did not reach its mark.");
    var history = run.EventHistory!;
    Require(history.Completed("test") && history.Placed("course/overlap") &&
      run.Narrative!.CaptureSave().Counters["checks"] == 1, "Retry duplicated its durable grant.");
    Move(run, 690, 1536);
    Step(run, Actions.Interact);
    Require(run.Event?.Placement == "course/interact", "Event priority did not arbitrate placements.");
    Until(run, () => run.Event is null);
    Require(run.Actor.Feet.X == 690 && run.EventStatus?.Contains("blocked") == true,
      "Denied reposition changed the body or lost the reason.");
    Step(run, Actions.Interact);
    Require(run.Event?.Placement == "course/lower", "Placement-scoped completion suppressed a different trigger.");
    Until(run, () => run.Event is null);
    Move(run, 510, 1536);
    Step(run, Actions.Interact);
    var saved = run.CaptureAdventure(run.PendingManualSave!);
    var loaded = Roundtrip(content, "movement", "savePoints", saved);
    Require(loaded.Event is null && loaded.Narrative!.CaptureSave().Counters["checks"] == 1 &&
      loaded.EventHistory!.Placed("course/interact"), "Movement-only save lost event state.");
    Step(loaded, Actions.Reset);
    Require(loaded.EventHistory!.ClaimCount == 0 && !loaded.EventHistory.Completed("test"), "F2 retained event history.");
  });

  private static void Reject(Action action) {
    try {
      action();
    } catch (Exception error) when (error is InvalidDataException or InvalidOperationException) {
      return;
    }
    throw new Exception("Invalid event content or save was accepted.");
  }

  private static void Require(bool value, string message) {
    if (!value) throw new Exception(message);
  }

  private static void Reposition() {
    var room = new SceneInstance(new("motion", new(0, 0, 300, 140), [
      new("floor", new(0, 100, 300, 40)),
      new("wall", new(80, 60, 6, 40))
    ], new(32, 100)));
    var actor = room.Spawn(new Vector2(30, 32));
    Require(actor.Grounded && !room.TryReposition(actor, new(144, 100)) && actor.Feet == new Vector2(32, 100),
      "Reposition passed through a solid between two safe endpoints.");
    Require(room.TryReposition(actor, new(52, 100)) && actor.Grounded && actor.Feet == new Vector2(52, 100),
      "Clear reposition refused or lost static support.");
  }

  private static SandboxSession Roundtrip(SandboxContent content, string game, string policy, AdventureSave save) {
    var temp = Directory.CreateTempSubdirectory("kplat-event-save-");
    try {
      var store = new SaveStore(temp.FullName, Root, game, "fixture");
      store.Write(1, new(SaveStore.AdventureSchema, game, "fixture", DateTimeOffset.UtcNow, "Event", null, save), false);
      return SandboxSession.RestoreAdventure(content, policy, store.Read(1).Adventure!);
    } finally {
      temp.Delete(true);
    }
  }

  private static void Runner() {
    var runner = new EventRunner("test", new([
      new("wait", EventAction.Wait, Ticks: 3),
      new("dialogue", EventAction.Dialogue, Failure: "end"),
      new("must-not-run", EventAction.Grant),
      new("end", EventAction.End)
    ]), null);
    List<string> calls = [];
    List<float> progress = [];
    void Tick() => runner.Tick(step => {
      calls.Add(step.Id);
      return new(Suspend: step.Action == EventAction.Dialogue);
    }, (_, fraction) => progress.Add(fraction));
    Tick();
    for (int i = 0; i < 3; i++) Tick();
    Require(calls.SequenceEqual(["wait"]) && progress.Count == 3 && progress[^1] == 1,
      "Timed action did not hold deterministic ticks.");
    Tick();
    Tick();
    Require(runner.Suspended && calls.SequenceEqual(["wait", "dialogue"]), "Suspended step ran more than once.");
    runner.Resume("cancelled");
    Tick();
    Require(runner.Succeeded && runner.Denial == "cancelled" && calls[^1] == "end", "Failure branch did not resolve.");
    var bad = new EventRunner("loop", new([new("again", EventAction.Track, Next: "again")]), null);
    bad.Tick(_ => new(), (_, _) => {});
    Require(bad.Finished && !bad.Succeeded && bad.Denial?.Contains("budget") == true, "Automatic loop was unbounded.");
  }

  private static void Step(SandboxSession run, Actions tap = Actions.None) =>
    run.Advance(FixedStep.Seconds, Actions.None, tap, true);

  private static void Until(SandboxSession run, Func<bool> done, Actions held = Actions.None) {
    for (int i = 0; i < 540 && !done(); i++) run.Advance(FixedStep.Seconds, held, Actions.None, true);
    Require(done(), "Timed out waiting for event state.");
  }

  private static void Validation() => Fixture((root, manifest, catalog) => {
    var absent = new SandboxContent(Path.Combine(Root, "games", "movement", "manifest.json"), Root);
    Require(new SandboxSession(absent).EventHistory is null, "Legacy game created event state.");
    var disabled = JsonNode.Parse(Catalog)!;
    disabled["enabled"] = false;
    File.WriteAllText(catalog, disabled.ToJsonString());
    var session = new SandboxSession(new(manifest, root));
    Move(session, 690, 1536);
    Step(session, Actions.Interact);
    Require(session.Event is null, "Game activation false was ignored.");
    foreach (var (field, value) in new (string, JsonNode?)[] {
      ("ticks", JsonValue.Create(0)), ("ticks", JsonValue.Create("5")), ("target", JsonValue.Create("missing")),
      ("next", JsonValue.Create("caption")), ("next", JsonValue.Create("reward")), ("next", JsonValue.Create("missing")),
      ("unexpected", JsonValue.Create(true))
    }) {
      var graph = disabled.DeepClone();
      graph["sequences"]!["test"]!["steps"]![1]![field] = value;
      File.WriteAllText(catalog, graph.ToJsonString());
      Reject(() => _ = new SandboxContent(manifest, root));
    }
    File.WriteAllText(catalog, disabled.ToJsonString());
    var scene = Path.Combine(Path.GetDirectoryName(manifest)!, "course.json");
    var patch = JsonNode.Parse(File.ReadAllText(scene))!;
    patch["events"]![0]!["activation"] = "checkpoint";
    patch["events"]![0]!["event"] = "missing";
    File.WriteAllText(scene, patch.ToJsonString());
    Reject(() => _ = new SandboxContent(manifest, root));
  });

  private static void Vault() {
    var content = new SandboxContent(Path.Combine(Root, "copperline-errand-game.json"), Root);
    var run = new SandboxSession(content, "both");
    Move(run, 675);
    Step(run, Actions.Interact);
    Until(run, () => run.Dialogue is not null);
    Step(run, Actions.Jump);
    Until(run, () => run.Event is null);
    Move(run, 2240);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-vault", "Vault lift failed.");
    Move(run, 585);
    var combat = run.Scene.Combat!;
    var boss = combat.Spawns.Single(s => s.Definition.Id == "warden");
    int tick = combat.TickIndex;
    var viewport = run.Viewport;
    Step(run, Actions.Interact);
    Until(run, () => run.Dialogue is not null);
    Require(combat.TickIndex == tick + 1 && run.Viewport == viewport && run.RenderCamera != run.Camera &&
      combat.Spawns.Single(s => s.Definition.Id == "warden") == boss, "Reveal modified encounter lifetime or gameplay view.");
    Step(run, Actions.Jump);
    Until(run, () => run.Event is null);
    Require(run.EventHistory!.Completed("warden-reveal") && run.RenderCamera == run.Camera, "Reveal did not clean up.");
    Step(run, Actions.Interact);
    Require(run.Event is null, "Sequence-wide one-shot replayed.");

    // CombatChecks covers the normal damage path. Bypass vulnerability timing here.
    boss.Actor!.Hp = 0;
    Step(run);
    int experience = run.Character!.Rpg!.Experience;
    Require(boss.Defeated && experience == 55, "Existing boss defeat did not commit.");
    Step(run, Actions.WorldRetry);
    Require(run.Scene.Combat!.GoalOpen && run.Character!.Rpg!.Experience == experience,
      "A fresh stage replay duplicated or erased permanent defeat.");
    AdventureSave? autosave = null;
    run.Autosave = point => autosave = run.CaptureAdventure(point);
    Move(run, 2160);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-hub" && autosave?.Entry == "lift" && run.World!.Result?.Id == "seal",
      $"Stage outcome did not commit at the lift: {run.WorldError}");
    Require(run.Event is null, "Arrival event stole the results modal.");
    Step(run, Actions.Jump);
    Require(run.Event?.Id == "lift-return", "Named arrival did not dispatch after the results modal.");
    var restored = Roundtrip(content, "copperline-errand", "both", autosave!);
    Step(restored);
    Require(restored.Event is null && restored.EventHistory!.Completed("warden-reveal") &&
      !restored.EventHistory.Completed("lift-return"), "Restoring at a named entry replayed the arrival event.");
    Until(run, () => run.Event is null);
    Require(run.EventHistory!.Completed("lift-return") && run.Character!.Rpg!.Experience == experience + 15,
      "Arrival event changed the existing stage outcome reward.");
  }
}
