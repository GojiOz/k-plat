using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal static class AdventureView {
  private static readonly Color Panel = new(16, 27, 43, 255);
  private static readonly Color Highlight = new(43, 86, 113, 255);

  public static void Draw(SandboxSession session) {
    if (session.OpenShop is { } shop) DrawShop(session, shop);
    else if (session.JournalOpen) DrawJournal(session);
  }

  private static void DrawJournal(SandboxSession session) {
    DrawPanel("Quest journal");
    var ids = session.JournalIds;
    int index = session.AdventureSelection;
    string id = ids[index];
    var quest = session.Quests!.Catalog.Quests[id];
    DrawText($"{index + 1} / {ids.Length}    {session.QuestStatus(id).ToUpperInvariant()}", 155, 196, 22, Color.SkyBlue);
    DrawText(quest.Name, 155, 234, 32, Color.White);
    int y = 287;
    foreach (string line in Wrap(quest.Description, 1540, 23)) {
      DrawText(line, 155, y, 23, Color.LightGray);
      y += 27;
    }
    y += 24;
    int count = quest.Objectives.Count(o => session.QuestObjective(id, o));
    DrawText($"Objectives   {count}/{quest.Objectives.Count}", 155, y, 24, Color.SkyBlue);
    y += 37;
    foreach (var objective in quest.Objectives) {
      bool met = session.QuestObjective(id, objective);
      DrawText(met ? "[x]" : "[ ]", 155, y, 21, met ? Color.Green : Color.LightGray);
      DrawText(objective.Text, 203, y, 21, Color.White);
      y += 27;
    }
    DrawText("Up / Down  Select quest     Journal / Back  Close", 155, 956, 23, Color.LightGray);
  }

  private static void DrawPanel(string title) {
    DrawRectangle(0, 0, 1920, 1080, new Color(7, 13, 20, 192));
    DrawRectangle(110, 80, 1700, 928, Panel);
    DrawRectangleLines(110, 80, 1700, 928, Color.SkyBlue);
    DrawText(title, 155, 116, 44, Color.White);
  }

  private static void DrawShop(SandboxSession session, string shopId) {
    var shops = session.Shops!;
    var shop = shops.Catalog.Shops[shopId];
    var member = session.Character!.Rpg!;
    DrawPanel(shop.Name);
    DrawText($"{(session.Selling ? "SELL" : "BUY")}    Wallet: {member.Run.Currency} {member.Catalog.CurrencyName}",
      155, 193, 27, Color.SkyBlue);
    var ids = session.OfferIds;
    const int rows = 10;
    int first = Math.Clamp(session.AdventureSelection - rows + 1, 0, Math.Max(0, ids.Length - rows));
    for (int i = first; i < Math.Min(first + rows, ids.Length); i++) {
      string id = ids[i];
      var offer = shop.Offers[id];
      var item = member.Catalog.Items![offer.Item];
      var price = session.Selling ? offer.Sell : offer.Buy;
      int y = 260 + (i - first) * 52;
      bool selected = i == session.AdventureSelection;
      if (selected) DrawRectangle(145, y - 6, 1620, 44, Highlight);
      DrawText(item.Name, 160, y, 25, Color.White);
      DrawText(price is int value ? $"{value} each" : "Unavailable", 790, y, 25, Color.LightGray);
      DrawText($"Stock: {shops.Remaining(shopId, id)?.ToString() ?? (offer.Buy.HasValue ? "Unlimited" : "-")}", 1100, y, 25, Color.LightGray);
      DrawText($"Owned: {member.Inventory.Count(offer.Item)}", 1460, y, 25, Color.LightGray);
    }
    string selectedId = ids[session.AdventureSelection];
    var selectedOffer = shop.Offers[selectedId];
    int? unitPrice = session.Selling ? selectedOffer.Sell : selectedOffer.Buy;
    int quantity = session.ShopQuantity;
    DrawText($"Quantity: {quantity}    Total: {(unitPrice is int unit ? ((long)unit * quantity).ToString() : "-")}",
      155, 796, 25, Color.White);
    string? denial = shops.Denial(shopId, selectedId, session.Selling, quantity, session.Narrative!, session.World,
      session.Scene, session.Actor, session.Party);
    if (denial is not null) DrawText(denial, 155, 843, 24, Color.Gold);
    if (session.TradeFeedback is { } feedback) DrawText(feedback, 155, 891, 24, Color.SkyBlue);
    DrawText("Up / Down  Select    Left / Right  Quantity    Secondary  Buy / Sell    Confirm  Trade    Back  Close",
      155, 956, 23, Color.LightGray);
  }

  private static IEnumerable<string> Wrap(string text, int width, int size) {
    string line = "";
    foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
      string next = line.Length == 0 ? word : $"{line} {word}";
      if (line.Length > 0 && MeasureText(next, size) > width) {
        yield return line;
        line = word;
      } else line = next;
    }
    if (line.Length > 0) yield return line;
  }
}
