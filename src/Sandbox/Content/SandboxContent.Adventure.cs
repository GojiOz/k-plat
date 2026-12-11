using KPlat.Engine;
using static KPlat.Engine.CombatValidation;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public QuestCatalog? Quests { get; private set; }
  public ShopCatalog? Shops { get; private set; }
  public bool JournalEnabled => Quests is { Available: true, Journal: true };

  private void ReadAdventure(string manifest) {
    if (Manifest.Quests is { } quests) {
      Quests = ContentJson.Read<QuestCatalog>(Resolve(manifest, quests));
      Require(Quests.Quests is { Count: > 0 and <= 128 }, "Expected 1–128 quests.");
    }
    if (Manifest.Shops is { } shops) {
      Shops = ContentJson.Read<ShopCatalog>(Resolve(manifest, shops));
      Require(Shops.Shops is { Count: > 0 and <= 64 }, "Expected 1–64 shops.");
    }
  }

  private void ValidateAdventure() {
    if (Quests is { } quests) {
      Require(!quests.Journal || quests.Available, "Journal requires quest availability.");
      Require(quests.Flags?.Count is null or <= 128 && quests.Counters?.Count is null or <= 128,
        "Quest flag/counter declaration limit exceeded.");
      Require((World is null && Dialogue is null) || quests.Flags is null && quests.Counters is null,
        "Declare flags and counters in the world or dialogue catalog when present.");
      Unique(quests.Flags);
      Unique(quests.Counters);
      foreach (var (id, quest) in quests.Quests) {
        DialogueId(id);
        Label(quest.Name, 80);
        Label(quest.Description, 300);
        Require(quest.Objectives is { Count: > 0 and <= 16 }, $"'{id}' requires 1–16 objectives.");
        Unique(quest.Scenes);
        Require(quest.Scenes is null || quest.Scenes.Count > 0 && quest.Scenes.All(Definitions.ContainsKey),
          $"'{id}' has an invalid scene restriction.");
        Unique(quest.Objectives.Select(o => o.Id).ToArray());
        foreach (var objective in quest.Objectives) {
          DialogueId(objective.Id);
          Label(objective.Text, 120);
          Require(objective.Condition is not null, $"'{id}/{objective.Id}' requires a condition.");
          ValidateQuestCondition(quest, objective.Condition!, false);
        }
        if (quest.Prerequisite is { } prerequisite) ValidateQuestCondition(quest, prerequisite, true);
        ValidateGrant(World, quest.Reward);
      }
      Quests = quests.Freeze();
    }
    if (Shops is not { } shops) return;
    Require(Rpg is { Inventory: true } && (!shops.Available || Rpg.Available),
      "Shops require RPG inventory and currency.");
    foreach (var (id, shop) in shops.Shops) {
      DialogueId(id);
      Label(shop.Name, 80);
      Require(shop.Offers is { Count: > 0 and <= 64 }, $"'{id}' requires 1–64 offers.");
      foreach (var (key, offer) in shop.Offers) {
        DialogueId(key);
        var item = Rpg!.Items?.GetValueOrDefault(offer.Item ?? "");
        Require(item is not null && item.Category != "key" && (offer.Buy is not null || offer.Sell is not null) &&
          (offer.Buy is null || offer.Buy >= 0 && offer.Buy <= Rpg.CurrencyCap) &&
          (offer.Sell is null || item.Category != "equipment" && offer.Sell >= 0 && offer.Sell <= Rpg.CurrencyCap) &&
          (offer.Stock is null || offer.Buy is not null && offer.Stock is >= 0 and <= 1000000) &&
          (item.Category != "equipment" || offer.Stock.HasValue), $"'{id}/{key}' has invalid item, pricing or stock.");
        if (offer.Condition is { } condition) ValidateCondition(World, condition);
      }
    }
    Shops = shops.Freeze();
  }

  private void ValidateAdventureAction(AdventureAction? action, ProgressionGrant? grant, bool next) {
    if (action is null) return;
    DialogueId(action.Id ?? "");
    Require(grant is null && (action.Kind switch {
      "acceptQuest" or "turnInQuest" => Quests?.Quests.ContainsKey(action.Id!) == true,
      "startEvent" => !next && Events?.Sequences.ContainsKey(action.Id!) == true,
      "openShop" => !next && Shops?.Shops.ContainsKey(action.Id!) == true,
      _ => false
    }), $"Invalid dialogue action '{action.Kind}/{action.Id}'.");
  }

  private void ValidateQuestCondition(QuestDefinition quest, ProgressionCondition condition, bool prerequisite) {
    ValidateCondition(World, condition);
    foreach (var scene in quest.Scenes ?? Definitions.Keys.ToArray()) Local(condition, Definitions[scene]);
    Require(Allowed(condition), $"'{quest.Name}' has a recursive quest condition.");

    bool Allowed(ProgressionCondition c) =>
      c.Kind != "questObjective" && (c.Kind != "questStatus" || prerequisite && c.Status == "completed") &&
      (c.Terms?.All(Allowed) ?? true);
  }
}
