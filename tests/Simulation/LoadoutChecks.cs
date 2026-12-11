using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class LoadoutChecks {
  public static (string, Action)[] All => [
    ("loadout opt-out and authored triple changer", Content),
    ("weapon switching, charge cancellation, projectile snapshots and shared reserve", Weapons),
    ("pickup atomicity, fixed ticks, renewal and stacking", Effects),
    ("typed equipment compatibility and reserve capacity without a refill", Equipment),
    ("actual combat damage, invulnerability, tier downgrade and defeat drop", Damage),
    ("corridor travel, pause, focus and fresh run clocks", Travel),
    ("typed block reward and safe authored pickup transformation", Reward),
    ("invalid reserve, effect modifier and form compatibility references", Validation)
  ];

  private const string Foundry = "power-foundry";
  private static readonly Box View = new(0, 0, 1920, 1080);
  private static SandboxContent Lab => new(Path.Combine(AppContext.BaseDirectory, "content", "loadout-game.json"));

  private static void Check(bool result, string message) {
    if (!result) throw new InvalidOperationException(message);
  }

  private static void Content() {
    var lab = Lab;
    var original = new SandboxContent(Path.Combine(AppContext.BaseDirectory, "content", "character-game.json"));
    Check(original.CreateCharacter("relay").Loadout is null, "Opt-out allocated a loadout.");
    var owner = lab.CreateCharacter("relay");
    var items = owner.Loadout!;
    Check(items.Selected("relay") == "power:standard" && items.Compatible("wheels").SequenceEqual(["power:axle"]) &&
      items.Selected("kite") == "power:wing" && !items.Switching("kite"), "Incorrect form-specific loadout.");
    Check(lab.CharacterTarget(Foundry, "wheels")!.Size.Y < lab.CharacterTarget(Foundry, "relay")!.Size.Y &&
      lab.CharacterTarget(Foundry, "kite")!.Traversal!.Flight, "Demo forms lost physical distinctions.");
  }

  private static void Damage() {
    var lab = Lab;
    var template = lab.CreateCharacter("relay");
    var owner = new CharacterRun("relay", "relay", "overdrive",
      [new("relay"), new("bulwark"), new("overdrive", Damage: "revert", Downgrade: "bulwark")],
      ["bulwark", "overdrive"], template.Resources) { Loadout = template.Loadout };
    var definitions = lab.Definitions[Foundry];
    var sentry = lab.Enemies[Foundry].Single(s => s.Id == "foundry-turret");
    var target = lab.CharacterTarget(Foundry, "overdrive")!.Combat!;
    var contact = sentry with { Feet = target.Feet, Spec = sentry.Spec with { Contact = 2, Attack = null, DropPickup = null } };
    var room = new SceneInstance(definitions);
    var combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Foundry], [contact], target);
    room.BindCharacter(combat.Player.Motor, owner);
    combat.Tick(new(), Actions.None, Actions.None, () => View);
    Check(combat.Player.Hp == 4 && owner.PendingReturn, "Contact did not apply damage and queue a downgrade.");
    for (int i = 0; i < 45 && owner.PendingReturn; i++) {
      combat.Tick(new(), Actions.Right, Actions.None, () => View);
      owner.TickForm(room, combat.Player.Motor, Actions.None, id => lab.CharacterTarget(Foundry, id));
    }
    Check(owner.Form == "bulwark", $"Expected the previous tier, got {owner.Form}: {owner.Denied}");

    var demo = Lab;
    owner = demo.CreateCharacter("relay");
    target = demo.CharacterTarget(Foundry, "relay")!.Combat! with { Feet = new(705, 768) };
    var hazard = sentry with { Feet = target.Feet + new Vector2(92, 0), Spec = sentry.Spec with { Contact = 2, Attack = null } };
    room = new(demo.Definitions[Foundry]);
    combat = room.EnableCombat(demo.Catalog!, demo.CombatRules[Foundry], [hazard], target);
    room.BindCharacter(combat.Player.Motor, owner);
    var travel = new SceneTravel();
    travel.Tick(room, combat.Player.Motor, new(), Actions.None, Actions.None, Actions.None,
      (_, _) => View, (_, _) => null);
    Check(owner.Loadout!.ActiveEffects.Any(e => e.StartsWith("power:shield")), "Shield marker did not activate.");
    for (int i = 0; i < 15; i++) combat.Tick(new(), Actions.Right, Actions.None, () => View);
    Check(combat.Player.Hp == 6 && combat.Player.Hurtbox.Overlaps(combat.Spawns[0].Actor!.Hurtbox),
      "Shield did not protect against real contact damage.");
    for (int i = 0; i < 361; i++) owner.Advance(true);
    combat.Tick(new(), Actions.None, Actions.None, () => View);
    Check(combat.Player.Hp == 4, "Expired shield still blocked damage.");

    owner = demo.CreateCharacter("relay");
    target = demo.CharacterTarget(Foundry, "relay")!.Combat! with { Feet = new(1900, 768) };
    var victim = sentry with { Feet = new(1970, 768), Spec = sentry.Spec with {
      Contact = 0, Attack = null, Resistance = null
    }, Policy = sentry.Policy with { Hp = 1 } };
    room = new(demo.Definitions[Foundry]);
    combat = room.EnableCombat(demo.Catalog!, demo.CombatRules[Foundry], [victim], target);
    room.BindCharacter(combat.Player.Motor, owner);
    combat.Tick(new(), Actions.None, Actions.Special, () => View);
    for (int i = 0; i < 35; i++)
      travel.Tick(room, combat.Player.Motor, new(), Actions.Right, Actions.None, Actions.None, (_, _) => View, (_, _) => null);
    Check(combat.Spawns[0].Defeated && owner.Loadout!.Compatible("relay").Contains("power:ion"),
      "Defeated placement did not dispense its typed weapon pickup.");
  }

  private static void Effects() {
    var data = new LoadoutCatalog(
      Effects: new() { ["speed"] = new(new(Speed: 1.5f), 3, "timed", "stack", 2) },
      Pickups: new() { ["mix"] = new(Effect: "speed", Health: 1), ["speed"] = new(Effect: "speed", RenewTicks: 1) });
    var owner = new CharacterRun("test", "base", "base", [new("base")], [],
      new(new Dictionary<string, PoolSpec>(), new Dictionary<string, AbilitySpec>(), [])) {
      Loadout = new(data, null, new Dictionary<string, LoadoutPolicy?> { ["base"] = null }, [], [])
    };
    var feet = new Vector2(150, 300);
    var area = new Box(100, 200, 100, 100);
    var room = new SceneInstance(new("effects", new(0, 0, 900, 600),
      [new("floor", new(0, 300, 900, 300))], feet, markers: new("entry",
        new Dictionary<string, Vector2> { ["entry"] = feet }, [], new Dictionary<string, Box>(),
        LoadoutPickups: [new("failed", area, "mix"), new("repeat", area, "speed")])));
    var motor = room.Spawn(new(40, 70));
    room.BindCharacter(motor, owner);
    var travel = new SceneTravel();
    var items = owner.Loadout!;
    Tick();
    Check(items.AvailableAt("effects", "failed") && items.Modifiers("base").Speed == 1.5f,
      "A failed atomic pickup applied part of its payload.");
    owner.Advance(true);
    Tick();
    Check(items.Modifiers("base").Speed == 2.25f, "Renewable effect did not stack.");
    owner.Advance(true);
    Tick();
    Check(items.Modifiers("base").Speed == 2.25f, "Effect exceeded its stack cap.");
    for (int i = 0; i < 3; i++) owner.Advance(true);
    Check(items.Modifiers("base").Speed == 1, "Expiration did not restore authored movement.");

    void Tick() => travel.Tick(room, motor, new(), Actions.None, Actions.None, Actions.None,
      (_, _) => View, (_, _) => null);
  }

  private static void Equipment() {
    var lab = Lab;
    var owner = lab.CreateCharacter("relay");
    const string corridor = "power-corridor";
    var target = lab.CharacterTarget(corridor, "relay")!;
    var room = new SceneInstance(lab.Definitions[corridor]);
    Motor actor = room.Spawn(target.Size, new(725, 768), target.Traversal);
    room.BindCharacter(actor, owner, target.Physical);
    new SceneTravel().Tick(room, actor, new(), Actions.None, Actions.None, Actions.None, (_, _) => View, (_, _) => null);
    var items = owner.Loadout!;
    Check(items.Modifiers("relay").Resistance == 0.7f && items.Modifiers("wheels").Resistance == 1,
      "Equipment did not become dormant for the wheeled form.");
    Check(items.ReserveStatus("wheels") == "14/32", "Capacity bonus refilled the reserve.");
    for (int i = 0; i < 18; i++) room.TickMovement(actor, new(), Actions.Right, Actions.None);
    Select(owner, "wheels");
    actor = owner.TickForm(room, actor, Actions.Transform, id => lab.CharacterTarget(corridor, id));
    Check(owner.Form == "wheels" && items.ReserveStatus("wheels") == "14/24", $"Dormant equipment changed current ammo: {owner.Form}, {items.ReserveStatus("wheels")}, {owner.Denied}.");
    owner.Advance(actor.Grounded);
    owner.TickForm(room, actor, Actions.Transform, id => lab.CharacterTarget(corridor, id));
    Check(owner.Form == "relay" && items.ReserveStatus("wheels") == "14/32", "Reactivation refilled or lost equipment.");
  }

  private static void Reward() {
    var lab = Lab;
    var owner = lab.CreateCharacter("relay");
    var room = new SceneInstance(lab.Definitions[Foundry]);
    var target = lab.CharacterTarget(Foundry, "relay")!.Combat! with { Feet = new(863, 768) };
    var combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Foundry], [], target);
    room.BindCharacter(combat.Player.Motor, owner);
    var block = room.Environment!.Objects.Single(o => o.Definition.Spec.RewardPickup == "power:boots");
    for (int i = 0; i < 42; i++)
      combat.Tick(new(), Actions.Jump, i == 0 ? Actions.Jump : Actions.None, () => View);
    Check(block.Spent && owner.Loadout!.Modifiers("relay").Jump > 1, "Jump did not dispense the typed boots reward.");

    owner = lab.CreateCharacter("relay");
    owner.ChangeUnlock(new(UnlockKind.Form, "bulwark"));
    room = new(lab.Definitions[Foundry]);
    target = lab.CharacterTarget(Foundry, "bulwark")!.Combat! with { Feet = new(965, 768) };
    combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Foundry], [], target);
    var fixture = new CharacterRun("relay", "relay", "bulwark", [new("relay"), new("bulwark"),
      new("overdrive", From: ["bulwark"], Duration: 120, Downgrade: "bulwark")],
      ["bulwark"], owner.Resources) { Loadout = owner.Loadout };
    room.BindCharacter(combat.Player.Motor, fixture);
    var travel = new SceneTravel();
    var outcome = travel.Tick(room, combat.Player.Motor, new(), Actions.None, Actions.None, Actions.None,
      (_, _) => View, (_, _) => null, formTarget: id => lab.CharacterTarget(Foundry, id));
    Check(outcome.Replacement == combat.Player.Motor && fixture.Form == "overdrive" && fixture.Remaining == 120 &&
      !fixture.Loadout!.AvailableAt(Foundry, "tier"), "Successful pickup did not activate and claim the form atomically.");
  }

  private static void Select(CharacterRun owner, string form) {
    for (int i = 0; i < 5 && owner.Selected != form; i++) owner.SelectNext();
  }

  private static void Travel() {
    var lab = Lab;
    const string corridor = "power-corridor";
    var owner = lab.CreateCharacter("relay");
    var combatRoom = new SceneInstance(lab.Definitions[Foundry]);
    var target = lab.CharacterTarget(Foundry, "relay")!;
    var combat = combatRoom.EnableCombat(lab.Catalog!, lab.CombatRules[Foundry], [], target.Combat! with { Feet = new(115, 768) });
    combatRoom.BindCharacter(combat.Player.Motor, owner);
    var travel = new SceneTravel(lab.Rules.Travel);
    Tick(Actions.PreviousWeapon);
    Tick(Actions.Special);
    Check(owner.Loadout!.ReserveStatus("relay") == "13/24", "Test attack did not spend a round.");
    var hall = new SceneInstance(lab.Definitions[corridor]);
    var hallForm = lab.CharacterTarget(corridor, "relay")!;
    var arrival = travel.Tick(combatRoom, combat.Player.Motor, new(), Actions.None, Actions.Interact, Actions.None,
      (_, _) => View, (_, _) => new(hall, hallForm.Size, hallForm.Traversal, Physical: hallForm.Physical)).Arrival;
    Check(arrival?.Scene == hall && owner.Loadout.ReserveStatus("relay") == "13/24" &&
      travel.State?.LoadoutCooldown > 0, "Travel restored ammo or discarded recovery.");
    var rebuilt = new SceneInstance(lab.Definitions[Foundry]);
    var returned = rebuilt.EnableCombat(lab.Catalog!, lab.CombatRules[Foundry], [], target.Combat!);
    var actor = arrival!.Actor;
    for (int i = 0; i < 32; i++)
      hall.TickMovement(actor, new(), Actions.Right, Actions.None);
    var back = travel.Tick(hall, actor, new(), Actions.None, Actions.Interact, Actions.None,
      (_, _) => View, (_, _) => new(rebuilt, target.Size, target.Traversal, target.Combat, target.Physical)).Arrival;
    Check(back?.Scene == rebuilt && returned.Player.Cooldown > 0 && owner.Loadout.ReserveStatus("relay") == "13/24",
      "Returning from noncombat unlocked recovery, refilled ammo or failed to arrive.");

    var session = new SandboxSession(lab);
    Step(Actions.Transform);
    Step();
    for (int i = 0; i < 60 && !session.Character!.Loadout!.ActiveEffects.Any(); i++) Step(Actions.Right);
    var run = session.Character!;
    Check(run.Loadout!.ActiveEffects.Any(), "Could not reach the surge pickup.");
    var state = run.Loadout.Diagnostics.ToArray();
    Step(Actions.Pause);
    for (int i = 0; i < 15; i++) Step();
    Check(state.SequenceEqual(run.Loadout.Diagnostics), "Pause advanced a loadout clock.");
    Step(Actions.Pause);
    Step(focus: false);
    state = run.Loadout.Diagnostics.ToArray();
    for (int i = 0; i < 15; i++) Step(focus: false);
    Check(state.SequenceEqual(run.Loadout.Diagnostics), "Focus loss advanced a loadout clock.");
    Step();
    Step(Actions.Reset);
    Check(session.Character != run && !session.Character!.Loadout!.ActiveEffects.Any() &&
      session.Character.Loadout.AvailableAt(corridor, "surge"), "F2 retained loadout effects or claims.");

    void Tick(Actions pressed) => combat.Tick(new(), Actions.None, pressed, () => View);
    void Step(Actions held = Actions.None, bool focus = true) =>
      session.Advance(FixedStep.Seconds, held, Actions.None, focus);
  }

  private static void Validation() {
    string source = Path.Combine(AppContext.BaseDirectory, "content");
    string root = Path.Combine(Path.GetTempPath(), $"kplat-loadout-{Guid.NewGuid():N}");
    try {
      foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
        string target = Path.Combine(root, Path.GetRelativePath(source, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
      }
      string catalog = Path.Combine(root, "loadout-catalog.json");
      string original = File.ReadAllText(catalog);
      Reject(catalog, original.Replace(@"""reserve"": ""power:cells""", @"""reserve"": ""power:missing""", StringComparison.Ordinal), "power:rapid");
      Reject(catalog, original.Replace(@"""speed"": 1.4", @"""speed"": 99", StringComparison.Ordinal), "power:surge");
      File.WriteAllText(catalog, original);
      string characters = Path.Combine(root, "loadout-characters.json");
      Reject(characters, File.ReadAllText(characters).Replace(@"""default"": ""power:axle""", @"""default"": ""power:standard""", StringComparison.Ordinal),
        "incompatible");
    } finally {
      if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    void Reject(string path, string content, string message) {
      File.WriteAllText(path, content);
      try {
        _ = new SandboxContent(Path.Combine(root, "loadout-game.json"));
        throw new InvalidOperationException("Invalid loadout definition was accepted.");
      } catch (InvalidDataException error) {
        Check(error.Message.Contains(message, StringComparison.Ordinal), error.Message);
      }
    }
  }

  private static void Weapons() {
    var lab = Lab;
    var owner = lab.CreateCharacter("relay");
    var room = new SceneInstance(lab.Definitions[Foundry]);
    var combat = room.EnableCombat(lab.Catalog!, lab.CombatRules[Foundry], [], lab.CharacterTarget(Foundry, "relay")!.Combat!);
    room.BindCharacter(combat.Player.Motor, owner);
    var items = owner.Loadout!;
    Tick(Actions.Special);
    Check(combat.Projectiles.Single().Move.DamageType == "bolt" && combat.Player.Ammo == 24,
      "Unlimited shot spent legacy ammo or missed its projectile.");
    Tick(Actions.PreviousWeapon);
    Check(items.Selected("relay") == "power:rapid" && combat.Projectiles.Single().Move.Damage == 1,
      "Switch changed an existing projectile.");
    Tick(Actions.Special);
    Check(items.ReserveStatus("relay") == "14/24", "Switch bypassed attack recovery.");
    for (int i = 0; i < 20; i++) Tick();
    Tick(Actions.Secondary, Actions.Secondary);
    for (int i = 0; i < 25; i++) Tick(held: Actions.Secondary);
    Check(combat.Player.Charge == 24, "Charge did not build.");
    Tick(Actions.NextWeapon, released: Actions.Secondary);
    Check(combat.Player.Charge == 0 && combat.Player.Attack is null &&
      items.ReserveStatus("wheels") == "14/24", "Switch released charge or spent resources.");
    Tick(Actions.PreviousWeapon);
    Tick(Actions.Secondary, Actions.Secondary);
    for (int i = 0; i < 25; i++) Tick(held: Actions.Secondary);
    Tick(released: Actions.Secondary);
    Check(combat.Player.Attack?.Id == "power-shot" && items.ReserveStatus("wheels") == "12/24" &&
      owner.Resources.Value("flux") == 177 && combat.Player.Ammo == 24, "Charged attack cost was incorrect.");
    owner.Death();
    Check(items.ReserveStatus("wheels") == "12/24", "Death silently refilled a shared reserve.");

    void Tick(Actions pressed = Actions.None, Actions held = Actions.None, Actions released = Actions.None) =>
      combat.Tick(new(), held, pressed, () => View, released);
  }
}
