using System.Numerics;
using System.Text.Json.Nodes;
using KPlat.Engine;
using KPlat.Sandbox;

internal static class AdventureChecks {
  public static readonly (string, Action)[] All = [
    ("quests use standalone dialogue state, eligibility, latched visits and live flags", Standalone),
    ("Copperline quest/shop modal input, checked trades, durable roundtrip, retry and F2", Copperline),
    ("quest turn-in evaluates full inventory and commits cost, reward and choice together", InventoryTurnIn),
    ("quest and shop disabled catalogs and malformed content are validated", Validation)
  ];
  private static string Root => Path.Combine(AppContext.BaseDirectory, "content");

  private static void Choose(SandboxSession run, string id) {
    int index = Array.FindIndex(run.DialogueOptions.ToArray(), o => o.Choice.Id == id && o.Enabled);
    Require(index >= 0, $"Missing enabled choice '{id}'.");
    while (run.DialogueSelection < index) Step(run, Actions.Down);
    while (run.DialogueSelection > index) Step(run, Actions.Up);
    Step(run, Actions.Jump);
  }

  private static void Copperline() {
    var (content, run) = Open("copperline-errand");
    var member = run.Character!.Rpg!;
    Move(run, 1730);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-hub", "Quest gate opened before acceptance.");
    Move(run, 239);
    Desk(run);
    Choose(run, "shop");
    Require(run.OpenShop == "mara" && run.Dialogue is null, "Shop did not replace dialogue.");
    var feet = run.Actor.Feet;
    long ticks = run.World!.Ticks;
    Step(run, Actions.Down);
    Step(run, Actions.Jump);
    Require(run.TradeFeedback?.Contains("Insufficient") == true && run.Shops!.Remaining("mara", "salve") == 2,
      "Funds denial changed stock.");
    run.Advance(.25, Actions.Right | Actions.Primary, Actions.None, true);
    Require(run.World.Ticks == ticks && run.Actor.Feet == feet && member.Run.Currency == 0, "Shop advanced the world.");
    Require(run.Shops!.Trade("mara", "salve", false, 0, run.Narrative!, run.World, run.Scene, run.Actor, run.Party) is not null,
      "A zero quantity trade succeeded.");
    Step(run, Actions.Pause);

    Desk(run);
    Choose(run, "supplies");
    Finish(run);
    Desk(run);
    Choose(run, "accept");
    Finish(run);
    Require(run.QuestStatus("wind-survey") == "active", "Quest did not become active.");
    Step(run, Actions.Journal);
    ticks = run.World.Ticks;
    feet = run.Actor.Feet;
    run.Advance(.4, Actions.Right | Actions.Jump, Actions.None, true);
    Require(run.JournalOpen && run.World.Ticks == ticks && run.Actor.Feet == feet, "Journal advanced the world.");
    run.Advance(FixedStep.Seconds, Actions.Jump, Actions.Grab, true);
    run.Advance(FixedStep.Seconds, Actions.Jump, Actions.None, true);
    Require(!run.JournalOpen && run.Actor.Grounded, "Held jump escaped the journal.");

    Step(run);
    Desk(run);
    Choose(run, "shop");
    Step(run, Actions.Down);
    Step(run, Actions.Right);
    Step(run, Actions.Jump);
    Require(run.TradeFeedback?.Contains("Insufficient") == true && run.ShopQuantity == 2 &&
      run.Shops.Remaining("mara", "salve") == 2, "Quantity was not checked against funds.");
    Step(run, Actions.Left);
    Step(run, Actions.Jump);
    Require(member.Run.Currency == 2 && member.Inventory.Count("salve") == 1 && run.Shops.Remaining("mara", "salve") == 1,
      "Purchase did not commit exact balance, item and stock.");
    Step(run, Actions.Up);
    Step(run, Actions.Secondary);
    Step(run, Actions.Jump);
    Require(member.Run.Currency == 4 && member.Inventory.Count("ore") == 0 && run.Shops.Remaining("mara", "ore") is null,
      "Sale did not use the active pouch and authored price.");
    Step(run, Actions.Jump);
    Require(member.Run.Currency == 4 && run.TradeFeedback?.Contains("Insufficient") == true, "Sold an unowned item.");
    Step(run, Actions.Down);
    Step(run, Actions.Secondary);
    Step(run, Actions.Jump);
    Step(run, Actions.Jump);
    Require(member.Run.Currency == 1 && run.Shops.Remaining("mara", "salve") == 0 &&
      run.TradeFeedback?.Contains("stock") == true, "Finite stock allowed overselling.");
    Step(run, Actions.Grab);

    Move(run, 1730);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-path", "Accepted quest did not open the survey door.");
    Step(run);
    Move(run, 390);
    Require(run.Dialogue?.Conversation == "sensor", "Wind objective trigger did not activate.");
    Finish(run);
    Require(run.World.Counters.Contains("wind-readings=1") &&
      run.Quests!.CaptureSave().Achieved.SequenceEqual(["wind-survey/wind"]), "Instrument confirmation did not latch objective.");
    Move(run, 110);
    Step(run, Actions.Interact);
    Require(run.Scene.Definition.Id == "rpg-hub" && run.QuestStatus("wind-survey") == "active", "Missing live item requirement was ignored.");
    Move(run, 1235);
    Move(run, 239);
    Require(run.QuestStatus("wind-survey") == "ready", "Quest did not become ready after acquiring ore.");
    int xp = member.Experience;
    Desk(run, "ready");
    Choose(run, "submit");
    Finish(run);
    Require(run.QuestStatus("wind-survey") == "completed" && member.Inventory.Count("ore") == 0 &&
      member.Run.Currency == 9 && member.Experience == xp + 25 && run.World.Claimed("quest:wind-survey"),
      "Turn-in did not commit all progression once.");

    Move(run, 345);
    Step(run, Actions.Interact);
    var save = run.CaptureAdventure(run.PendingManualSave!);
    var temp = Directory.CreateTempSubdirectory("kplat-quest-shop-");
    try {
      var store = new SaveStore(temp.FullName, Root, "copperline-errand", "fixture");
      store.Write(1, new(SaveStore.AdventureSchema, "copperline-errand", "fixture", DateTimeOffset.UtcNow, "Station", null, save), false);
      var loadedSave = store.Read(1).Adventure!;
      var loaded = SandboxSession.RestoreAdventure(content, "both", loadedSave);
      var restored = loaded.Character!.Rpg!;
      Require(loaded.QuestStatus("wind-survey") == "completed" && loaded.Shops!.Remaining("mara", "salve") == 0 &&
        restored.Run.Currency == 9 && restored.Inventory.Count("salve") == 2 && restored.Experience == xp + 25,
        "Disk restore lost a durable value or replayed a reward.");
      Reject(() => SandboxSession.RestoreAdventure(content, "both", loadedSave with { ShopStock = new() { ["mara/salve"] = 3 } }));
      Reject(() => SandboxSession.RestoreAdventure(content, "both", loadedSave with {
        Quests = loadedSave.Quests! with { History = new() { ["wind-survey"] = "active" } }
      }));
      Move(loaded, 239);
      Desk(loaded);
      Require(loaded.DialogueOptions.All(o => o.Choice.Id != "submit") &&
        loaded.DialogueOptions.Any(o => o.Choice.Id == "results"), "Reload exposed repeat turn-in or hid the follow-up.");
      loaded.Dialogue!.Advance("submit", loaded.World, loaded.Scene, loaded.Actor, loaded.Party);
      Require(loaded.Dialogue.Denial is not null && restored.Run.Currency == 9, "Direct replay duplicated the reward.");
      Step(loaded, Actions.Grab);
      Desk(loaded);
      Choose(loaded, "shop");
      Step(loaded, Actions.Down);
      Step(loaded, Actions.Down);
      Step(loaded, Actions.Jump);
      Require(restored.Run.Currency == 3 && restored.Inventory.Count("treads") == 1 &&
        loaded.Shops!.Remaining("mara", "treads") == 0 && !loaded.Character.Loadout!.IsEquipped("rpg:treads"),
        "Compatible equipment purchase changed the wrong balance, stock, or slot.");
      Require(restored.Run.ToggleEquipment(loaded.Character, "treads"), "Purchased gear could not be equipped.");
      Step(loaded, Actions.Grab);
      Move(loaded, 2250);
      Step(loaded, Actions.Interact);
      Require(loaded.World!.StageId == "vault", "Fresh retry fixture did not enter the vault.");
      var room = loaded.Scene;
      Step(loaded, Actions.WorldRetry);
      Require(room != loaded.Scene && loaded.QuestStatus("wind-survey") == "completed" &&
        loaded.Shops!.Remaining("mara", "salve") == 0, "Fresh stage retry reset durable state.");
      Step(loaded, Actions.Reset);
      Require(loaded.QuestStatus("wind-survey") == "available" && loaded.Shops!.Remaining("mara", "salve") == 2 &&
        loaded.Character!.Rpg!.Run.Currency == 0, "F2 did not recreate quest, shop and RPG state.");
      Require(Open("dialogue").Session.Quests is null && Open("dialogue").Session.Shops is null &&
        new SandboxSession(content).QuestStatus("wind-survey") == "available", "State leaked across games or runs.");
    } finally {
      temp.Delete(true);
    }
  }

  private static void Desk(SandboxSession run, string? entry = null) {
    Step(run, Actions.Interact);
    if (entry is not null) Require(run.Dialogue?.Node == entry, $"Expected greeting '{entry}', got '{run.Dialogue?.Node}'.");
    for (int i = 0; i < 25 && run.Dialogue is not null &&
         (run.Dialogue.Node != "desk" || run.DialoguePage + 1 < DialogueView.PageCount(run.Dialogue.Line.Text)); i++)
      Step(run, Actions.Jump);
    Require(run.Dialogue?.Node == "desk", "Did not reach Mara's desk.");
  }

  private static void Finish(SandboxSession run) {
    for (int i = 0; i < 40 && run.Dialogue is not null; i++) Step(run, Actions.Jump);
    Require(run.Dialogue is null, "Conversation did not finish.");
  }

  private static void InventoryTurnIn() {
    var (_, run) = Open("copperline-errand");
    var character = run.Character!;
    var member = character.Rpg!;
    var purse = member.Run;
    var state = new QuestRun(new(new Dictionary<string, QuestDefinition> {
      ["pack"] = new("Pack", "Make room for a tonic.", [new("visit", "Visit the hub.", new("visit", "rpg-hub"), true)],
        Reward: new(Rpg: new(Experience: 10, Currency: -2, Items: new Dictionary<string, int> { ["ore"] = -1, ["tonic"] = 1 })))
    }));
    var shop = new ShopRun(new(new Dictionary<string, ShopDefinition> {
      ["pack"] = new("Pack", new Dictionary<string, ShopOffer> {
        ["salve"] = new("salve", Buy: 1, Stock: 2),
        ["gear"] = new("treads", Buy: 1, Sell: 1, Stock: 2),
        ["seal"] = new("seal", Sell: 1),
        ["cells"] = new("cells", Sell: 1)
      })
    }));
    var graph = Graph(new("acceptQuest", "pack"), new("turnInQuest", "pack"));
    var narrative = new NarrativeRun(graph, quests: state, shops: shop);
    Require(purse.Grant(character, new(Currency: 10, Items: new Dictionary<string, int> {
      ["ore"] = 2, ["cells"] = 1, ["treads"] = 1, ["seal"] = 1
    }), run.Party, run.Scene, "fill", true), "Could not fill pouch.");
    var dialogue = narrative.Start("board", null, run.Scene, run.Actor, run.Party)!;
    dialogue.Advance("accept", null, run.Scene, run.Actor, run.Party);
    Require(state.Status("pack", narrative, null, run.Scene, run.Actor, run.Party) == "ready", "Visit did not latch.");
    dialogue.Advance("submit", null, run.Scene, run.Actor, run.Party);
    Require(dialogue.Denial?.Contains("full") == true && dialogue.Node == "submit" && narrative.ChoiceCount == 1 &&
      purse.Currency == 10 && member.Experience == 0 && member.Inventory.Count("ore") == 2 && !narrative.Claimed("quest:pack"),
      "Denied turn-in committed part of the transaction.");
    string? Trade(string offer, bool sell) =>
      shop.Trade("pack", offer, sell, 1, narrative, null, run.Scene, run.Actor, run.Party);
    Require(Trade("salve", false)?.Contains("full") == true && shop.Remaining("pack", "salve") == 2 &&
      Trade("gear", false) is not null && Trade("gear", true) is not null && Trade("seal", true) is not null && purse.Currency == 10,
      "Invalid inventory trades changed wallet or stock.");
    Require(purse.Grant(character, new(Items: new Dictionary<string, int> { ["ore"] = -1 }),
      run.Party, run.Scene, "space", true), "Could not prepare slot-neutral turn-in.");
    dialogue.Advance("submit", null, run.Scene, run.Actor, run.Party);
    Require(dialogue.Ended && dialogue.Denial is null && narrative.ChoiceCount == 2 && narrative.Claimed("quest:pack") &&
      purse.Currency == 8 && member.Experience == 10 && member.Inventory.Count("ore") == 0 && member.Inventory.Count("tonic") == 1,
      "Final-slot calculation or reward commit was incorrect.");
    int cap = member.Catalog.CurrencyCap;
    Require(purse.Grant(character, new(Currency: cap - purse.Currency), run.Party, run.Scene, "cap", true),
      "Could not fill wallet.");
    Require(Trade("cells", true)?.Contains("limit") == true && purse.Currency == cap && member.Inventory.Count("cells") == 1,
      "Sale beyond the wallet cap consumed goods.");
  }

  private static DialogueCatalog Graph(AdventureAction accept, AdventureAction submit) =>
    new(new Dictionary<string, Conversation> {
      ["board"] = new([new("offer")], new Dictionary<string, DialogueNode> {
        ["offer"] = new("Offer", Choices: [new("accept", "Accept", "submit", Action: accept)]),
        ["submit"] = new("Submit", Choices: [new("submit", "Submit", Action: submit)])
      })
    });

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

  private static void Reject(Action action) {
    try {
      action();
    } catch (Exception error) when (error is InvalidDataException or InvalidOperationException) {
      return;
    }
    throw new Exception("Invalid adventure data was accepted.");
  }

  private static void Require(bool valid, string message) {
    if (!valid) throw new Exception(message);
  }

  private static void Standalone() {
    var (_, run) = Open("dialogue-walk");
    Require(run.Character is null && run.World is null && run.Scene.Combat is null, "Fixture has unrelated progression.");
    var quest = new QuestDefinition("Dock lamp", "Light the lamp and visit the dock.", [
      new("visit", "Visit dock", new("visit", "dock"), true),
      new("lit", "Keep the lamp lit", new("flag", "lamp"))
    ], Prerequisite: new("flag", "offered"), Scenes: ["dock"], Reward: new(Add: new Dictionary<string, int> { ["awards"] = 1 }));
    var quests = new QuestRun(new(new Dictionary<string, QuestDefinition> { ["lamp"] = quest }));
    var graph = Graph(new("acceptQuest", "lamp"), new("turnInQuest", "lamp"));
    var nodes = new Dictionary<string, DialogueNode>(graph.Conversations["board"].Nodes) {
      ["light"] = new("Light", Grant: new(Flags: new Dictionary<string, bool> { ["lamp"] = true, ["offered"] = true })),
      ["dark"] = new("Dark", Grant: new(Flags: new Dictionary<string, bool> { ["lamp"] = false })),
      ["relight"] = new("Relight", Grant: new(Flags: new Dictionary<string, bool> { ["lamp"] = true }))
    };
    var conversations = new Dictionary<string, Conversation>(graph.Conversations) {
      ["board"] = graph.Conversations["board"] with { Nodes = nodes },
      ["light"] = new([new("light")], nodes),
      ["dark"] = new([new("dark")], nodes),
      ["relight"] = new([new("relight")], nodes)
    };
    var story = new NarrativeRun(graph with { Conversations = conversations, Flags = ["lamp", "offered"], Counters = ["awards"] }, quests: quests);
    var dialogue = story.Start("board", null, run.Scene, run.Actor, null)!;
    dialogue.Advance("accept", null, run.Scene, run.Actor, null);
    Require(dialogue.Denial is not null && quests.CaptureSave().History.Count == 0, "Acceptance ignored prerequisite.");
    story.Start("light", null, run.Scene, run.Actor, null)!.Advance(null, null, run.Scene, run.Actor, null);
    dialogue.Advance("accept", null, run.Scene, run.Actor, null);
    Require(quests.Status("lamp", story, null, run.Scene, run.Actor, null) == "ready", "Pre-acceptance live flag was not counted.");
    story.Start("dark", null, run.Scene, run.Actor, null)!.Advance(null, null, run.Scene, run.Actor, null);
    Require(story.Evaluate(null, new("questObjective", "lamp", Objective: "visit"), run.Scene, run.Actor, null) &&
      quests.Status("lamp", story, null, run.Scene, run.Actor, null) == "active", "Live and latched objectives were conflated.");
    dialogue.Advance("submit", null, run.Scene, run.Actor, null);
    Require(dialogue.Denial is not null && story.ChoiceCount == 1, "Unready turn-in wrote choice history.");
    story.Start("relight", null, run.Scene, run.Actor, null)!.Advance(null, null, run.Scene, run.Actor, null);
    dialogue.Advance("submit", null, run.Scene, run.Actor, null);
    Require(quests.Completed("lamp") && story.CaptureSave().Counters["awards"] == 1 &&
      story.Claimed("quest:lamp"), "Non-RPG reward did not use narrative state.");
  }

  private static void Step(SandboxSession run, Actions action = Actions.None) =>
    run.Advance(FixedStep.Seconds, Actions.None, action, true);

  private static void Validation() {
    var temp = Directory.CreateTempSubdirectory("kplat-quests-content-");
    try {
      foreach (string path in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)) {
        string target = Path.Combine(temp.FullName, Path.GetRelativePath(Root, path));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
      }
      string manifest = Path.Combine(temp.FullName, "copperline-errand-game.json");
      string questPath = Path.Combine(temp.FullName, "quests", "errand.json");
      string shopPath = Path.Combine(temp.FullName, "shops", "station.json");
      var quests = JsonNode.Parse(File.ReadAllText(questPath))!;
      var shops = JsonNode.Parse(File.ReadAllText(shopPath))!;
      quests["available"] = false;
      quests["journal"] = false;
      shops["available"] = false;
      void Write() {
        File.WriteAllText(questPath, quests.ToJsonString());
        File.WriteAllText(shopPath, shops.ToJsonString());
      }
      SandboxContent Load() => new(manifest, temp.FullName);
      Write();
      var session = new SandboxSession(Load());
      Require(session.Quests is null && session.Shops is null, "Disabled catalogs created runtime state.");
      var objective = quests["quests"]!["wind-survey"]!["objectives"]![0]!;
      objective["condition"]!["id"] = "bad-counter-id";
      Write();
      Reject(() => Load());
      objective["condition"]!["id"] = "wind-readings";
      var offers = shops["shops"]!["mara"]!["offers"]!;
      offers["salve"]!["buy"] = -1;
      Write();
      Reject(() => Load());
      offers["salve"]!["buy"] = 3;
      offers["treads"]!["sell"] = 1;
      Write();
      Reject(() => Load());
      offers["treads"]!.AsObject().Remove("sell");
      offers["ore"]!["item"] = "seal";
      Write();
      Reject(() => Load());
    } finally {
      temp.Delete(true);
    }
  }
}
