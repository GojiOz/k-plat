using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class VehicleChecks {
  public static (string, Action)[] All => [
    ("vehicle module absent in existing manifests and imported boarding is transactional", Boarding),
    ("vehicle powered flight drains its own pool and safely lands after depletion", Fuel),
    ("vehicle travel rejects, transfers and returns one exact lifetime", Travel),
    ("vehicle separate armor, firing reserve, destruction and safe ejection", Damage),
    ("vehicle pause, focus and F2 fresh run", Session),
    ("vehicle LOS, explicit policy overrides and forced safe form exit", Eligibility),
    ("vehicle lethal damage ejects once and renews the same placement", Destruction),
    ("vehicle moving one-way transport and explicit drop-through", Platform),
    ("vehicle leave exit parks the original entity in its source", Leave)
  ];
  private const string Yard = "vehicle-yard";
  private const string Bay = "vehicle-bay";
  private static readonly Box View = new(0, 0, 1920, 1080);
  private static SandboxContent Lab => Read("vehicle-game.json");

  private static void Boarding() {
    foreach (string manifest in new[] { "game.json", "character-game.json", "loadout-game.json" })
      Require(Read(manifest).Definitions.Values.All(s => s.Vehicles is null), "An existing game allocated vehicles.");
    var lab = Lab;
    var afar = Room(lab, Yard, new(150, 768));
    Tick(afar, Actions.Board);
    Require(afar.Vehicles!.Occupied is null, "Board teleported to a remote placement.");
    var room = Room(lab, Yard, new(562, 768));
    var combat = room.Combat!;
    var pilot = combat.Player;
    Tick(room, Actions.Board);
    var cart = room.Vehicles!.Occupied;
    Require(cart?.Definition.Body.Id == "cart" && combat.Controller == cart.Actor && combat.Player == pilot,
      $"Imported cart did not board: {room.Vehicles.Denied}");
    var cartMotor = cart!.Motor;
    for (int i = 0; i < 60 && cartMotor.Feet.X < 847; i++) Tick(room, held: Actions.Right);
    Require(cartMotor.Feet.X >= 847 && pilot.Motor.Feet == cart.Seat, "Motor or rider did not follow into tunnel.");
    Tick(room, Actions.Board);
    Require(room.Vehicles.Occupied == cart, "Dismount ignored the low ceiling.");
    for (int i = 0; i < 60 && cartMotor.Feet.X < 1015; i++) Tick(room, held: Actions.Right);
    Tick(room, Actions.Board);
    Require(room.Vehicles.Occupied is null && combat.Player == pilot && combat.Controller == pilot &&
      !pilot.Motor.Collider.Overlaps(cartMotor.Collider), $"Dismount failed at {cartMotor.Feet}: {room.Vehicles.Denied}");
  }

  private static void Damage() {
    var lab = Lab;
    var template = lab.CharacterTarget(Bay, "relay")!.Combat!;
    var hazard = lab.Enemies[Bay].Single() with {
      Feet = new Vector2(565, 768),
      Spec = lab.Enemies[Bay].Single().Spec with { Contact = 2, Attack = null }
    };
    var room = new SceneInstance(lab.Definitions[Bay]);
    var combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Bay], [], template with { Feet = new(477, 768) });
    room.BindCharacter(combat.Player.Motor, lab.CreateCharacter("relay"));
    Tick(room, Actions.Board);
    var rig = room.Vehicles!.Occupied!;
    Tick(room, Actions.Secondary);

    Require(rig.Actor.Ammo == 19 && combat.Projectiles.Any(p => p.Owner == rig.Actor.Spawn.Id),
      $"Rig ammo {rig.Actor.Ammo}, attack {rig.Actor.Attack?.Id}, projectiles {combat.Projectiles.Count}, feet {rig.Motor.Feet}");

    room = new(lab.Definitions[Bay]);
    combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Bay], [hazard], template with { Feet = new(475, 768) });
    room.BindCharacter(combat.Player.Motor, lab.CreateCharacter("relay"));
    Tick(room, Actions.Board);
    // A vehicle overlapping an enemy at board time must be rejected.
    Require(room.Vehicles!.Occupied is null, "Boarded into a live enemy.");
    room = new(lab.Definitions[Bay]);
    combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Bay], [hazard with { Feet = new(650, 768) }],
      template with { Feet = new(475, 768) });
    room.BindCharacter(combat.Player.Motor, lab.CreateCharacter("relay"));
    Tick(room, Actions.Board);
    rig = room.Vehicles!.Occupied!;
    float hp = combat.Player.Hp;
    for (int i = 0; i < 60 && rig.Actor.Hp == rig.Actor.MaxHp; i++) Tick(room, held: Actions.Right);
    Require(rig.Actor.Hp == rig.Actor.MaxHp - 2 && combat.Player.Hp == hp,
      "One contact should damage only armor.");
  }

  private static void Destruction() {
    var lab = Lab;
    var source = lab.Definitions[Bay];
    var rig = source.Vehicles!.Single();
    var room = new SceneInstance(new(source.Id, source.Bounds, source.Geometry, source.Entry,
      source.Combat, source.Environment, source.Physical, source.Traversal, source.Markers, source.Travel,
      [rig with { Body = rig.Body with { Policy = rig.Body.Policy with { Damage = "oneHit" } } }]));
    var form = lab.CharacterTarget(Bay, "relay")!.Combat!;
    var contact = lab.Enemies[Bay].Single() with {
      Feet = new Vector2(650, 768), Spec = lab.Enemies[Bay].Single().Spec with { Contact = 1, Attack = null }
    };
    var combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Bay], [contact], form with { Feet = new(475, 768) });
    room.BindCharacter(combat.Player.Motor, lab.CreateCharacter("relay"));
    Tick(room, Actions.Board);
    var vehicle = room.Vehicles!.Occupied!;
    for (int i = 0; i < 60 && vehicle.Actor.Alive; i++) Tick(room, held: Actions.Right);
    Require(!vehicle.Actor.Alive && room.Vehicles.Occupied is null && combat.Player.Alive && combat.Deaths == 0,
      "One-hit vehicle destruction did not eject a surviving pilot.");
    for (int i = 0; i < 30; i++) Tick(room, held: Actions.Left);
    for (int i = 0; i < 130; i++) Tick(room);
    Require(room.Vehicles.Vehicles.Single() == vehicle && vehicle.Lifetime == 2 && vehicle.Actor.Alive && combat.Deaths == 0,
      "Timed renewal duplicated a placement or counted a pilot death.");
  }

  private static void Eligibility() {
    var lab = Lab;
    var source = lab.Definitions[Yard];
    var cart = source.Vehicles!.Single(v => v.Body.Id == "cart");
    var policy = new VehiclePolicy(Enabled: true, Range: 32, Jump: true)
      .Apply(new(Enabled: false, Range: 0, Jump: false));
    Require(policy is { Enabled: false, Range: 0, Jump: false }, "Explicit false/zero did not override.");
    var target = lab.CharacterTarget(Yard, "relay")!.Combat!;
    var wall = new Shape("board-test-wall", new Box(592, 640, 1, 128), Surface.Solid);
    var blocked = new SceneInstance(new(Yard, source.Bounds, source.Geometry.Append(wall), source.Entry,
      source.Combat, traversal: source.Traversal, vehicles: [cart]));
    blocked.EnableCombat(lab.Catalog!, lab.CombatRules[Yard], [], target with { Feet = new(562, 768) });
    blocked.BindCharacter(blocked.Combat!.Player.Motor, lab.CreateCharacter("relay"));
    Tick(blocked, Actions.Board);
    Require(blocked.Vehicles!.Occupied is null && blocked.Vehicles.Denied == "Seat obstructed.",
      "A thin wall did not block a nearby seat.");
    var room = Room(lab, Yard, new(562, 768));
    var resources = new AbilityResources(new Dictionary<string, PoolSpec>(), new Dictionary<string, AbilitySpec>(), []);
    var pilot = new CharacterRun("relay", "relay", "overdrive",
      [new("relay"), new("overdrive", Duration: 1)], ["overdrive"], resources);
    var combat = room.Combat!;
    room.BindCharacter(combat.Player.Motor, pilot);
    Tick(room, Actions.Board);
    Require(room.Vehicles!.Occupied is not null, "Timed pilot form could not board.");
    pilot.Advance(true);
    Tick(room);
    var replacement = pilot.TickForm(room, combat.Player.Motor, Actions.None, id => lab.CharacterTarget(Yard, id));
    Require(room.Vehicles.Occupied is null && !pilot.PendingReturn && pilot.Form == "relay" &&
      replacement == combat.Player.Motor, "Expired form did not safely exit and revert.");
  }

  private static void Fuel() {
    var room = Room(Lab, Yard, new(1650, 768));
    Tick(room, Actions.Board);
    var skiff = room.Vehicles!.Occupied!;
    var fuel = skiff.Motor.LocalResources!;
    Tick(room, Actions.Jump, Actions.Jump);
    Tick(room, held: Actions.Traversal | Actions.Up);
    Require(fuel.Value("fuel") == 109 && skiff.Motor.Feet.Y < 768, $"Fuel {fuel.Value("fuel")} feet {skiff.Motor.Feet} mode {skiff.Motor.Locomotion?.Mode} rejection {fuel.Denied} grounded {skiff.Motor.Grounded}");
    for (int i = 0; i < 108; i++) Tick(room, held: Actions.Traversal | Actions.Up);
    Require(fuel.Value("fuel") == 1, "Flight ticks did not have an independent resource cost.");
    Tick(room, held: Actions.Traversal | Actions.Up);
    Tick(room, held: Actions.Traversal | Actions.Up);
    Require(fuel.Value("fuel") == 0 && skiff.Motor.Locomotion?.Mode != "flight",
      "Exhausted skiff retained powered flight.");
    for (int i = 0; i < 180; i++) Tick(room);
    Require(skiff.Motor.Grounded && fuel.Value("fuel") == 110, "Skiff did not land and refuel.");
  }

  private static void Leave() {
    var lab = Lab;
    var source = lab.Definitions[Bay];
    var rig = source.Vehicles!.Single();
    var bay = new SceneInstance(new(Bay, source.Bounds, source.Geometry, source.Entry, source.Combat,
      traversal: source.Traversal, markers: source.Markers, travel: source.Travel,
      vehicles: [rig with { Body = rig.Body with { Feet = new(2335, 768) } }])) { TravelEnabled = true };
    var form = lab.CharacterTarget(Bay, "relay")!;
    bay.EnableCombat(lab.Catalog!, lab.CombatRules[Bay], [], form.Combat! with { Feet = new(2248, 768) });
    bay.BindCharacter(bay.Combat!.Player.Motor, lab.CreateCharacter("relay"));
    Tick(bay, Actions.Board);
    var vehicle = bay.Vehicles!.Occupied!;
    Require(vehicle is not null, $"Rig did not board: {bay.Vehicles.Denied}");
    var yard = Room(lab, Yard, new(150, 768));
    var travel = new SceneTravel(lab.Rules.Travel);
    var destination = lab.CharacterTarget(Yard, "relay")!;
    Tick(bay, Actions.Interact);
    var arrived = travel.TryTravel(bay, bay.Combat.Player.Motor,
      (_, _) => new(yard, destination.Size, destination.Traversal, destination.Combat, destination.Physical));
    Require(arrived?.Scene == yard && bay.Vehicles.Occupied is null && bay.Vehicles.Vehicles.Single() == vehicle &&
      yard.Vehicles!.Occupied is null, $"Leave policy failed: {travel.Blocked}");
  }

  private static void Platform() {
    var lab = Lab;
    var source = lab.Definitions[Bay];
    var cart = lab.Definitions[Yard].Vehicles!.Single(v => v.Body.Id == "cart");
    var course = source.Combat! with {
      Checkpoints = [new("lift-test", new(1080, 650, 155, 107), 1320, 768)]
    };
    var room = new SceneInstance(new(Bay, source.Bounds, source.Geometry, source.Entry, course,
      source.Environment, source.Physical, source.Traversal, source.Markers, source.Travel,
      [cart with { Body = cart.Body with { Feet = new(1175, 757) } }]));
    var form = lab.CharacterTarget(Bay, "relay")!;
    room.EnableCombat(lab.Catalog!, lab.CombatRules[Bay], [], form.Combat! with { Feet = new(1082, 757) });
    room.BindCharacter(room.Combat!.Player.Motor, lab.CreateCharacter("relay"));
    Tick(room, Actions.Board);
    var motor = room.Vehicles!.Occupied?.Motor;
    Require(motor?.Support?.Id == "lift", $"Cart did not board on the lift: {room.Vehicles.Denied}");
    for (int i = 0; i < 25; i++) Tick(room);
    Require(motor!.Feet.Y < 740 && motor.Grounded, "Occupied vehicle did not move with one-way support.");
    Tick(room, Actions.Jump, Actions.Down | Actions.Jump);
    Require(!motor.Grounded && motor.IgnoredPlatformIds.Contains("lift"), "Cart could not drop through its lift.");
  }

  private static SandboxContent Read(string file) =>
    new(Path.Combine(AppContext.BaseDirectory, "content", file));

  private static void Require(bool success, string message) {
    if (!success) throw new InvalidOperationException(message);
  }

  private static SceneInstance Room(SandboxContent lab, string id, Vector2 feet) {
    var room = new SceneInstance(lab.Definitions[id]) { TravelEnabled = true };
    room.EnableCombat(lab.Catalog!, lab.CombatRules[id], lab.Enemies[id],
      lab.CharacterTarget(id, "relay")!.Combat! with { Feet = feet });
    room.BindCharacter(room.Combat!.Player.Motor, lab.CreateCharacter("relay"));
    return room;
  }

  private static void Session() {
    var session = new SandboxSession(Lab);
    session.Advance(FixedStep.Seconds, Actions.Transform, Actions.Transform, true);
    session.Advance(FixedStep.Seconds, Actions.None, Actions.None, true);
    int tick = session.Scene.Combat!.TickIndex;
    session.Advance(FixedStep.Seconds, Actions.Pause | Actions.Board, Actions.Pause | Actions.Board, true);
    session.Advance(FixedStep.Seconds, Actions.Board, Actions.None, false);
    Require(session.Scene.Combat.TickIndex == tick, "Pause or focus loss advanced the room.");
    session.Advance(FixedStep.Seconds, Actions.None, Actions.None, true);
    var old = session.Scene.Vehicles!.Vehicles[0];
    session.Advance(FixedStep.Seconds, Actions.Reset, Actions.Reset, true);
    Require(session.Scene.Vehicles!.Occupied is null && session.Scene.Vehicles.Vehicles[0] != old,
      "F2 reused the previous vehicle lifetime.");
  }

  private static void Tick(SceneInstance room, Actions pressed = Actions.None, Actions held = Actions.None) =>
    room.Combat!.Tick(new(), held, pressed, () => View);

  private static void Travel() {
    var lab = Lab;
    var yard = Room(lab, Yard, new(562, 768));
    var bay = Room(lab, Bay, new(155, 768));
    var travel = new SceneTravel(lab.Rules.Travel);
    var owner = yard.Combat!.Player;
    Tick(yard, Actions.Board);
    var cart = yard.Vehicles!.Occupied!;
    for (int i = 0; i < 250 && cart.Motor.Feet.X < 1745; i++) Tick(yard, held: Actions.Run | Actions.Right);
    Tick(yard, Actions.Interact, Actions.Down);
    Require(travel.TryTravel(yard, owner.Motor, Destination) is null && travel.Blocked?.Contains("Dismount") == true &&
      yard.Vehicles.Occupied == cart, $"Foot door at {cart.Motor.Feet}, blocked={travel.Blocked}, occupied={yard.Vehicles.Occupied?.Definition.Name}");
    for (int i = 0; i < 180 && cart.Motor.Feet.X < 2330; i++) Tick(yard, held: Actions.Right);
    Tick(yard, Actions.Interact, Actions.Down);
    Require(travel.TryTravel(yard, owner.Motor, (_, _) => null) is null && yard.Vehicles.Occupied == cart,
      "Unavailable destination mutated the source seat.");
    Tick(yard, Actions.Interact, Actions.Down);
    var visit = travel.TryTravel(yard, owner.Motor, Destination);
    Require(visit?.Scene == bay && bay.Vehicles!.Occupied == cart && !yard.Vehicles.Vehicles.Contains(cart),
      $"Transfer failed: {travel.Blocked}");
    for (int i = 0; i < 100 && cart.Motor.Feet.X > 119; i++) Tick(bay, held: Actions.Left);
    Tick(bay, Actions.Interact, Actions.Down);
    var returnTrip = travel.TryTravel(bay, bay.Combat!.Player.Motor, Destination);
    Require(returnTrip?.Scene == yard && yard.Vehicles.Occupied == cart &&
      !bay.Vehicles!.Vehicles.Contains(cart) && cart.Lifetime == 1, $"Return failed: {travel.Blocked}");

    var transfer = yard.Definition.Markers!.Exits.Single(e => e.Mounted == "transfer");
    var freshBay = Room(lab, Bay, new(155, 768));
    var form = lab.CharacterTarget(Bay, "relay")!;
    var rebuilt = travel.TryArrival(yard, returnTrip!.Actor, transfer,
      (_, _) => new(freshBay, form.Size, form.Traversal, form.Combat, form.Physical), new(Fresh: true));
    Require(rebuilt?.Scene == freshBay && freshBay.Vehicles!.Occupied == cart &&
      !yard.Vehicles.Vehicles.Contains(cart) && !bay.Vehicles!.Vehicles.Contains(cart) &&
      freshBay.Vehicles.Vehicles.Count(v => v.Origin == Yard) == 1,
      $"Fresh stage vehicle routing duplicated the original lifetime: {travel.Blocked}");

    TravelTarget Destination(string id, bool _) {
      var room = id == Yard ? yard : bay;
      var form = lab.CharacterTarget(id, "relay")!;
      return new(room, form.Size, form.Traversal, form.Combat, form.Physical);
    }
  }
}
