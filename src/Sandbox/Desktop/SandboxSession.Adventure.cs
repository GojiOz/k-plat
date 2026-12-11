using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  public QuestRun? Quests => Narrative?.Quests;
  public ShopRun? Shops => Narrative?.Shops;
  public string? OpenShop { get; private set; }
  public bool JournalOpen { get; private set; }
  public int AdventureSelection { get; private set; }
  public int ShopQuantity { get; private set; } = 1;
  public bool Selling { get; private set; }
  public string? TradeFeedback { get; private set; }
  public string[] JournalIds => Quests?.Catalog.Quests.Keys.Order(StringComparer.Ordinal).ToArray() ?? [];
  public string[] OfferIds => OpenShop is { } id
    ? Shops!.Catalog.Shops[id].Offers.Keys.Order(StringComparer.Ordinal).ToArray() : [];

  private bool AdvanceAdventure(Actions command) {
    if (OpenShop is { } shop) {
      var input = gameplay.Consume().Pressed;
      if ((command & Actions.Pause) != 0 || (input & (Actions.Grab | Actions.Context)) != 0) {
        OpenShop = null;
        SuppressModalInput();
        return true;
      }
      var offers = OfferIds;
      int selected = Math.Clamp(AdventureSelection + Step(input, Actions.Down, Actions.Up), 0, offers.Length - 1);
      bool toggle = (input & Actions.Secondary) != 0;
      int change = Step(input, Actions.Right, Actions.Left);
      if (toggle) Selling = !Selling;
      if (toggle || AdventureSelection != selected) ShopQuantity = 1;
      if (toggle || AdventureSelection != selected || change != 0) TradeFeedback = null;
      AdventureSelection = selected;
      string offer = offers[selected];
      var row = Shops!.Catalog.Shops[shop].Offers[offer];
      var member = Character!.Rpg!;
      ShopQuantity = Math.Clamp(ShopQuantity + change, 1, member.Catalog.Items![row.Item].Stack);
      if ((input & (Actions.Jump | Actions.Interact)) != 0) {
        string? denial = Shops.Trade(shop, offer, Selling, ShopQuantity, Narrative!, World, Scene, Actor, Party);
        TradeFeedback = denial ?? (Selling ? $"Sold {ShopQuantity}." : $"Bought {ShopQuantity}.");
        if (denial is null) ObserveQuests(Scene, Actor);
      }
      return true;
    }
    bool journalCommand = (command & Actions.Journal) != 0;
    if (!JournalOpen) {
      if (!journalCommand || Quests?.Catalog.Journal != true || Paused || worldMode != "play" ||
          Scene.Combat is { Freeze: > 0 } or { GameOver: true } or { RespawnPending: true } ||
          movementRespawnPending || Actor.Beyond(Scene.Definition.Bounds)) return false;
      JournalOpen = true;
      AdventureSelection = 0;
      SuppressModalInput();
      return true;
    }
    var journalInput = gameplay.Consume().Pressed;
    if (journalCommand || (command & Actions.Pause) != 0 || (journalInput & (Actions.Grab | Actions.Context)) != 0) {
      JournalOpen = false;
      SuppressModalInput();
    } else {
      AdventureSelection = Math.Clamp(AdventureSelection + Step(journalInput, Actions.Down, Actions.Up), 0, JournalIds.Length - 1);
    }
    return true;
  }

  public bool QuestObjective(string quest, QuestObjective objective) =>
    Quests!.Objective(quest, objective, Narrative!, World, Scene, Actor, Party);

  public string QuestStatus(string quest) => Quests!.Status(quest, Narrative!, World, Scene, Actor, Party);

  private void ObserveQuests(SceneInstance scene, Motor actor) => Quests?.Observe(Narrative!, World, scene, actor, Party);

  private void StartShop(string id) {
    OpenShop = id;
    AdventureSelection = 0;
    ShopQuantity = 1;
    Selling = false;
    TradeFeedback = null;
    SuppressModalInput();
  }

  private void SuppressModalInput() {
    CancelInput();
    gameplay.SuppressHeld();
    commands.SuppressHeld();
    clock.Reset();
  }
}
