using System.Numerics;
using System.Text.Json.Nodes;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class WorldChecks {
  public static (string, Action)[] All => [
    ("world optional and disabled data is still validated", Validation),
    ("world selectors consume one edge and freeze party, focus, pause and hit stop clocks", Clocks),
    ("world imported multi-room normal and secret outcomes, fresh reef and run reset", Coast),
    ("world secret lookout is playable with ordinary movement and jump inputs", PlayableSecret),
    ("world ordered list unlock, grid selection and one-shot counter on retain replay", Selectors),
    ("world goal, boss, atomic blocked hub return and persistent weapon reward", Boiler),
    ("world condition ownership, effective ability suppression and party scope", Conditions),
    ("world stage travel rejects occupied entries, carries and mounted pilots without mutations", Blocked),
    ("world checkpoint death, explicit game-over outcome and authored finite-life retry", Failure)
  ];

  private static void Blocked() {
    var session = Start();
    var hub = session.Scene;
    var member = session.Party!.Members[1];
    var first = member.Body!;
    var cart = hub.Vehicles!.Vehicles.Single();
    Move(session, 570);
    Tap(session, Actions.Board);
    Require(hub.Vehicles.Occupied == cart, "Could not mount the original cart.");
    Tap(session, Actions.WorldRetry);
    Require(session.Scene == hub && hub.Vehicles.Occupied == cart && member.Body == first &&
      session.World!.Attempts("station") == 1, "A blocked mounted retry changed the stage or party.");
    Tap(session, Actions.Board);
    Move(session, 754);
    Tap(session, Actions.Grab);
    Require(hub.Physical?.Carried is not null, "Expected to grab the crate.");
    Tap(session, Actions.WorldRetry);
    Require(hub.Physical?.Carried is not null && session.World!.Attempts("station") == 1,
      "A blocked carried retry discarded the prop or incremented attempts.");
    Tap(session, Actions.Grab);
    SelectBreakwater(session);
    var origin = session.Scene;
    var leader = session.Character;
    cart.Motor.Feet = new(180, 768);
    Move(session, 2250);
    Tap(session, Actions.Interact);
    Move(session, 2290);
    Tap(session, Actions.Interact);
    Tap(session, Actions.Jump);
    Tap(session, Actions.Left);
    Tap(session, Actions.Jump);
    Require(session.WorldMode == "map" && session.Scene.Definition.Id == "world-tower" &&
      session.World!.Node == "breakwater" && session.World.Attempts("station") == 1 &&
      session.Character == leader && member.Body is null && session.WorldError?.Contains("obstructed") == true,
      "Blocked named arrival committed state, resources or party formation.");
    cart.Motor.Feet = new(580, 768);
    Tap(session, Actions.Jump);
    Require(session.Scene == hub && origin != hub && member.Body is not null &&
      session.Scene.Combat!.Allies.Count() == 2, "Clearing a blocked destination did not permit a safe retry.");
  }

  private static void Boiler() {
    var session = Start();
    var station = session.Scene;
    var cart = station.Vehicles!.Vehicles.Single();
    Move(session, 2180);
    Tap(session, Actions.Interact);
    Require(session.Scene == station && session.ExitError?.Contains("Ion") == true, "Shortcut ignored ownership.");
    SelectBreakwater(session);
    Move(session, 2275);
    Tap(session, Actions.Interact);
    Move(session, 2290);
    Tap(session, Actions.Interact);
    Tap(session, Actions.Jump);
    Tap(session, Actions.Right);
    Tap(session, Actions.Jump);

    var world = session.World!;
    var boiler = session.Scene;
    Require(world.Node == "boiler" && boiler.Combat is not null, "Normal outcome failed to unlock the arena.");
    var run = session.Character!;
    Move(session, 2110);
    Tap(session, Actions.Interact);
    Require(world.Result?.Id == "relay" && !run.Loadout!.OwnsWeapon("power:ion"), "Live boss did not gate reward.");
    var boss = boiler.Combat!.Spawns.Single();
    boss.Actor!.Hp = 0;
    Move(session, 1950);
    cart.Motor.Feet = new(1660, 768);
    Move(session, 2110);
    Tap(session, Actions.Interact);
    Require(session.Scene == boiler && !run.Loadout!.OwnsWeapon("power:ion") &&
      !world.Cleared("boiler") && world.Result?.Id != "boiler", "Obstruction granted a clear or weapon.");
    cart.Motor.Feet = new(580, 768);
    Move(session, 1950);
    Move(session, 2110);
    Tap(session, Actions.Interact);
    Require(session.Scene == station && session.WorldMode == "results" && world.Cleared("boiler") &&
      run.Loadout!.OwnsWeapon("power:ion") && world.Result?.Score == 1000,
      $"Boss reward did not arrive atomically: {session.WorldError}");
    Tap(session, Actions.Jump);
    Move(session, 2180);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "world-vault" && session.Scene.ArrivalId == "shortcut",
      "Ownership did not open the shortcut at the authored named entry.");
    Move(session, 1780);
    Tap(session, Actions.Interact);
    Tap(session, Actions.NextMember);
    Require(session.Character != run, "Could not change the reward recipient for replay.");
    Move(session, 1345);
    Tap(session, Actions.Interact);
    Tap(session, Actions.Down);
    Tap(session, Actions.Jump);
    Require(session.Scene != boiler && session.Scene.Combat!.Spawns.Single().Defeated &&
      world.Node == "grid-boiler", "Fresh arena replay restored a permanently defeated boss.");
    Move(session, 1950);
    Move(session, 2110);
    Tap(session, Actions.Interact);
    Require(world.Result?.Score == 0 && world.Claims.Count(c => c == "outcome:boiler/boiler") == 1 &&
      world.Record("boiler")?.BestScore == 1000 && !session.Character!.Loadout!.OwnsWeapon("power:ion"),
      "Replay duplicated the award across members or lost the best score.");
  }

  private static void Clocks() {
    var session = Start();
    var world = session.World!;
    var member = session.Party!.Members[1];
    Move(session, 190);
    Tap(session, Actions.Interact);
    long ticks = world.Ticks;
    long partyTicks = member.Ticks;
    session.Advance(.25, Actions.Right, Actions.Right, false);
    session.Advance(.25, Actions.Right, Actions.Right, true);
    session.Advance(.25, Actions.Right, Actions.None, true);
    Require(world.Ticks == ticks && member.Ticks == partyTicks && session.SelectedNode == "station",
      "Focus or selector frames advanced simulation or leaked a navigation edge.");
    Step(session);
    Tap(session, Actions.Primary);
    Tap(session, Actions.Pause);
    ticks = world.Ticks;
    session.Advance(.25, Actions.Right, Actions.Jump, true);
    Require(world.Ticks == ticks, "Pause advanced stage time.");
    Tap(session, Actions.Pause);
    var combat = session.Scene.Combat!;
    Move(session, 1090);
    Tap(session, Actions.Primary);
    for (int i = 0; i < 30 && combat.Freeze == 0; i++) Step(session);
    Require(combat.Freeze > 0, "The dummy attack did not produce hit stop.");
    long before = world.Ticks;
    Step(session);
    Require(world.Ticks == before, "Hit stop advanced stage time.");
  }

  private static void Coast() {
    var session = Start();
    var world = session.World!;
    var hub = session.Scene;
    var member = session.Party!.Members[1];
    member.Body!.Hp = 7;
    Move(session, 1720);
    Tap(session, Actions.Interact);
    Move(session, 1130);
    Require(world.Flags.Contains("surveyed") && world.Claims.Contains("placement:world-walk/survey-beacon"),
      "Imported progression overlap did not claim the survey flag.");
    Move(session, 95);
    Tap(session, Actions.Interact);
    Require(session.Scene == hub && member.Hp == 7, "Direct walk failed to preserve party and source room.");
    SelectBreakwater(session);
    Require(!world.Discovered("reef") && member.Body is null && member.Hp == 7 && session.Scene.Combat is null,
      "Movement selection exposed hidden route or duplicated a live companion.");
    long before = world.Ticks;
    Move(session, 2275);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "world-tower" && world.Ticks > before && world.Attempts("breakwater") == 1,
      "Within-stage exit incorrectly opened another attempt.");
    Move(session, 1370, 576);
    Tap(session, Actions.Interact);
    Require(world.Result?.Id == "lookout" && world.Discovered("reef") && !world.Cleared("breakwater") &&
      world.Record("breakwater") is null && world.Result?.Ticks > before, "Secret exit lost distinct outcome semantics.");
    Tap(session, Actions.Jump);
    Tap(session, Actions.Down);
    Require(session.SelectedNode == "reef" && session.WorldRegionId == "shoal", "Explicit link did not navigate across regions.");
    Tap(session, Actions.Jump);
    var reef = session.Scene;
    Tap(session, Actions.WorldRetry);
    Require(session.Scene != reef && world.Attempts("reef") == 2 && world.Discovered("reef"), "Fresh attempt did not rebuild its room.");
    Move(session, 2200);
    Tap(session, Actions.Interact);
    Require(world.Record("reef") is not null && hub.Combat!.TickIndex > 0, "Movement-only stage did not record a clear.");
    Tap(session, Actions.Reset);
    Require(session.World != world && !session.World!.Discovered("reef") && !session.World.Flags.Any() &&
      session.World.Attempts("station") == 1 && session.Party!.Members[1] != member, "F2 retained old world or party state.");
  }

  private static void Conditions() {
    var session = Start();
    var world = session.World!;
    var actor = session.Actor;
    var party = session.Party!;
    var run = actor.Character!;
    bool Test(ProgressionCondition condition) => world.Evaluate(condition, session.Scene, actor, party);
    run.Resources.SetOwned("burst", true);
    Require(Test(new("ability", "burst")) && Test(new("effectiveAbility", "burst")), "Owned dash was unavailable.");
    run.Restrict([], ["burst"]);
    Require(Test(new("ability", "burst")) && !Test(new("effectiveAbility", "burst")), "Scene restriction erased ownership.");
    Require(Test(new("any", Terms: [new("activeForm", "kite"), new("all", Terms: [
      new("member", "rivet", Scope: "any"), new("equipment", "power:boots", Scope: "any")])])) &&
      !Test(new("member", "rivet", Scope: "controlled")), "Explicit party scope or ALL/ANY semantics failed.");
    var plain = session.Scene.Spawn(new(40, 100));
    Require(!world.Evaluate(new("ability", "burst"), session.Scene, plain, null) &&
      !world.Evaluate(new("member", "rivet", Scope: "any"), session.Scene, plain, null),
      "Absent optional system granted a positive condition.");
  }

  private static void Failure() {
    var session = Start();
    SelectBreakwater(session);
    Move(session, 1065, 1200);
    Step(session);
    Require(session.World!.Node == "breakwater" && session.World.Result is null &&
      session.Actor.Feet.X < 300, "Movement death did not retain the active attempt.");
    Move(session, 2280);
    Tap(session, Actions.Interact);
    Move(session, 2290);
    Tap(session, Actions.Interact);
    Tap(session, Actions.Jump);
    Tap(session, Actions.Right);
    Tap(session, Actions.Jump);
    var world = session.World!;
    Require(world.Node == "boiler" && session.Scene.Combat!.Lives == 4, "First entry did not apply authored refill.");
    for (int i = 0; i < 4; i++) {
      Move(session, 2490, 1400);
      if (i < 3)
        Require(session.WorldMode == "play" && session.Scene.Combat!.Lives == 3 - i &&
          world.Attempts("boiler") == 1, "Ordinary death started a new attempt or charged the wrong lives.");
    }
    Require(session.WorldMode == "results" && world.Result?.Id == "blackout" && world.Result?.Deaths == 4 &&
      session.Scene.Combat!.Lives == 0 && !world.Cleared("boiler"), "Game-over did not emit its named failure outcome.");
    Tap(session, Actions.WorldRetry);
    Require(session.WorldMode == "play" && session.Scene.Combat!.Lives == 4 && !session.Scene.Combat.GameOver &&
      world.Attempts("boiler") == 2, $"Explicit retry did not restore the configured pool: {session.WorldError}");
  }

  private static void Move(SandboxSession session, float x, float y = 768) {
    session.Actor.Feet = new Vector2(x, y);
    session.Actor.Velocity = Vector2.Zero;
    Step(session);
  }

  private static void PlayableSecret() {
    var session = Start();
    Tap(session, Actions.Interact);
    Tap(session, Actions.Right);
    Tap(session, Actions.Jump);
    Walk(950);
    JumpTo(1220, 768);
    Walk(2270);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "world-tower", "Player movement could not reach the tower door.");
    Walk(795);
    JumpTo(935, 704);
    JumpTo(1125, 640);
    JumpTo(1370, 576);
    Tap(session, Actions.Interact);
    Require(session.World?.Result?.Id == "lookout", "Player movement could not climb to the secret hatch.");

    void Walk(float x) {
      for (int i = 0; i < 300 && session.Actor.Feet.X < x; i++)
        session.Advance(FixedStep.Seconds, Actions.Right, Actions.None, true);
      Require(session.Actor.Feet.X >= x, $"Couldn't walk to {x} from {session.Actor.Feet}.");
    }

    void JumpTo(float x, float y) {
      for (int i = 0; i < 85; i++) {
        float distance = x - session.Actor.Feet.X;
        Actions direction = distance > 14 ? Actions.Right : distance < -14 ? Actions.Left : Actions.None;
        session.Advance(FixedStep.Seconds, direction | Actions.Jump, i == 0 ? Actions.Jump : Actions.None, true);
        if (i > 7 && session.Actor.Grounded && Math.Abs(session.Actor.Feet.Y - y) < 2 &&
            Math.Abs(session.Actor.Feet.X - x) < 50) {
          Step(session);
          return;
        }
      }
      throw new InvalidOperationException($"Couldn't jump to {x}, {y} from {session.Actor.Feet}.");
    }
  }

  private static void Require(bool condition, string explanation) {
    if (!condition) throw new InvalidOperationException(explanation);
  }

  private static void SelectBreakwater(SandboxSession session) {
    Move(session, 190);
    Tap(session, Actions.Interact);
    Tap(session, Actions.Right);
    Tap(session, Actions.Jump);
    Require(session.Scene.Definition.Id == "world-breakwater", $"Breakwater selection failed: {session.WorldError}");
  }

  private static void Selectors() {
    var session = Start();
    var world = session.World!;
    Move(session, 1050);
    Tap(session, Actions.Interact);
    Tap(session, Actions.Down);
    Tap(session, Actions.Jump);
    Require(session.WorldMode == "map" && world.Attempts("follow-up") == 0 && session.WorldError is not null,
      "A locked list entry could be activated.");
    Tap(session, Actions.Up);
    Tap(session, Actions.Jump);
    var trial = session.Scene;
    FinishTrial();
    Require(world.Visible("arcade").SequenceEqual(["trial", "follow-up"]) &&
      session.NodeDenial("follow-up") is null, "Normal clear did not unlock the ordered successor.");
    Tap(session, Actions.WorldRetry);
    Require(session.Scene == trial && world.Attempts("trial") == 2, "Retain attempt replaced the room.");
    FinishTrial();
    Require(world.Evaluate(new("counter", "trials", Minimum: 1), session.Scene, session.Actor, session.Party) &&
      !world.Evaluate(new("counter", "trials", Minimum: 2), session.Scene, session.Actor, session.Party),
      "A retained replay paid its counter grant twice.");
    Tap(session, Actions.Jump);
    Tap(session, Actions.Down);
    Tap(session, Actions.Jump);
    Require(world.Node == "follow-up" && session.Scene.Definition.Id == "world-breakwater", "Ordered successor could not start.");

    void FinishTrial() {
      Move(session, 2130);
      Move(session, 2290);
      Tap(session, Actions.Interact);
      Require(session.WorldMode == "results" && world.Result?.Id == "finish", "Imported environment goal did not gate the trial finish.");
    }
  }

  private static SandboxSession Start(string manifest = "world-game.json") =>
    new(new SandboxContent(Path.Combine(AppContext.BaseDirectory, "content", manifest)));

  private static void Step(SandboxSession session) => session.Advance(FixedStep.Seconds, Actions.None, Actions.None, true);

  private static void Tap(SandboxSession session, Actions action) {
    session.Advance(FixedStep.Seconds, Actions.None, action, true);
    Step(session);
  }

  private static void Validation() {
    Require(Start("party-game.json").World is null, "Legacy content created a world.");
    string source = Path.Combine(AppContext.BaseDirectory, "content");
    string root = Directory.CreateTempSubdirectory("kplat-world-content-").FullName;
    try {
      foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
        string destination = Path.Combine(root, Path.GetRelativePath(source, file));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(file, destination);
      }
      string manifest = Path.Combine(root, "world-game.json");
      string catalog = Path.Combine(root, "world.json");
      string original = File.ReadAllText(catalog);
      var data = JsonNode.Parse(original)!;
      data["enabled"] = false;
      File.WriteAllText(catalog, data.ToJsonString());
      Require(new SandboxSession(new SandboxContent(manifest)).World is null, "Disabled world allocated run state.");
      data["conditions"]!["ion-owned"]!["terms"]![0]!["id"] = "missing-weapon";
      Reject(data, "weapon");
      data = JsonNode.Parse(original)!;
      data["stages"]!["arcade-breakwater"]!["attempt"] = "fresh";
      Reject(data, "shared");
      data = JsonNode.Parse(original)!;
      data["nodes"]!["reef"]!["links"]![0] = "unknown-node";
      Reject(data, "references");
      data = JsonNode.Parse(original)!;
      data["nodes"]!["reef"]!["extra"] = true;
      Reject(data, "extra");

      void Reject(JsonNode fixture, string message) {
        File.WriteAllText(catalog, fixture.ToJsonString());
        try {
          _ = new SandboxContent(manifest);
          throw new InvalidOperationException("Unexpected success validating malformed world.");
        } catch (InvalidDataException error) {
          Require(error.Message.Contains(message, StringComparison.OrdinalIgnoreCase), $"Wrong validation error: {error.Message}");
        }
      }
    } finally {
      Directory.Delete(root, true);
    }
  }
}
