namespace KPlat.Engine;

public sealed record CharacterSave(string Id, string Form, string Selected, int Remaining, int Cooldown, int Effect,
  string[] Forms, PlacementClaim[] Unlocks, ResourceSave Resources, LoadoutSave? Loadout, RpgMemberSave? Rpg);
public sealed record PlacementClaim(string Scene, string Id);

public sealed partial class CharacterRun {
  public CharacterSave CaptureSave(bool includeClaims = true) {
    if (PendingReturn) throw new InvalidOperationException("Finish returning to a usable form before saving.");
    return new(Id, Form, Selected, Remaining, Cooldown, Effect, [.. unlocked.Order()],
      includeClaims ? claimed.Select(c => new PlacementClaim(c.Scene, c.Placement)).ToArray() : [],
      Resources.CaptureSave(), Loadout?.CaptureSave(includeClaims), Rpg?.CaptureSave());
  }

  public void RestoreSave(CharacterSave save, Func<PlacementClaim, bool> valid, Func<PlacementClaim, bool> validLoot,
    Func<DropSave, Box?> dropAnchor, bool includeClaims = true) {
    SaveData.Check(save is not null && Id == save.Id && save.Form is not null && forms.ContainsKey(save.Form) &&
      save.Selected is not null && forms.ContainsKey(save.Selected) && (Rpg is null) == (save.Rpg is null) &&
      (Loadout is null) == (save.Loadout is null));
    SaveData.Set(unlocked, save.Forms, forms.ContainsKey);
    var policy = forms[save.Form];
    SaveData.Check(unlocked.Contains(BaseForm) && unlocked.Contains(save.Form) && save.Remaining >= 0 &&
      save.Remaining <= policy.Duration && (policy.Duration == 0 || save.Remaining > 0) &&
      save.Cooldown is >= 0 and <= 216001 && save.Effect >= 0 && save.Effect <= policy.Effect);
    CancelInput();
    returnReason = downgrade = null;
    Form = save.Form;
    Selected = save.Selected;
    Remaining = save.Remaining;
    Cooldown = save.Cooldown;
    Effect = save.Effect;
    SaveData.Check(save.Unlocks is not null && save.Unlocks.Length <= SaveData.Limit);
    if (includeClaims) claimed.Clear();
    else SaveData.Check(save.Unlocks.Length == 0);
    foreach (var claim in save.Unlocks)
      SaveData.Check(claim is not null && valid(claim) && claimed.Add((claim.Scene, claim.Id)));
    if (save.Rpg is { } rpg) Rpg!.RestoreSave(rpg, Resources);
    Resources.Configure(Rpg);
    Resources.RestoreSave(save.Resources);
    if (save.Loadout is { } loadout) {
      Loadout!.BindRpg(Rpg);
      Loadout.RestoreSave(loadout, includeClaims, Form, validLoot, dropAnchor);
    }
    if (!Available && Form != BaseForm || restrictedForms.Contains(Form)) ForceReturn("form restricted");
  }
}
