using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class PartyChecks {
  public static (string, Action)[] All => [
    ("party modules optional and imported roster has one controller", OptIn),
    ("party active handoff retains live positions and identity with suppressed attack edges", Active),
    ("party reserve clearance, independent hit points and frozen cooldowns", Reserve),
    ("party reserve switches in a movement room without refilling on return", Movement),
    ("party hold and follow movement, clocks, hit-stop, focus and reset", Orders),
    ("party reject, park, retain and follow travel preserve member identity and state", Travel),
    ("party defeat, leader fallback and checkpoint restoration spend one global life", Defeat),
    ("party mounted and held switching are refused without changing ownership", Attachments),
    ("party world pickup claim belongs to the run across member swaps", Claims),
    ("party companion combat credits enemy score once", AllyCombat),
    ("party failed formation arrival keeps every source body", BlockedTravel),
    ("party navigation clears a low step and waits at a blocked gate", Navigation),
    ("party plate occupancy clears on defeat and no eligible leader ends the run", Occupancy),
    ("party effects tick separately and freeze in reserve", Effects),
    ("party disabled data and invalid member references are validated", InvalidContent),
    ("party authored policy preserves explicit zero and false", Policy)
  ];
  private const float Floor = 768;

  private static void Active() {
    var session = Start();
    var first = session.Scene.Combat!.Player;
    var next = session.Party!.Members[1].Body!;
    Vector2 feet = next.Motor.Feet;
    Tap(session, Actions.NextMember | Actions.Primary);
    Require(session.Scene.Combat.Player == next && session.Scene.Combat.Controller == next &&
      next.Motor.Feet == feet && session.Scene.Combat.Allies.Any(m => m.Body == first), "Handoff replaced or moved a live body.");
    Require(first.Attack is null && next.Attack is null, "A simultaneous action leaked through handoff.");
    Tap(session, Actions.PreviousMember);
    Require(session.Scene.Combat.Player == first, "Previous member did not restore the original controller.");
  }

  private static void AllyCombat() {
    var session = Start();
    Move(session, 2360);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "party-range", "Range entry failed.");
    var combat = session.Scene.Combat!;
    var rivet = session.Party!.Members[1].Body!;
    var guard = combat.Spawns.Single(s => s.Definition.Id == "guard");
    Move(session, 1380);
    rivet.Motor.Feet = new(guard.Actor!.Motor.Feet.X - 45, Floor);
    guard.Actor.Hp = 1;
    long score = combat.Score;
    for (int i = 0; i < 45 && !guard.Defeated; i++) Step(session);
    Require(guard.Defeated && combat.Score == score + guard.Definition.Spec.Score, "Companion hit failed to credit one enemy reward.");
    long ticks = session.Party.Members[1].Ticks;
    Require(combat.Freeze > 0, "Ally attack did not use shared hit stop.");
    Step(session);
    Require(session.Party.Members[1].Ticks == ticks, "Hit stop advanced an ally.");
    for (int i = 0; i < 50; i++) Step(session);
    Require(combat.Score == score + guard.Definition.Spec.Score, "Ally kill was credited twice.");
  }

  private static void Attachments() {
    var session = Start(true);
    var run = session.Party!;
    var first = run.Active;
    Move(session, 562);
    Tap(session, Actions.Board);
    var cart = session.Scene.Vehicles!.Occupied;
    Require(cart is not null, "Cart did not board.");
    Tap(session, Actions.NextMember);
    Require(run.Active == first && session.Scene.Vehicles.Occupied == cart, "Switch duplicated or abandoned a mounted pilot.");
    var held = Start(true);
    Move(held, 855);
    Tap(held, Actions.Grab);
    var prop = held.Scene.Physical!.Carried;
    Require(prop is not null, "Prop fixture did not grab.");
    Tap(held, Actions.NextMember);
    Require(held.Party!.Active.Id == "switchback" && held.Scene.Physical.Carried == prop,
      "Switch changed a held attachment.");
  }

  private static void BlockedTravel() {
    var session = Start();
    var source = session.Scene;
    var party = session.Party!;
    var rivet = party.Members[1].Body;
    var beacon = party.Members[2].Body;
    Move(session, 2350);
    var travel = new SceneTravel(new(Available: true, Enabled: true)) { Party = party };
    var target = session.TravelDestination("party-range", false)!;
    var blocker = target.Scene.Combat!.Spawns.First().Actor!;
    blocker.Motor.Feet = new(342, Floor);
    source.TravelInteract = true;
    var result = travel.TryTravel(source, session.Actor, (_, _) => target);
    Require(result is null && travel.Blocked?.Contains("rivet") == true && rivet == party.Members[1].Body &&
      beacon == party.Members[2].Body && source.Combat!.Allies.Count() == 2 &&
      target.Scene.Combat.Allies.Count() == 0, "Failed formation changed a live body or attached the destination.");
  }

  private static void Claims() {
    var content = Read("party-reserve-game.json");
    var session = new SandboxSession(content);
    Step(session);
    var first = session.Character!;
    var marker = new LoadoutMarker("shared-claim-test", session.Actor.Collider, "power:surge");
    string id = session.Scene.Definition.Id;
    Require(first.Loadout!.Take(first, session.Scene.Combat, id, marker), "Initial power-up grant failed.");
    Tap(session, Actions.NextMember);
    var second = session.Character!;
    Require(!second.Loadout!.Take(second, session.Scene.Combat, id, marker) &&
      !second.Loadout!.ActiveEffects.Any(), "An alternate member collected the same world claim.");
  }

  private static void Defeat() {
    var session = Start();
    var combat = session.Scene.Combat!;
    var party = session.Party!;
    var beacon = party.Members[2];
    beacon.Body!.Hp = 0;
    Step(session);
    Require(beacon.Downed && beacon.Body is null && combat.Deaths == 0 && combat.Lives == 4, "Escort defeat changed global lives.");
    var first = party.Active;
    combat.Player.Hp = 0;
    Step(session);
    Require(first.Downed && combat.Player == party.Members[1].Body && combat.Deaths == 1 && combat.Lives == 3,
      "Leader fall did not transfer control exactly once.");
    Move(session, 1250);
    Step(session);
    Require(!beacon.Downed && beacon.Body is { Alive: true } && !first.Downed && combat.Lives == 3,
      "Checkpoint failed to restore downed party members.");
  }

  private static void Effects() {
    var session = Start(true);
    var owner = session.Character!;
    var effect = new LoadoutMarker("effect-clock", session.Actor.Collider, "power:surge");
    Require(owner.Loadout!.Take(owner, session.Scene.Combat, session.Scene.Definition.Id, effect),
      "Timed effect fixture failed to activate.");
    Tap(session, Actions.NextMember);
    var reserve = owner.Loadout.ActiveEffects.Single();
    for (int i = 0; i < 80; i++) Step(session);
    Require(owner.Loadout.ActiveEffects.Single() == reserve && !session.Character!.Loadout!.ActiveEffects.Any(),
      "Effect advanced in reserve or transferred to the current actor.");
    Tap(session, Actions.PreviousMember);
    for (int i = 0; i < 80; i++) Step(session);
    Require(owner.Loadout.ActiveEffects.Single() != reserve, "Effect did not resume with its owner.");
  }

  private static void InvalidContent() {
    string source = Path.Combine(AppContext.BaseDirectory, "content");
    string root = Directory.CreateTempSubdirectory("kplat-party-content-").FullName;
    try {
      foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
        string destination = Path.Combine(root, Path.GetRelativePath(source, file));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(file, destination);
      }
      string manifest = Path.Combine(root, "party-game.json");
      string rulesPath = Path.Combine(root, "party-rules.json");
      var rules = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(rulesPath))!;
      rules["party"]!["enabled"] = false;
      File.WriteAllText(rulesPath, rules.ToJsonString());
      Require(new SandboxSession(new SandboxContent(manifest)).Party is null, "Disabled data allocated live party state.");
      string catalogPath = Path.Combine(root, "party-catalog.json");
      var catalog = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(catalogPath))!;
      catalog["members"]![1]!["id"] = "switchback";
      File.WriteAllText(catalogPath, catalog.ToJsonString());
      try {
        _ = new SandboxContent(manifest);
        throw new InvalidOperationException("Duplicate member ID passed disabled content validation.");
      } catch (InvalidDataException error) {
        Require(error.Message.Contains("duplicate"), "Unexpected validation error for duplicate member ID.");
      }
    } finally {
      Directory.Delete(root, true);
    }
  }

  private static void Movement() {
    var session = Start(true);
    session.Scene.Combat!.Player.Hp = 2;
    Move(session, 1760);
    Tap(session, Actions.Interact);
    Require(session.Scene.Combat is null, "Movement room did not load.");
    Tap(session, Actions.NextMember);
    Require(session.Party!.Active.Id == "rivet", "Unable to switch in movement room.");
    Tap(session, Actions.PreviousMember);
    Move(session, 105);
    Tap(session, Actions.Interact);
    Require(session.Scene.Combat?.Player.Hp == 2, "Movement travel refilled HP.");
  }

  private static void Navigation() {
    var session = Start();
    Move(session, 2350);
    Tap(session, Actions.Interact);
    var rivet = session.Party!.Members[1];
    Move(session, 975);
    for (int i = 0; i < 220; i++) Step(session);
    Require(rivet.Body!.Motor.Feet.X > 710 && rivet.Body.Motor.Feet.X < 1000,
      $"Companion did not clear the low step: {rivet.Body.Motor.Feet} {rivet.Navigation}.");
    session.Party.Members[2].Order = "hold";
    rivet.Body.Motor.Feet = new(1128, Floor);
    Move(session, 1245);
    for (int i = 0; i < 160; i++) Step(session);
    Require(rivet.Body.Motor.Feet.X < 1170 && rivet.Body.Alive, "Companion forced its way through a closed gate.");
  }

  private static void Occupancy() {
    var session = Start();
    Move(session, 2350);
    Tap(session, Actions.Interact);
    var combat = session.Scene.Combat!;
    var party = session.Party!;
    Tap(session, Actions.PartyOrder);
    var rivet = party.Members[1].Body!;
    rivet.Motor.Feet = new(1020, Floor);
    Move(session, 890);
    Require(session.Scene.Environment!.Signals.Contains("party-gate"), "Live companion did not occupy the plate.");
    rivet.Hp = 0;
    Step(session);
    Require(!session.Scene.Environment.Signals.Contains("party-gate"), "Downed companion left a ghost signal.");
    combat.Player.Hp = 0;
    Step(session);
    Require(combat.GameOver && combat.Deaths == 1 && combat.Lives == 3 && party.Active.Downed,
      "A downed or uncontrollable member kept the run alive.");
    Step(session);
    Require(combat.Deaths == 1 && combat.Lives == 3, "Game-over consumed multiple lives.");
  }

  private static void OptIn() {
    foreach (string manifest in new[] { "game.json", "character-game.json", "loadout-game.json", "vehicle-game.json" })
      Require(new SandboxSession(Read(manifest)).Party is null, $"{manifest} allocated a party.");
    var session = Start();
    Require(session.Party!.Members.Count == 3 && session.Scene.Combat!.Allies.Count() == 2 &&
      session.Scene.Combat.Player.Spawn.Id == "party/switchback" && !session.Party.Members[2].Controllable,
      "Imported placements did not populate distinct party bodies.");
  }

  private static void Orders() {
    var session = Start();
    var member = session.Party!.Members[1];
    Tap(session, Actions.PartyOrder);
    Vector2 original = member.Body!.Motor.Feet;
    Move(session, 500);
    for (int i = 0; i < 35; i++) Step(session);
    Require(member.Order == "hold" && member.Body.Motor.Feet == original, "Hold moved an idle companion.");
    Tap(session, Actions.PartyOrder);
    Require(member.Order == "engage", "Engage order did not apply.");
    Tap(session, Actions.PartyOrder);
    Require(member.Order == "passive", "Passive order did not apply.");
    Tap(session, Actions.PartyOrder);
    Move(session, 85);
    for (int i = 0; i < 45; i++) Step(session);
    Require(member.Order == "follow" && member.Body.Motor.Feet.X < original.X, "Follow did not close the distance.");
    long ticks = member.Ticks;
    session.Advance(FixedStep.Seconds, Actions.Pause, Actions.Pause, true);
    session.Advance(FixedStep.Seconds, Actions.PartyOrder, Actions.PartyOrder, false);
    Require(member.Ticks == ticks && member.Order == "follow", "Pause or focus loss advanced the companion.");
    Step(session);
    Tap(session, Actions.Reset);
    Require(session.Party!.Members[1] != member && session.Party.Active.Id == "switchback", "F2 retained party state.");
  }

  private static void Policy() {
    var policy = CompanionPolicy.Default.Apply(new(Speed: 0, Aggressive: false, PlateMass: 0, Reaction: 0));
    policy.Validate("test");
    Require(policy.Speed == 0 && policy.Aggressive == false && policy.PlateMass == 0 && policy.Reaction == 0,
      "Explicit zero or false was ignored.");
    try {
      new CompanionPolicy(Speed: -1).Validate("test");
      throw new InvalidOperationException("Invalid companion speed was accepted.");
    } catch (InvalidDataException) { }
  }

  private static SandboxContent Read(string manifest) =>
    new(Path.Combine(AppContext.BaseDirectory, "content", manifest));

  private static void Require(bool success, string message) {
    if (!success) throw new InvalidOperationException(message);
  }

  private static void Move(SandboxSession session, float x) {
    session.Actor.Feet = new Vector2(x, Floor);
    session.Actor.Velocity = Vector2.Zero;
    Step(session);
  }

  private static void Reserve() {
    var session = Start(true);
    var run = session.Party!;
    var combat = session.Scene.Combat!;
    combat.Player.Hp = 2;
    combat.Player.Ammo = 1;
    combat.Player.Cooldown = 50;
    Move(session, 1090);
    var first = combat.Player;
    Tap(session, Actions.NextMember);
    Require(combat.Player == first && run.Denied?.Contains("fit") == true, "Clearance refusal mutated the controller.");
    Move(session, 180);
    Tap(session, Actions.NextMember);
    int frozen = run.Members[0].Cooldown;
    Require(run.Active.Id == "rivet" && combat.Player.Hp == 13 && !combat.Allies.Any(), "Reserve instantiated with incorrect state.");
    for (int i = 0; i < 7; i++) Step(session);
    Require(run.Members[0].Cooldown == frozen, "Dormant cooldown advanced.");
    Tap(session, Actions.PreviousMember);
    Require(combat.Player.Hp == 2 && combat.Player.Ammo == 1 && combat.Player.Cooldown > 0, "Switch refilled a resource or lost recovery.");
  }

  private static SandboxSession Start(bool reserve = false) {
    var session = new SandboxSession(Read(reserve ? "party-reserve-game.json" : "party-game.json"));
    Step(session);
    return session;
  }

  private static void Step(SandboxSession session) => session.Advance(FixedStep.Seconds, Actions.None, Actions.None, true);

  private static void Tap(SandboxSession session, Actions action) {
    session.Advance(FixedStep.Seconds, Actions.None, action, true);
    Step(session);
  }

  private static void Travel() {
    var session = Start();
    var party = session.Party!;
    var rivet = party.Members[1];
    var body = rivet.Body!;
    body.Hp = 7;
    Move(session, 1490);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "party-hub" && rivet.Body == body && !rivet.Parked,
      "Reject exit changed live party state.");
    Move(session, 1770);
    Tap(session, Actions.Interact);
    long before = rivet.Ticks;
    Require(session.Scene.Combat is null && rivet.Parked && rivet.Body == body, "Park did not retain the original body.");
    Move(session, 105);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "party-hub" && rivet.Body == body && !rivet.Parked && rivet.Ticks <= before + 1,
      "Returning to the parked room duplicated or advanced the member.");
    Move(session, 2350);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "party-range" && rivet.Body != body && rivet.Hp == 7 &&
      session.Scene.Combat!.Allies.Count() == 2, $"Follow travel lost state or placement: {session.ExitError}");
  }
}
