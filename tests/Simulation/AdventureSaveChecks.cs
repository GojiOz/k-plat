using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class AdventureSaveChecks {
  private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "content");

  public static (string, Action)[] All => [
    ("authored movement save, safe refusal, descriptor policy and isolated disk resume", Movement),
    ("adventure roundtrip preserves progression, party, checkpoint and unclaimed drop", Adventure),
    ("overlap autosave rearm and pause, F2 and no-save suppression", Overlap),
    ("schema-2 rejects nested duplicate keys and invalid payload fields", BadData),
    ("transferred crate and cart reset once at their origins on disk reload", TransferOrigins),
    ("stage autosave commits secret and restores gate, outcome, hub and renewable actor", Outcome)
  ];

  private static void Movement() {
    var (content, run) = Open("movement");
    Step(run, Actions.Interact);
    Require(run.PendingManualSave is null, "Interact opened slots outside a save point.");
    Move(run, 420, 1536);
    Step(run, Actions.Interact);
    var point = run.PendingManualSave ?? throw new Exception("Runway save point did not open.");
    var saved = run.CaptureAdventure(point);
    Require(saved.Entry == "runway-rest" && run.Actor.Feet.X == 420, "Save moved the live actor.");
    var restored = Disk(content, "movement", saved);
    Require(restored.Actor.Feet == new Vector2(510, 1536) && restored.Actor.Grounded,
      "Restore did not resume at the named point.");
    Step(restored, Actions.Jump);
    Require(restored.Actor.Velocity.Y < 0, "Reloaded movement cannot jump.");
    Reject(() => restored.CaptureAdventure(point));
    Reject(() => SandboxSession.RestoreAdventure(content, "none", saved));
    Reject(() => SandboxSession.RestoreAdventure(content, "savePoints", saved with { Entry = "default" }));
    Require(run.Actor.Feet.X == 420, "Invalid candidate changed the source session.");
    var (_, arcade) = Open("arcade");
    Require(!arcade.SavePoints.Any(), "No-save arcade enabled save points.");
  }

  private static void Adventure() {
    var (content, run) = Open("rpg");
    var character = run.Character!;
    var rpg = character.Rpg!;
    var autos = new List<(string Id, AdventureSave Save)>();
    run.Autosave = point => autos.Add((point.Id, run.CaptureAdventure(point)));
    Move(run, 835);
    Move(run, 935);
    Require(rpg.Run.ToggleEquipment(character, "treads"), "Could not equip collected treads.");
    Move(run, 1035);
    Require(rpg.Use(character, "tonic", run.Scene.Combat!.Player), "Could not consume tonic.");
    Move(run, 1730);
    Step(run, Actions.Interact);
    Move(run, 910);
    Step(run, Actions.Interact);
    Require(rpg.Allocate("drive") && rpg.Allocate("ion") && rpg.Learn(character, "ion"), "Could not learn Ion Training.");
    Move(run, 110);
    Step(run, Actions.Interact);
    Move(run, 670);
    Step(run, Actions.Interact);
    Require(run.Party!.Members.Single(m => m.Id == "beacon").Body is { Alive: true }, "Companion did not join.");
    Move(run, 1730);
    Step(run, Actions.Interact);
    Move(run, 2260);
    Step(run, Actions.Interact);
    Require(autos.Count == 1 && autos[0].Id == "field-arrival-autosave" && autos[0].Save.World!.Visits.Any(v => v.Room == "rpg-field"),
      "Field entry did not save after the committed visit.");
    Move(run, 545);
    Step(run);
    Require(autos.Count == 2 && autos[1].Id == "training-checkpoint-autosave" &&
      autos[1].Save.Rooms.Single(r => r.Scene == "rpg-field").Checkpoint == "training-checkpoint",
      "Checkpoint activation repeated or was saved before it committed.");
    var combat = run.Scene.Combat!;
    var sentry = combat.Spawns.Single().Actor!;
    Move(run, sentry.Motor.Feet.X - 73);
    Step(run, Actions.Primary);
    for (int i = 0; i < 20; i++) Step(run);
    Require(!sentry.Alive && rpg.Experience >= 55, "Sentry did not grant XP and die.");
    Move(run, 360);
    Step(run, Actions.Interact);
    var point = run.PendingManualSave ?? throw new Exception("Training post did not open.");
    var prop = run.Scene.Physical!.Targets.Single(t => t.Prop is not null);
    float authored = prop.Motor.Feet.X;
    prop.Motor.Feet += new Vector2(120, 0);
    combat.Player.Hp = 3;
    combat.Player.StoredAmmo = 7;
    if (combat.Player.Ammo.HasValue) combat.Player.Ammo = 7;
    character.Resources.TrySpend("flux", 15);
    var save = run.CaptureAdventure(point);
    var loaded = Disk(content, "rpg", save);
    var body = loaded.Scene.Combat!.Player;
    var member = loaded.Party!.Members.Single(m => m.Id == "beacon");
    Require(member.Recruited && member.Body is { Alive: true } && !member.Body.Motor.Collider.Overlaps(body.Motor.Collider) &&
      !loaded.Party.Members.Single(m => m.Id == "rivet").Recruited, "Party placement or recruitment changed.");
    Require(body.Hp == 3 && body.StoredAmmo == 7 && loaded.World!.Attempts("station") == run.World!.Attempts("station") &&
      loaded.World.Ticks == run.World.Ticks && loaded.World.Visits("rpg-field", "default") == 1,
      $"Resume HP {body.Hp}, ammo {body.StoredAmmo}, ticks {loaded.World!.Ticks}/{run.World!.Ticks}, visits {loaded.World.Visits("rpg-field", "default")}.");
    var restored = loaded.Character!;
    Require(restored.Rpg!.Experience == rpg.Experience && restored.Rpg.Learned("ion") &&
      restored.Rpg.Run.EquipmentOwner("treads") == restored && restored.Resources.Value("flux") == character.Resources.Value("flux") &&
      restored.Rpg.Inventory.Count("tonic") == 0 && restored.Rpg.Inventory.Count("salve") == 2,
      "Reload changed XP, learned gear, inventory or resources.");
    Require(loaded.Scene.Physical!.Targets.Single(t => t.Prop is not null).Motor.Feet.X == authored &&
      loaded.Scene.Combat.Spawns.Single().Defeated &&
      loaded.Scene.Combat.Checkpoint?.Id == "training-checkpoint", "Room reset lost a durable delta or retained prop motion.");
    loaded.Autosave = _ => throw new Exception("Loading or idling retriggered autosave.");
    Step(loaded);
    var reward = restored.Loadout!.Drops("rpg-field").Single();
    Move(loaded, reward.Area.X + reward.Area.Width / 2);
    Require(restored.Rpg.Inventory.Count("ore") == 1, "Permanent unclaimed drop was lost.");
    Move(loaded, 360);
    var again = Disk(content, "rpg", loaded.CaptureAdventure(point));
    Require(!again.Character!.Loadout!.Drops("rpg-field").Any() &&
      again.Character.Rpg!.Inventory.Count("ore") == 1, "Permanent reward reappeared after collection.");
    Require(autos.Count == 2, "Unrelated gameplay emitted autosave.");
  }

  private static void Outcome() {
    var (content, run) = Open("rpg");
    var scout = run.Scene.Combat!.Spawns.Single(s => s.Definition.Id == "yard-scout");
    Require(scout.Definition.Policy.Respawn != "never", "Demo scout is not renewable.");
    scout.Actor!.Hp = 0;
    Step(run);
    var saves = new List<AdventureSave>();
    run.Autosave = point => saves.Add(run.CaptureAdventure(point));
    Move(run, 2240);
    Step(run, Actions.Interact);
    var boss = run.Scene.Combat!.Spawns.Single();
    boss.Actor!.Hp = 0;
    Step(run);
    Move(run, 1835);
    Move(run, 2270);
    Step(run, Actions.Interact);
    Step(run);
    Require(run.Scene.Environment!.Objects.Single(o => o.Definition.Placement.Id == "archive-gate").Collider is null,
      "Could not unlock archive gate.");
    Move(run, 2445);
    Step(run, Actions.Interact);
    Require(saves.Count == 1, "Secret completion did not autosave exactly once.");
    var save = saves[0];
    Require(save.Rooms.Single(r => r.Scene == "rpg-vault").Environment!.Unlocked.Contains("archive-gate") &&
      save.World!.Flags.Contains("archive-opened") && save.Scene == "rpg-hub" && save.Entry == "lift",
      "Autosave failed to capture the committed gate, outcome or arrival.");
    var loaded = Disk(content, "rpg", save);
    loaded.Autosave = _ => throw new Exception("Outcome replayed on load.");
    Step(loaded);
    Require(loaded.World!.Result?.Id == "archive" && loaded.World.Attempts("vault") == 1 &&
      loaded.World.Record("vault") is not null && loaded.Character!.Rpg!.Run.Currency == 4 &&
      loaded.Scene.Combat!.Spawns.Single(s => s.Definition.Id == "yard-scout").Actor is { Alive: true },
      "Hub did not restore the outcome, reward, attempt count or renewable actor.");
    Move(loaded, 2240);
    Step(loaded, Actions.Interact);
    Require(loaded.Scene.Combat!.Spawns.Single().Defeated &&
      loaded.Scene.Environment!.Objects.Single(o => o.Definition.Placement.Id == "archive-gate").Collider is null,
      "Travel after reload lost the permanent defeat or unlocked archive gate.");
  }


  private static void BadData() {
    var (content, run) = Open("movement");
    Move(run, 420, 1536);
    var state = run.CaptureAdventure(run.ManualPoint!);
    Reject(() => SandboxSession.RestoreAdventure(content, "savePoints", state with { Profile = "unknown" }));
    Reject(() => SandboxSession.RestoreAdventure(content, "savePoints", state with { Rooms = [null!] }));
    Reject(() => SandboxSession.RestoreAdventure(content, "savePoints", state with { Travel = state.Travel with {
      Visits = new() { ["unknown"] = 1 }
    } }));
    var temp = Directory.CreateTempSubdirectory("kplat-invalid-");
    try {
      var store = new SaveStore(temp.FullName, Root, "movement", "revision");
      store.Write(1, new(SaveStore.AdventureSchema, "movement", "revision", DateTimeOffset.UtcNow, "Movement", null, state), false);
      string file = Path.Combine(temp.FullName, "movement", "slot-1.json");
      using var original = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
      string payload = original.RootElement.GetProperty("payload").GetRawText().Replace(
        "\"collected\":[]", "\"collected\":[],\"collected\":[]");
      string checksum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
      File.WriteAllText(file, $$"""{"sha256":"{{checksum}}","payload":{{payload}}}""");
      Reject(() => store.Read(1));
    } finally {
      temp.Delete(recursive: true);
    }
  }

  private static void Overlap() {
    var (content, run) = Open("rpg");
    int writes = 0;
    AdventureSave? state = null;
    run.Autosave = point => { writes++; state = run.CaptureAdventure(point); };
    Move(run, 2240);
    Step(run, Actions.Interact);
    Step(run, Actions.Pause);
    Move(run, 720);
    Require(writes == 0, "Pause advanced an autosave trigger.");
    Step(run, Actions.Pause);
    Step(run);
    Step(run);
    Require(writes == 1 && state is { Entry: "vault-resume" }, "Overlap did not fire exactly once.");
    Move(run, 565);
    Move(run, 720);
    Require(writes == 2, "Leaving and re-entering did not rearm.");
    var restored = Disk(content, "rpg", state!);
    restored.Autosave = _ => throw new Exception("Load or F2 invoked autosave.");
    Step(restored);
    Step(restored, Actions.Reset);
    Require(restored.Scene.Definition.Id == "rpg-hub" && restored.World!.Attempts("vault") == 0,
      "F2 did not start a fresh attempt.");
    var noSave = new SandboxSession(content);
    noSave.Autosave = _ => throw new Exception("A disabled policy invoked autosave.");
    Move(noSave, 2240);
    Step(noSave, Actions.Interact);
    Move(noSave, 720);
    Require(!noSave.SavePoints.Any(), "No-save policy exposed authored markers.");
  }

  private static void TransferOrigins() {
    var (content, run) = Open("rpg");
    Move(run, 1730);
    Step(run, Actions.Interact);
    Move(run, 910);
    Step(run, Actions.Interact);
    var rpg = run.Character!.Rpg!;
    Require(rpg.Allocate("drive") && rpg.Allocate("ion") && rpg.Learn(run.Character, "ion"), "Could not unlock shortcut.");
    Move(run, 2260);
    Step(run, Actions.Interact);
    var field = run.Scene;
    var prop = field.Physical!.Targets.Single(t => t.Prop is not null);
    Move(run, 1300);
    Step(run, Actions.Grab);
    Require(field.Physical.Carried == prop, "Could not pick up the transferable training crate.");
    Move(run, 115);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-path" && run.Scene.Physical!.Carried == prop &&
      !field.Physical.Targets.Contains(prop), "Crate did not leave its in-memory origin.");
    Reject(() => run.CaptureAdventure(run.SavePoints.Single(p => p.Id == "survey-post")));
    Step(run, Actions.Grab);
    Move(run, 560);
    Require(run.Scene.Physical!.Targets.Contains(prop) && run.Scene.Physical.Carried is null, "Crate did not park in Survey Path.");
    var loaded = Disk(content, "rpg", run.CaptureAdventure(run.ManualPoint!));
    Require(!loaded.Scene.Physical!.Targets.Any(t => t.Prop is not null), "Disk load retained a duplicate host crate.");
    Move(loaded, 2260);
    Step(loaded, Actions.Interact);
    field = loaded.Scene;
    Require(field.Physical!.Targets.Count(t => t.Prop is not null) == 1 &&
      field.Physical.Targets.Single(t => t.Prop is not null).Motor.Feet.X == 1360,
      "Crate did not return to its one authored origin.");
    Move(loaded, 1870);
    Step(loaded, Actions.Board);
    var cart = field.Vehicles!.Occupied ?? throw new Exception(field.Vehicles.Denied ?? "Could not board the training cart.");
    cart.Motor.Feet = new(2220, 768);
    Step(loaded, Actions.Interact);
    Require(loaded.Scene.Definition.Id == "rpg-hub" && loaded.Scene.Vehicles!.Occupied == cart &&
      !field.Vehicles.Vehicles.Contains(cart), "Cart did not transfer through the shortcut.");
    for (int i = 0; i < 16; i++) Step(loaded);
    Step(loaded, Actions.Board);
    Require(loaded.Scene.Vehicles!.Occupied is null, "Could not dismount in the hub.");
    Move(loaded, 345);
    var resumed = Disk(content, "rpg", loaded.CaptureAdventure(loaded.ManualPoint!));
    Require(!resumed.Scene.Vehicles!.Vehicles.Any(v => v == cart || v.Origin == "rpg-field"),
      "Disk load retained a duplicate host vehicle.");
    Move(resumed, 1730);
    Step(resumed, Actions.Interact);
    Move(resumed, 2260);
    Step(resumed, Actions.Interact);
    var origin = resumed.Scene.Vehicles!.Vehicles.Single();
    Require(origin.Origin == "rpg-field" && origin.Motor.Feet.X == 1940 && origin.Actor.Hp == origin.Actor.MaxHp,
      "Cart did not return to its authored origin and condition.");
  }

  private static SandboxSession Disk(SandboxContent content, string id, AdventureSave state) {
    var temp = Directory.CreateTempSubdirectory("kplat-adventure-");
    try {
      new SaveStore(temp.FullName, Root, id, "revision").Write(1,
        new(SaveStore.AdventureSchema, id, "revision", DateTimeOffset.UtcNow, id, null, state), false);
      var read = new SaveStore(temp.FullName, Root, id, "revision").Read(1);
      return SandboxSession.RestoreAdventure(content, id == "rpg" ? "both" : "savePoints", read.Adventure!);
    } finally {
      temp.Delete(recursive: true);
    }
  }

  private static void Move(SandboxSession run, float x, float y = 768) {
    run.Actor.Feet = new(x, y);
    run.Actor.Velocity = Vector2.Zero;
    Step(run);
  }

  private static (SandboxContent Content, SandboxSession Session) Open(string id) {
    var game = new GameLibrary(Root).Find(id);
    var content = new SandboxContent(game.ManifestPath, Root);
    return (content, new(content, game.Descriptor.SavePolicy));
  }

  private static void Reject(Action action) {
    try {
      action();
    } catch (Exception error) when (error is InvalidOperationException or InvalidDataException) {
      return;
    }
    throw new Exception("Invalid operation unexpectedly succeeded.");
  }

  private static void Require(bool valid, string message) {
    if (!valid) throw new Exception(message);
  }

  private static void Step(SandboxSession run, Actions action = Actions.None) =>
    run.Advance(FixedStep.Seconds, Actions.None, action, true);
}
