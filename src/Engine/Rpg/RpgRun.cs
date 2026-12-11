namespace KPlat.Engine;

public sealed partial class RpgRun(RpgCatalog catalog) {
  private readonly RpgInventory shared = new(catalog);
  private readonly HashSet<string> claims = new(StringComparer.Ordinal);
  private readonly Dictionary<string, CharacterRun> equipment = new(StringComparer.Ordinal);
  public RpgCatalog Catalog { get; } = catalog;
  public int Currency { get; private set; }
  public string? Status { get; private set; }

  public RpgInventory Inventory() => Catalog.SharedInventory ? shared : new(Catalog);

  public bool CanGrant(CharacterRun character, RpgReward reward, PartyRun? party, SceneInstance? scene) =>
    Denial(character, reward, party, scene) is null;

  internal void Commit(CharacterRun character, RpgReward reward, PartyRun? party, string source, bool renewable = false, SceneInstance? scene = null) {
    if (!renewable && !claims.Add(source)) return;
    character.Rpg!.Inventory.Commit(reward.Items);
    Currency += reward.Currency;
    if (reward.Recruit is { } id) party!.Recruit(scene!, id);
    Award(character, reward.Experience, party, source, reward.Recipient);
  }

  public string? Denial(CharacterRun character, RpgReward reward, PartyRun? party, SceneInstance? scene) {
    if (!Catalog.Available || character.Rpg is not { Enabled: true } member || member.Run != this)
      return "RPG progression is unavailable for this member.";
    if (reward.Experience < 0 || reward.Experience > 0 && !Catalog.Experience)
      return "Experience rewards are unavailable.";
    if (reward.Items is not null || reward.Currency != 0) {
      if (!Catalog.Inventory) return "Inventory and currency are unavailable.";
      if ((long)Currency + reward.Currency < 0) return $"Insufficient {Catalog.CurrencyName}.";
      if ((long)Currency + reward.Currency > Catalog.CurrencyCap) return $"{Catalog.CurrencyName} balance is at its limit.";
      if (member.Inventory.Denial(reward.Items) is { } reason) return reason;
    }
    if (reward.Recruit is null) return null;
    if (!Catalog.Recruitment || party is null || scene is null) return "Recruitment is unavailable here.";
    return party.RecruitmentDenial(scene, reward.Recruit);
  }

  public bool Grant(CharacterRun character, RpgReward reward, PartyRun? party, SceneInstance? scene,
    string source, bool renewable = false) {
    if (!renewable && claims.Contains(source)) return false;
    if (Denial(character, reward, party, scene) is { } reason) {
      Status = $"{source}: {reason}";
      return false;
    }
    Commit(character, reward, party, source, renewable, scene);
    return true;
  }

  internal void Award(CharacterRun credited, int amount, PartyRun? party, string source, string recipient) {
    CharacterRun[] targets = recipient switch {
      "controlled" => [party?.Active.Character ?? credited],
      "active" or "recruited" when party is not null => party.Members
        .Where(m => m.Recruited && (recipient == "recruited" || !m.Downed && !m.Parked &&
          (m == party.Active || m.Body is { Alive: true })))
        .OrderBy(m => m.Id, StringComparer.Ordinal).Select(m => m.Character).ToArray(),
      _ => [credited]
    };
    targets = targets.Where(t => t.Rpg?.Run == this).ToArray();
    if (amount > 0 && targets.Length > 0)
      for (int i = 0; i < targets.Length; i++)
        targets[i].Rpg!.Gain(amount / targets.Length + (i < amount % targets.Length ? 1 : 0));
    Status = amount == 0 ? $"{source}: reward applied." :
      $"{source}: {amount} XP ({string.Join(", ", targets.Select((t, i) =>
        $"{party?.Members.FirstOrDefault(m => m.Character == t)?.Id ?? t.Id} +{amount / targets.Length + (i < amount % targets.Length ? 1 : 0)}"))})";
  }

  public CharacterRun? EquipmentOwner(string item) =>
    Catalog.SharedInventory && equipment.TryGetValue(item, out var owner) &&
    Catalog.Items?.GetValueOrDefault(item)?.Equipment is { } gear && owner.Loadout?.IsEquipped(gear) == true
      ? owner : null;

  public bool TransferEquipment(CharacterRun from, CharacterRun to, string item) {
    if (from == to || EquipmentOwner(item) != from || to.Rpg is not { Enabled: true } member ||
        member.Run != this || member.Inventory.Count(item) == 0 ||
        Catalog.Items?.GetValueOrDefault(item)?.Equipment is not { } gear || to.Loadout is not { } target) return false;
    target.BindRpg(member);
    if (!target.CanEquip(to.Form, gear)) return false;
    from.Loadout!.ToggleEquipment(from.Form, gear, true);
    target.ToggleEquipment(to.Form, gear, true);
    equipment[item] = to;
    return true;
  }

  public bool ToggleEquipment(CharacterRun character, string item) {
    if (!Catalog.Inventory || character.Rpg is not { Enabled: true } member || member.Run != this ||
        member.Inventory.Count(item) == 0 || Catalog.Items?.GetValueOrDefault(item)?.Equipment is not { } gear ||
        character.Loadout is not { } loadout) return false;
    loadout.BindRpg(member);
    if (!Catalog.SharedInventory) return loadout.ToggleEquipment(character.Form, gear, true);
    if (equipment.TryGetValue(item, out var owner) && owner != character && owner.Loadout?.IsEquipped(gear) == true) return false;
    if (!loadout.ToggleEquipment(character.Form, gear, true)) return false;
    if (loadout.IsEquipped(gear)) equipment[item] = character;
    else equipment.Remove(item);
    return true;
  }
}
