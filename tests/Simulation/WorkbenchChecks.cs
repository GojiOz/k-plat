using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class WorkbenchChecks {
  public static readonly (string, Action)[] All = [
    ("workbench discovers and browses installed games and starts isolated runs", Library),
    ("workbench named world room entry, compatibility and normal save isolation", Entry),
    ("workbench uses authored travel and dialogue and disables overlap autosaves", AuthoredInteractions),
    ("workbench fixed tick, time scaling, focus, input and tuning", Ticks),
    ("workbench spawn checks and fresh relationship cleanup", Spawning),
    ("workbench sprite source, anchor and inverse letterbox", Coordinates),
    ("workbench content refresh keeps prior usable data after a rejected candidate", Reload)
  ];

  private static string Root => Path.Combine(AppContext.BaseDirectory, "content");

  private static void AuthoredInteractions() {
    var library = new GameLibrary(Root);
    var gallery = new WorkbenchGame(library, "sandbox").Content;
    var traveler = SandboxSession.CreateWorkbench(gallery, new("tiled-gallery", "pump-dock"));
    for (int i = 0; i < 90 && traveler.ExitPrompt?.Id != "pump-door"; i++)
      traveler.AdvanceWorkbench(FixedStep.Seconds, Actions.Right, Actions.None, true);
    Require(traveler.ExitPrompt?.Id == "pump-door", "Could not reach the authored Gallery exit.");
    traveler.AdvanceWorkbench(FixedStep.Seconds, Actions.None, Actions.Interact, true);
    Require(traveler.SceneId == "tiled-pump" && traveler.WorldEntry == "start",
      traveler.ExitError ?? "Scratch travel did not use the authored named destination.");

    var errand = new WorkbenchGame(library, "copperline-errand").Content;
    var speaker = SandboxSession.CreateWorkbench(errand, new("rpg-hub", "default"));
    Require(speaker.DialogueCandidate is not null, "Could not find NPC from the authored entry.");
    speaker.AdvanceWorkbench(FixedStep.Seconds, Actions.None, Actions.Interact, true);
    Require(speaker.Dialogue is not null && !speaker.StepWorkbench(Actions.None, Actions.Jump) &&
      speaker.WorkbenchTicks == 0, "Dialogue changed while stepping the paused test.");

    var vault = SandboxSession.CreateWorkbench(errand, new("rpg-vault", "vault-resume"));
    var automatic = vault.Scene.Definition.Markers!.SavePoints!.Single(p => p.Trigger == "overlap");
    int callbacks = 0;
    vault.Autosave = _ => callbacks++;
    for (int i = 0; i < 100 && !vault.Actor.Collider.Overlaps(automatic.Area); i++)
      vault.AdvanceWorkbench(FixedStep.Seconds, Actions.Right, Actions.None, true);
    Require(vault.Actor.Collider.Overlaps(automatic.Area) && callbacks == 0 && !vault.SavePoints.Any(),
      "The scratch vault did not suppress a real autosave overlap.");
  }

  private static void Coordinates() {
    var asset = new WorkbenchArt("example", "Example", new(96, 128, 36, 120, 2), ["Idle", "Walk"]);
    Require(asset.Source(1, 192, 128) == new Box(96, 0, 96, 128), "Incorrect frame crop.");
    Require(asset.Anchor(true) == new Vector2(60, 120), "Mirroring did not transform the anchor.");
    Box fit = TrackingCamera.Letterbox(1000, 1000);
    Require(WorkbenchInspection.CanvasPoint(new(500, 50), fit) is null, "Selected outside the letterbox.");
    var center = WorkbenchInspection.CanvasPoint(new(500, 500), fit);
    Require(center == new Vector2(960, 540) &&
      WorkbenchInspection.WorldPoint(center.Value, new(100, 200, 960, 540)) == new Vector2(580, 470),
      "Wrong world point after letterbox and zoom inversion.");
  }

  private static void Entry() {
    var game = new WorkbenchGame(new GameLibrary(Root), "copperline-errand");
    var content = game.Content;
    var room = content.Definitions["rpg-field"];
    var entry = room.Markers!.DefaultEntry;
    var run = SandboxSession.CreateWorkbench(content, new(room.Id, entry));
    Require(run.Scene.Definition == room && run.WorldEntry == entry &&
      run.World!.Stage.Rooms.Contains(room.Id) && run.World.InAttempt, "Missing direct-entry stage context.");
    Require(run.WorkbenchWorldContext.Contains("bypasses"), "Missing bypass information.");
    Throws(() => SandboxSession.CreateWorkbench(content, new(room.Id, "missing-entry")));
    Throws(() => SandboxSession.CreateWorkbench(content, new(room.Id, entry, Form: "missing-form")));
    Require(run.Scene.Definition == room, "Invalid candidate changed current run.");
    var saveGame = new WorkbenchGame(new GameLibrary(Root), "movement");
    var postContent = saveGame.Content;
    var save = postContent.Definitions.Values.SelectMany(s => s.Markers?.SavePoints ?? []).First();
    var scratch = SandboxSession.CreateWorkbench(postContent, new(saveGame.DefaultStart().Scene, save.Entry));
    int writes = 0;
    scratch.Autosave = _ => writes++;
    scratch.StepWorkbench(Actions.None, Actions.Interact);
    Require(scratch.SavePolicy == "none" && scratch.ManualPoint is null &&
      scratch.PendingManualSave is null && writes == 0, "Scratch attempted a save.");
    var normal = new SandboxSession(postContent, "savePoints");
    Require(normal.SavePoints.Contains(save), "Ordinary save marker no longer appears.");
    try {
      scratch.CaptureMovement();
      throw new Exception("Scratch movement capture unexpectedly succeeded.");
    } catch (InvalidOperationException) { }
    Require(!normal.IsWorkbench && normal.SavePolicy == "savePoints" && normal.WorkbenchPatch is null,
      "Normal session inherited workbench state.");
  }

  private static void Library() {
    var library = new GameLibrary(Root);
    Require(library.Errors.Count == 0, string.Join("\n", library.Errors));
    foreach (var entry in library.Games) {
      var game = new WorkbenchGame(library, entry.Descriptor.Id);
      var records = WorkbenchCatalog.Read(game, Root);
      var art = WorkbenchArt.Read(game);
      Require(records.Length > 0 && art.Length > 0, $"Missing loaded browser data for {game.Id}.");
      var run = SandboxSession.CreateWorkbench(game.Content, game.DefaultStart());
      Require(run.IsWorkbench && run.SavePolicy == "none" && run.WorkbenchTicks == 0,
        $"Incorrect scratch start for {game.Id}.");
    }
  }

  private static void Reload() {
    string root = Path.Combine(Path.GetTempPath(), "kplat-workbench-" + Guid.NewGuid().ToString("N"));
    try {
      foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)) {
        string copy = Path.Combine(root, Path.GetRelativePath(Root, file));
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(file, copy);
      }
      string manifest = Path.Combine(root, "games", "movement", "manifest.json");
      var movement = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifest))!;
      string isolated = Path.Combine(root, "games", "movement", "workbench-profile.json");
      File.Copy(Path.GetFullPath(movement["profiles"]![0]!.GetValue<string>(), Path.GetDirectoryName(manifest)!), isolated);
      movement["profiles"]![0] = Path.GetFileName(isolated);
      File.WriteAllText(manifest, movement.ToJsonString());
      var before = new WorkbenchGame(new GameLibrary(root), "movement");
      var run = SandboxSession.CreateWorkbench(before.Content, before.DefaultStart());
      string path = Path.GetFullPath(before.Content.Manifest.Profiles[0], Path.GetDirectoryName(before.ManifestPath)!);
      string original = File.ReadAllText(path);
      var json = System.Text.Json.Nodes.JsonNode.Parse(original)!;
      json["name"] = "Workbench test replacement";
      File.WriteAllText(path, json.ToJsonString());
      var fresh = new WorkbenchGame(new GameLibrary(root), before.Id);
      Require(fresh.Content.Profiles[0].Name == "Workbench test replacement" &&
        before.Content.Profiles[0].Name != fresh.Content.Profiles[0].Name, "Edited profile was not loaded independently.");
      File.WriteAllText(path, "{");
      var invalid = new GameLibrary(root);
      Require(invalid.Errors.Count > 0 && invalid.Games.Any(g => g.Descriptor.Id == "arcade"),
        "Invalid edited content blocked unaffected games.");
      Throws(() => new WorkbenchGame(invalid, before.Id));
      Require(run.StepWorkbench(Actions.None, Actions.None), "Old run was not usable after rejection.");
      File.WriteAllText(path, original);
      var mapBefore = new WorkbenchGame(new GameLibrary(root), "sandbox").Content.MapVisuals["tiled-gallery"];
      var tmj = Path.Combine(root, mapBefore.Source);
      string authoredMap = File.ReadAllText(tmj);
      var mapData = System.Text.Json.Nodes.JsonNode.Parse(authoredMap)!;
      var layer = mapData["layers"]!.AsArray().First(l => l!["type"]!.GetValue<string>() == "tilelayer");
      layer!["visible"] = !layer["visible"]!.GetValue<bool>();
      File.WriteAllText(tmj, mapData.ToJsonString());
      var mapAfter = new WorkbenchGame(new GameLibrary(root), "sandbox").Content.MapVisuals["tiled-gallery"];
      Require(mapBefore.Layers.Any(l => mapAfter.Layers.Any(n => n.Name == l.Name && l.Visible != n.Visible)),
        "Edited Tiled layer did not reload.");
      File.WriteAllText(tmj, authoredMap);
      var narrative = new WorkbenchGame(new GameLibrary(root), "copperline-errand");
      var art = narrative.Content.Dialogue!.Npcs!.Values.First().Sprite;
      string resolved = narrative.Content.DialogueArt(art);
      var dimensions = narrative.Images.Dimensions(resolved);
      File.Delete(resolved);
      Require(narrative.Content.DialogueArt(art) == resolved && narrative.Images.Dimensions(resolved) == dimensions,
        "Last working snapshot lost an unrendered NPC sprite after an invalid edit.");
      var restored = new WorkbenchGame(new GameLibrary(root), before.Id);
      Require(restored.Content.Profiles[0].Name == before.Content.Profiles[0].Name, "Restored content did not reload.");
    } finally {
      Directory.Delete(root, recursive: true);
    }
  }

  private static void Spawning() {
    var game = new WorkbenchGame(new GameLibrary(Root), "sandbox");
    string scene = game.Content.Definitions.Values.First(s => s.Physical?.Enabled == true && s.Combat is not null).Id;
    var start = new WorkbenchStart(scene, "default");
    var run = SandboxSession.CreateWorkbench(game.Content, start);
    var enemy = game.Content.Catalog!.Actors.First(a => a.Value.Team != "player" && a.Value.Phases is null);
    var prop = run.Scene.Physical!.Definition.Props.First(p => p.Settings.Values.Enabled == true);
    Throws(() => run.SpawnWorkbench(enemy.Key, run.Actor.Feet, false));
    Throws(() => run.SpawnWorkbench(prop.Placement.Prop, run.Actor.Feet, true));
    Vector2 Point(Vector2 size) {
      var bounds = run.Scene.Definition.Bounds;
      for (float y = bounds.Y + 200; y < bounds.Bottom - 80; y += 16)
        for (float x = bounds.X + 160; x < bounds.Right - 100; x += 16)
          if (Vector2.Distance(new(x, y), run.Actor.Feet) > 140 && run.Scene.SafeArrival(new(x, y), size))
            return new(x, y);
      throw new Exception("No test spawn position.");
    }
    string enemyId = run.SpawnWorkbench(enemy.Key, Point(new(enemy.Value.Width, enemy.Value.Height)), false);
    string propId = run.SpawnWorkbench(prop.Placement.Prop, Point(new(prop.Spec.Width, prop.Spec.Height)), true);
    Require(enemyId != propId && run.Scene.Combat!.Spawns.Any(s => s.Definition.Id == enemyId) &&
      run.Scene.Physical.Targets.Any(t => t.Id == propId), "Checked factories did not register debug bodies.");
    var reset = SandboxSession.CreateWorkbench(game.Content, start);
    Require(reset.Scene.Combat!.Spawns.All(s => s.Definition.Id != enemyId) &&
      reset.Scene.Physical!.Targets.All(t => t.Id != propId), "Debug entities leaked into a fresh run.");
  }

  private static void Ticks() {
    var game = new WorkbenchGame(new GameLibrary(Root), "movement");
    var run = SandboxSession.CreateWorkbench(game.Content, game.DefaultStart());
    for (int i = 0; i < 12; i++)
      Require(run.StepWorkbench(Actions.Right, Actions.None), "Expected one fixed tick.");
    Require(run.WorkbenchTicks == 12 && run.WorkbenchActiveTicks == 12, "Wrong step count.");
    run.SuspendWorkbench(Actions.None);
    run.AdvanceWorkbench(FixedStep.Seconds / 2, Actions.None, Actions.None, true);
    Require(run.WorkbenchTicks == 12, "Half-speed tick ran too early.");
    run.AdvanceWorkbench(FixedStep.Seconds / 2, Actions.None, Actions.None, true);
    Require(run.WorkbenchTicks == 13, "Half-speed tick did not accumulate.");
    run.AdvanceWorkbench(.1, Actions.Right, Actions.Jump, false);
    run.AdvanceWorkbench(.1, Actions.Right, Actions.Jump, true);
    Require(run.WorkbenchTicks == 13, "Focus change advanced simulation.");
    var baseRules = run.Rules;
    run.AdjustWorkbench("runSpeed", 1);
    run.AdjustWorkbench("zoom", -1);
    Require(run.Rules.Movement.RunSpeed > baseRules.Movement.RunSpeed && run.Rules.Sources["runSpeed"] == "session" &&
      run.ZoomSource == "session", "Tuning did not use the session rule layer.");
    run.AdjustWorkbench("zoom", 0, true);
    Require(run.WorkbenchPatch is null && run.WorkbenchZoom is null && run.Rules.Movement == baseRules.Movement,
      "Tuning reset did not restore authored rules.");
  }

  private static void Require(bool ok, string message) {
    if (!ok) throw new Exception(message);
  }

  private static void Throws(Action action) {
    try {
      action();
    } catch (InvalidDataException) {
      return;
    }
    throw new Exception("Expected a rejected workbench command.");
  }
}
