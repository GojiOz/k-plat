using System.Numerics;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class RpgChecks {
  public static (string, Action)[] All => [
    ("RPG is optional, catalog data is strict even while suppressed", Validation),
    ("RPG automatic progression caps safely, without spendable points", Automatic),
    ("RPG imported inventory, allocation, learning, dormancy and recruited reserve", Adventure),
    ("RPG active recruitment uses safe placement and refuses a funded full party", ActiveRecruitment),
    ("RPG authored damage changes an actual defeat and spawns a typed item drop", Combat),
    ("RPG projectiles retain their XP recipient across reserve switches", ProjectileCredit),
    ("RPG menu clocks, focus and held input suppression", Menu),
    ("RPG imported boss, outcome, retry and defeat provenance", Vault)
  ];

  private static void ActiveRecruitment() {
    var session = Start();
    var run = session.Character!;
    var party = session.Party!;
    var beacon = party.Members.Single(m => m.Id == "beacon");
    Move(session, 1730);
    Tap(session, Actions.Interact);
    Move(session, 910);
    Tap(session, Actions.Interact);
    Require(!party.CanRecruit(session.Scene, "beacon"), "Active recruitment accepted a movement-only room.");
    Move(session, 110);
    Tap(session, Actions.Interact);
    Move(session, 670);
    Tap(session, Actions.Interact);
    Require(beacon.Recruited && beacon.Body is { Alive: true } &&
      !beacon.Body.Motor.Collider.Overlaps(session.Actor.Collider), "Safe active companion recruitment failed.");
    var state = run.Rpg!.Run;
    Require(state.Grant(run, new(Currency: 3), party, session.Scene, "test:currency"), "Funding setup failed.");
    Move(session, 485);
    Tap(session, Actions.Interact);
    Require(state.Currency == 5 && !party.Members.Single(m => m.Id == "rivet").Recruited &&
      !session.World!.Claimed("placement:rpg-hub/recruit-rivet"), "Full-party rejection spent currency or claimed the marker.");
  }

  private static void Adventure() {
    var session = Start();
    var run = session.Character!;
    var rpg = run.Rpg!;
    var party = session.Party!;
    var rivet = party.Members.Single(m => m.Id == "rivet");
    Move(session, 485);
    Tap(session, Actions.Interact);
    Require(!rivet.Recruited && !party.Eligible(session.Scene, rivet) && rpg.Run.Currency == 0,
      "An unfunded candidate joined or satisfied membership.");
    Move(session, 835);
    Require(rpg.Inventory.Count("salve") == 2, "Imported stackable pickup missing.");
    Move(session, 935);
    float originalSpeed = run.Tune(new()).WalkSpeed;
    Require(rpg.Run.ToggleEquipment(run, "treads") && run.Tune(new()).WalkSpeed > originalSpeed,
      "Equipment failed to affect actual movement tuning.");
    Move(session, 1035);
    Move(session, 1135);
    Move(session, 1235);
    Require(rpg.Inventory.UsedSlots == 4 && rpg.Inventory.Count("ore") == 0, "Distinct-slot limit did not reject the fifth item.");
    Move(session, 1730);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "rpg-path" && session.Scene.Combat is null, "Survey path wasn't entered.");
    Move(session, 910);
    Tap(session, Actions.Interact);
    Require(rpg.Level == 3 && rpg.Experience == 25 && rpg.Rank("grit") == 2 && rpg.AttributePoints == 4,
      "Multi-level gain or automatic rewards are incorrect.");
    Require(run.Resources.Max("flux") == 380 && run.Resources.Value("flux") < 380,
      "Derived pool capacity did not apply in a movement-only room or refilled on increase.");
    Require(!rpg.Allocate("ion") && rpg.SkillPoints == 2 &&
      !rpg.Learn(run, "ion") && rpg.AbilityPoints == 2, "Rejected prerequisites spent points.");
    Require(rpg.Allocate("drive") && rpg.Allocate("ion") && rpg.Learn(run, "ion") &&
      !rpg.Learn(run, "ion") && rpg.AbilityPoints == 1 && run.Loadout!.OwnsWeapon("power:ion"),
      "Learning did not use existing ownership or charged twice.");
    Move(session, 110);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "rpg-hub" && ReferenceEquals(session.Character, run),
      "Noncombat travel lost character identity.");
    var body = session.Scene.Combat!.Player;
    Require(body.MaxHp > body.Hp, "Derived HP refilled automatically.");
    Require(rpg.Use(run, "salve", body) && rpg.Inventory.Count("salve") == 1 && body.Hp == body.MaxHp &&
      !rpg.Use(run, "salve", body) && rpg.Inventory.Count("salve") == 1, "Healing did not commit atomically.");
    Move(session, 485);
    Tap(session, Actions.Interact);
    Require(rivet.Recruited && party.Eligible(session.Scene, rivet) && rpg.Run.Currency == 2, "Funded reserve join failed.");
    Tap(session, Actions.Interact);
    Require(rpg.Run.Currency == 2 && rivet.Character.Rpg!.Level == 2, "Repeated recruitment cost or reset state.");
    Require(!rpg.Run.ToggleEquipment(rivet.Character, "treads") &&
      rpg.Run.TransferEquipment(run, rivet.Character, "treads") &&
      !run.Loadout!.IsEquipped("rpg:treads") && rivet.Character.Loadout!.IsEquipped("rpg:treads"),
      "Shared unique equipment transfer did not preserve exclusive allocation.");
    Tap(session, Actions.NextMember);
    Require(session.Character == rivet.Character && rivet.Character.Rpg!.Inventory == rpg.Inventory, "Switch lost shared or per-member state.");
    Tap(session, Actions.Reset);
    Require(session.Character!.Rpg!.Level == 1 && session.Character.Rpg.Inventory.UsedSlots == 0 &&
      !session.Party!.Members.Single(m => m.Id == "rivet").Recruited, "F2 did not reset the RPG run.");
  }

  private static void Automatic() {
    var catalog = new RpgCatalog([0, 10, 25], Ranks: new Dictionary<string, RpgRank> {
      ["grit"] = new("Grit", Max: 2, Automatic: 1)
    });
    var state = new RpgRun(catalog);
    var run = new CharacterRun("solo", "base", "base", [new("base")], [], new(new Dictionary<string, PoolSpec>(),
      new Dictionary<string, AbilitySpec>(), [])) { Rpg = new(state, "solo") };
    Require(state.Grant(run, new(int.MaxValue), null, null, "solo") && run.Rpg.Level == 3 &&
      run.Rpg.Experience == 25 && run.Rpg.Rank("grit") == 2 && run.Rpg.AttributePoints == 0,
      "Automatic solo progression failed at cap.");
    Require(!state.Grant(run, new(1), null, null, "solo"), "Duplicate reward provenance was accepted.");
    Require(state.Grant(run, new(1), null, null, "renew", true) &&
      state.Grant(run, new(1), null, null, "renew", true), "Explicit renewal was denied.");
  }

  private static void Combat() {
    var session = Start();
    Move(session, 1730);
    Tap(session, Actions.Interact);
    Move(session, 910);
    Tap(session, Actions.Interact);
    var rpg = session.Character!.Rpg!;
    Require(rpg.Allocate("drive"), "Damage rank failed to allocate.");
    Move(session, 2260);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "rpg-field", "Field door failed to import.");
    var combat = session.Scene.Combat!;
    var sentry = combat.Spawns.Single().Actor!;
    Move(session, sentry.Motor.Feet.X - 73);
    Tap(session, Actions.Primary);
    for (int i = 0; i < 20 && sentry.Alive; i++) Step(session);
    Require(!sentry.Alive && rpg.Experience == 55,
      $"The damage rank did not turn one strike into a credited kill. Enemy HP {sentry.Hp}, XP {rpg.Experience}.");
    Require(combat.Freeze > 0, "The strike did not produce its authored hit stop.");
    Tap(session, Actions.RpgMenu);
    Require(!session.RpgOpen, "Hit stop admitted the sheet.");
    for (int i = 0; i < 10; i++) Step(session);
    var drop = session.Character.Loadout!.Drops("rpg-field").Single();
    Move(session, drop.Area.X + drop.Area.Width / 2);
    Require(rpg.Inventory.Count("ore") == 1 && rpg.Run.Currency == 7, "Typed enemy drop or defeat currency was not delivered.");
    session.Actor.Feet = new Vector2(session.Actor.Feet.X, 1200);
    Step(session);
    Require(combat.Deaths == 1 && rpg.Experience == 55 && rpg.Inventory.Count("ore") == 1 &&
      rpg.Rank("drive") == 1 && rpg.Run.Currency == 7, "Ordinary death discarded RPG ownership or XP.");
  }

  private static void Menu() {
    var session = Start();
    Tap(session, Actions.RpgMenu);
    Require(session.RpgOpen, "Sheet failed to open.");
    int ticks = session.Scene.Combat!.TickIndex;
    long stage = session.World!.Ticks;
    session.Advance(0.1, Actions.Jump, Actions.None, false);
    session.Advance(0.1, Actions.Jump, Actions.None, true);
    session.Advance(0.1, Actions.Jump, Actions.None, true);
    Require(session.Scene.Combat.TickIndex == ticks && session.World.Ticks == stage && session.RpgFeedback is null,
      "Menu/focus advanced state or processed a held edge.");
    session.Advance(FixedStep.Seconds, Actions.Jump, Actions.RpgMenu, true);
    Require(!session.RpgOpen && session.Scene.Combat.TickIndex == ticks, "Closing the sheet advanced an active tick.");
    session.Advance(FixedStep.Seconds, Actions.Jump, Actions.None, true);
    Require(session.Actor.Velocity.Y >= 0, "Menu close leaked a held jump.");
    Tap(session, Actions.Pause);
    ticks = session.Scene.Combat.TickIndex;
    Tap(session, Actions.RpgMenu);
    Require(!session.RpgOpen && session.Scene.Combat.TickIndex == ticks, "Pause admitted the sheet.");
  }

  private static void Move(SandboxSession session, float x) {
    session.Actor.Feet = new Vector2(x, 768);
    session.Actor.Velocity = Vector2.Zero;
    Step(session);
  }

  private static void ProjectileCredit() {
    var session = Start();
    Move(session, 1730);
    Tap(session, Actions.Interact);
    Move(session, 910);
    Tap(session, Actions.Interact);
    var shooter = session.Character!;
    var rpg = shooter.Rpg!;
    Require(rpg.Allocate("drive") && rpg.Allocate("drive"), "Damage points missing.");
    Move(session, 110);
    Tap(session, Actions.Interact);
    Move(session, 485);
    Tap(session, Actions.Interact);
    var reserve = session.Party!.Members.Single(m => m.Id == "rivet");
    Require(reserve.Recruited, "Could not recruit projectile test reserve.");
    Move(session, 1730);
    Tap(session, Actions.Interact);
    Move(session, 2260);
    Tap(session, Actions.Interact);
    var combat = session.Scene.Combat!;
    var sentry = combat.Spawns.Single().Actor!;
    Move(session, 430);
    Tap(session, Actions.Special);
    Require(combat.Projectiles.Any(), "No projectile was launched.");
    Tap(session, Actions.NextMember);
    Require(session.Character == reserve.Character && sentry.Alive, "The reserve switch missed the projectile window.");
    for (int i = 0; i < 60 && sentry.Alive; i++) Step(session);
    Require(!sentry.Alive && rpg.Experience == 55 && reserve.Character.Rpg!.Experience == 10,
      $"Projectile XP did not credit its launch member. Enemy HP {sentry.Hp}, source XP {rpg.Experience}.");
  }

  private static void Require(bool condition, string explanation) {
    if (!condition) throw new InvalidOperationException(explanation);
  }

  private static SandboxSession Start(string manifest = "rpg-game.json") =>
    new(new SandboxContent(Path.Combine(AppContext.BaseDirectory, "content", manifest)));

  private static void Step(SandboxSession session) => session.Advance(FixedStep.Seconds, Actions.None, Actions.None, true);

  private static void Tap(SandboxSession session, Actions action) {
    session.Advance(FixedStep.Seconds, Actions.None, action, true);
    Step(session);
  }

  private static void Validation() {
    Require(Start("world-game.json").Character?.Rpg is null, "World Lab unexpectedly has RPG state.");
    string source = Path.Combine(AppContext.BaseDirectory, "content");
    var directory = Directory.CreateTempSubdirectory("kplat-rpg-content-");
    try {
      foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
        string target = Path.Combine(directory.FullName, Path.GetRelativePath(source, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
      }
      string catalog = Path.Combine(directory.FullName, "rpg.json");
      string original = File.ReadAllText(catalog);
      File.WriteAllText(catalog, original.Replace("\"slots\": 4", "\"available\": false, \"slots\": 4"));
      var disabled = new SandboxSession(new SandboxContent(Path.Combine(directory.FullName, "rpg-game.json")));
      Tap(disabled, Actions.RpgMenu);
      Require(disabled.Character?.Rpg is null && !disabled.RpgOpen, "Unavailable catalog activated RPG.");
      File.WriteAllText(catalog, File.ReadAllText(catalog).Replace("\"slots\": 4", "\"slots\": -1"));
      try {
        _ = new SandboxContent(Path.Combine(directory.FullName, "rpg-game.json"));
        throw new InvalidOperationException("Invalid suppressed catalog passed validation.");
      } catch (InvalidDataException) { }
    } finally {
      directory.Delete(recursive: true);
    }
  }

  private static void Vault() {
    var session = Start();
    var rpg = session.Character!.Rpg!;
    var run = session.Character!;
    Require(rpg.Run.Grant(run, new(Items: new Dictionary<string, int> {
      ["salve"] = 1, ["treads"] = 1, ["cells"] = 1, ["tonic"] = 1
    }), session.Party, session.Scene, "test:full"), "Could not fill pouch.");
    Move(session, 2240);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "rpg-vault", "Vault stage didn't start.");
    var combat = session.Scene.Combat!;
    // The ordinary kill has a separate hit-path check in CombatChecks. Force the death here
    // to make this test independent of authored boss vulnerability windows.
    combat.Spawns.Single().Actor!.Hp = 0;
    Step(session);
    Require(rpg.Experience == 55 && combat.GoalOpen, "Boss XP was not applied.");
    Tap(session, Actions.WorldRetry);
    Require(rpg.Experience == 55 && session.Scene.Combat!.GoalOpen, "Fresh retry lost XP or revived a permanent defeat.");
    Move(session, 2160);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "rpg-vault" && session.World!.Result is null &&
      rpg.Experience == 55 && rpg.Run.Currency == 0, "A rejected outcome changed progression or moved rooms.");
    Require(rpg.Use(run, "tonic", session.Scene.Combat!.Player), "Tonic failed to clear an inventory slot.");
    Move(session, 2020);
    Move(session, 2160);
    Tap(session, Actions.Interact);
    Require(session.Scene.Definition.Id == "rpg-hub" && session.World!.Result?.Id == "seal" &&
      rpg.Experience == 70 && rpg.Inventory.Count("seal") == 1 && rpg.Run.Currency == 8,
      $"Named outcome failed to grant and return: {session.WorldError}");
  }
}
