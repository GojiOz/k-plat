using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public CharacterCatalog? Characters { get; private set; }
  private readonly Dictionary<(string Scene, string Form), FormTarget> forms = [];
  private readonly Dictionary<string, Profile> characterProfiles = new(StringComparer.Ordinal);
  private readonly Dictionary<string, string> formArt = new(StringComparer.Ordinal);

  public string? CharacterArt(string form) => formArt.GetValueOrDefault(form);

  public bool CharacterFlag(string scene, Func<CharacterRules, bool?> field) =>
    field(Scenes[scene].Rules?.Characters ?? new()) ?? field(Rules.Characters ?? new()) ?? true;

  public IEnumerable<string> CharacterRestrictions(string scene, Func<CharacterRules, string[]?> field) =>
    (field(Rules.Characters ?? new()) ?? []).Concat(field(Scenes[scene].Rules?.Characters ?? new()) ?? []);

  public FormTarget? CharacterTarget(string scene, string form) => forms.GetValueOrDefault((scene, form));

  public CharacterRun CreateCharacter(string id, LoadoutClaims? claims = null,
    HashSet<(string Scene, string Placement)>? unlocks = null, RpgRun? rpg = null, string? testForm = null) {
    var catalog = Characters!;
    var spec = catalog.Characters[id];
    var definitions = spec.Forms.Select(form => catalog.Forms[form].Policy(form));
    var ids = AbilityIds(catalog, spec);
    var resources = new AbilityResources(spec.Pools ?? [],
      (catalog.Abilities ?? []).Where(p => ids.Contains(p.Key)).ToDictionary(),
      spec.UnlockedAbilities ?? []);
    int? Ammo(string form) {
      var authored = catalog.Forms[form];
      string? actor = authored.Actor ?? Profiles.Single(p => p.Id == authored.Profile).Actor;
      return actor is null ? null : Catalog?.Actors.GetValueOrDefault(actor)?.Ammo;
    }
    string start = testForm ?? spec.StartingForm ?? spec.BaseForm;
    return new(id, spec.BaseForm, start, definitions,
      (spec.UnlockedForms ?? []).Concat(testForm is null ? [] : [testForm]), resources,
      spec.RetainOnDeath, Ammo(start) ?? Ammo(spec.BaseForm), unlocks) {
      Rpg = rpg is null ? null : new(rpg, id),
      Loadout = Loadout is null ? null : new(Loadout, spec.Loadout,
        spec.Forms.ToDictionary(form => form, form => catalog.Forms[form].Loadout),
        spec.StartingWeapons ?? [], spec.StartingEquipment ?? [], claims)
    };
  }

  private static HashSet<string> AbilityIds(CharacterCatalog catalog, CharacterSpec spec) =>
    spec.Forms.SelectMany(id => (catalog.Forms[id].Actions?.Values.AsEnumerable() ?? [])
      .Concat(catalog.Forms[id].Activation is string activation ? [activation] : []))
      .Concat(spec.UnlockedAbilities ?? []).ToHashSet(StringComparer.Ordinal);

  public Profile FormProfile(string form) => characterProfiles[form];

  private void LoadCharacters(string manifestPath) {
    bool available = Rules.Characters?.Available == true;
    foreach (var (id, scene) in Scenes) {
      var rules = scene.Rules?.Characters;
      CombatValidation.Require(rules?.Available is null &&
        (available || rules?.Enabled != true && rules?.Abilities != true && Rules.Characters?.Enabled != true &&
          Rules.Characters?.Abilities != true), $"{id}: character availability is game-only.");
      CombatValidation.Require(Rules.Characters?.Abilities != false || rules?.Abilities != true,
        $"{id}: scene cannot enable game-disabled abilities.");
      CombatValidation.Require(available || Rules.Characters?.BlockedForms is null &&
        Rules.Characters?.BlockedAbilities is null && rules?.BlockedForms is null && rules?.BlockedAbilities is null &&
        Definitions[id].Markers?.Unlocks is not { Count: > 0 },
        $"{id}: unlock markers and restrictions require character availability.");
    }
    CombatValidation.Require(available == (Manifest.Characters is not null),
      $"{manifestPath}: a character catalog requires characters.available and vice versa.");
    if (!available) return;
    CombatSprites ??= CombatArtwork.Read(ArtPath, new([], [], []));
    string path = Resolve(manifestPath, Manifest.Characters!);
    try {
      var catalog = ContentJson.Read<CharacterCatalog>(path);
      Characters = catalog;
      CombatValidation.Require(catalog.Characters is { Count: > 0 } && catalog.Forms is { Count: > 0 } &&
        catalog.Protagonist is not null && catalog.Characters.ContainsKey(catalog.Protagonist), "Invalid protagonist or empty catalog.");
      if (catalog.Roster is { } roster)
        CombatValidation.Require(roster.Length > 0 && roster.Distinct().Count() == roster.Length &&
          roster.Contains(catalog.Protagonist) && roster.All(catalog.Characters.ContainsKey), "Invalid selection roster.");
      foreach (var (id, spec) in catalog.Characters) {
        CombatValidation.Id(id);
        CombatValidation.Require(!string.IsNullOrWhiteSpace(spec.Name) && spec.Forms is { Length: > 0 } &&
          spec.Forms.Distinct().Count() == spec.Forms.Length && spec.Forms.All(catalog.Forms.ContainsKey) &&
          spec.BaseForm is not null && spec.Forms.Contains(spec.BaseForm) &&
          (spec.UnlockedForms ?? []).All(spec.Forms.Contains) &&
          (spec.UnlockedForms ?? []).Distinct().Count() == (spec.UnlockedForms?.Length ?? 0) &&
          (spec.UnlockedAbilities ?? []).Distinct().Count() == (spec.UnlockedAbilities?.Length ?? 0) &&
          (spec.StartingForm is null || spec.StartingForm == spec.BaseForm || spec.UnlockedForms?.Contains(spec.StartingForm) == true),
          $"{id}: invalid form roster, unlocks or starting form.");
        if (spec.Portrait is { } portrait)
          CombatValidation.Require(CombatSprites?.GetValueOrDefault(portrait)?.Frames == 1, $"{id}: invalid portrait '{portrait}'.");
        foreach (var formId in spec.Forms) {
          var form = catalog.Forms[formId];
          CombatValidation.Require((form.From ?? []).All(spec.Forms.Contains) &&
            (form.Downgrade is null || form.Damage != "normal" && form.Downgrade != formId &&
              spec.Forms.Contains(form.Downgrade) && catalog.Forms[form.Downgrade].Downgrade != formId) &&
            (formId != spec.BaseForm || form.Duration == 0 && form.Damage == "normal" && !form.RevertOnDepletion),
            $"{id}/{formId}: invalid transition source or base form policy.");
        }
      }
      var referenced = catalog.Characters.Values.SelectMany(spec => AbilityIds(catalog, spec)).ToHashSet();
      foreach (var id in (catalog.Abilities ?? []).Keys)
        CombatValidation.Require(referenced.Contains(id), $"Unreferenced ability '{id}' cannot be validated against a character pool.");
      foreach (var (id, form) in catalog.Forms) {
        CombatValidation.Id(id);
        var profile = Profiles.SingleOrDefault(p => p.Id == form.Profile);
        CombatValidation.Require(profile is not null && !string.IsNullOrWhiteSpace(form.Name) &&
          catalog.Characters.Values.Any(c => c.Forms.Contains(id)) &&
          AbilityResources.ValidTicks(form.Duration) && AbilityResources.ValidTicks(form.Cooldown) &&
          AbilityResources.ValidTicks(form.Effect) && AbilityResources.ValidTicks(form.Startup) &&
          form.Iframes is >= 0 and <= 3600 && form.Damage is "normal" or "absorb" or "revert",
          $"{id}: invalid name, profile, form timing or damage.");
        var abilities = catalog.Abilities ?? [];
        foreach (var (action, ability) in form.Actions ?? [])
          CombatValidation.Require(action != AbilityAction.Transform && abilities.GetValueOrDefault(ability)?.Action == action,
            $"{id}: unknown or mismatched {action} ability '{ability}'.");
        if (form.Activation is { } activation)
          CombatValidation.Require(abilities.GetValueOrDefault(activation)?.Action == AbilityAction.Transform,
            $"{id}: unknown transform ability '{activation}'.");
        CombatValidation.Require((form.MeleeEnabled != false || form.Melee is null) &&
          (form.RangedEnabled != false || form.Shot is null && form.Charged is null), $"{id}: conflicting attack fields.");
        if (form.Movement is { } movement) RuleResolver.ValidateMovementPatch(movement);
        if (form.Traversal is { } traversal) TraversalSettings.Validate(traversal, id);
        CombatValidation.Require(form.Rules?.Damage is null, $"{id}: form rules cannot override the damage mode.");
        CombatRuleResolver.Actor(true, form.Rules, null);
        if (form.RevertOnDepletion)
          CombatValidation.Require(form.Actions?.ContainsKey(AbilityAction.Flight) == true, $"{id}: depletion reversion needs a flight ability.");
        var actorId = form.Actor ?? profile!.Actor;
        var actor = actorId is null ? null : Catalog?.Actors.GetValueOrDefault(actorId);
        CombatValidation.Require(actorId is null || actor is { Team: "player", Phases: null }, $"{id}: invalid player actor '{actorId}'.");
        var art = form.Art ?? actor?.Art;
        if (art is not null) {
          CombatValidation.Require(CombatSprites?.GetValueOrDefault(art)?.Frames == 3, $"{id}: invalid form sprite '{art}'.");
          formArt.Add(id, art);
        }
        var size = new Vector2(form.Width ?? actor?.Width ?? 44, form.Height ?? actor?.Height ?? 104);
        CombatValidation.Require(size.X is >= 1 and <= 512 && size.Y is >= 1 and <= 512, $"{id}: invalid collider.");
        _ = PhysicalSettings.Resolve(null, null, form.Physical);
        if (actor is null)
          CombatValidation.Require(form.Rules is null && form.Resistance is null && form.Hurt is null &&
            form.Melee is null && form.Shot is null && form.Charged is null, $"{id}: combat fields require an actor.");
        else {
          actor = actor with {
            Width = size.X, Height = size.Y, Hurt = form.Hurt ?? actor.Hurt, Art = art!,
            Melee = form.MeleeEnabled == false ? null : form.Melee ?? actor.Melee,
            AirMelee = form.MeleeEnabled == false ? null : actor.AirMelee,
            Shot = form.RangedEnabled == false ? null : form.Shot ?? actor.Shot,
            Charged = form.RangedEnabled == false ? null : form.Charged ?? actor.Charged,
            MeleeArt = form.Art is null ? actor.MeleeArt : null, ShotArt = form.Art is null ? actor.ShotArt : null,
            Resistance = form.Resistance ?? actor.Resistance
          };
          CombatValidation.Catalog(Catalog! with { Actors = new() { [id] = actor } });
        }
        characterProfiles.Add(id, profile! with { Id = id, Name = form.Name, Actor = actorId });

        foreach (var (scene, definition) in Definitions) {
          if (CombatRules[scene].Enabled && actor is null) continue;
          var patch = Scenes[scene];
          var settings = definition.Traversal?.Resolve(true, actor?.Traversal, profile!.Traversal,
            patch.TraversalPlayer, size.Y, form.Traversal);
          HasExoticArt |= settings?.UsesExoticTraversal == true;
          var physical = definition.Physical?.Actor(true, actor?.Physical, patch.PhysicalPlayer, form.Physical);
          CombatSpawn? spawn = null;
          var effectiveMovement = FormRules(scene, id).Movement;
          var policy = actor is null ? null : CombatRuleResolver.Actor(true, Rules.Combat?.Player,
            patch.Rules?.Combat?.Player, actor.Rules, patch.Player, form.Rules);
          if (CombatRules[scene].Enabled)
            spawn = new("player", definition.Entry, actor!, policy!, effectiveMovement, physical, settings);
          forms.Add((scene, id), new(size, settings, spawn, physical,
            policy is null ? null : policy.Damage == "oneHit" ? 1 : policy.Hp, policy?.Damage == "oneHit"));
          var probe = new SceneInstance(definition);
          if (spawn is not null) probe.EnableCombat(Catalog!, CombatRules[scene], Enemies[scene], spawn);
          ValidateEntries(probe, size, $"{scene}/{id}");
          foreach (var point in definition.Combat?.Checkpoints ?? [])
            ValidateRespawn(probe, new(point.X, point.Y), size, $"{scene}/{point.Id} ({id})", definition.Markers is not null);
          foreach (var (entry, feet) in definition.Markers?.Entries ?? new Dictionary<string, Vector2>())
            CombatValidation.Require(probe.SafeArrival(feet, size), $"{scene}/{entry}: occupied arrival for '{id}'.");
        }
      }
      foreach (var id in catalog.Characters.Keys) {
        var run = CreateCharacter(id);
        CombatValidation.Require(CharacterTarget(Manifest.Entry, run.Form) is not null &&
          CharacterTarget(Manifest.Entry, run.BaseForm) is not null &&
          !CharacterRestrictions(Manifest.Entry, r => r.BlockedForms).Contains(run.Form) &&
          (run.Form == run.BaseForm || CharacterFlag(Manifest.Entry, r => r.Enabled)),
          $"{id}: starting form cannot enter '{Manifest.Entry}'.");
      }
      foreach (var (scene, definition) in Definitions) {
        foreach (var id in CharacterRestrictions(scene, r => r.BlockedForms))
          CombatValidation.Require(catalog.Forms.ContainsKey(id) &&
            !catalog.Characters.Values.Any(c => c.BaseForm == id), $"{scene}: unknown or base form restriction '{id}'.");
        foreach (var exit in definition.Markers?.Exits ?? [])
          CombatValidation.Require(catalog.Characters.Values.Any(c => c.Forms.Any(form =>
              CharacterTarget(scene, form) is not null && CharacterTarget(exit.Scene, form) is not null &&
              CharacterTarget(exit.Scene, c.BaseForm) is not null &&
              !CharacterRestrictions(scene, r => r.BlockedForms).Contains(form) &&
              !CharacterRestrictions(exit.Scene, r => r.BlockedForms).Contains(form) &&
              (form == c.BaseForm || CharacterFlag(scene, r => r.Enabled) && CharacterFlag(exit.Scene, r => r.Enabled)))),
            $"{scene}/{exit.Id}: no mutually eligible character form.");
        foreach (var id in CharacterRestrictions(scene, r => r.BlockedAbilities))
          CombatValidation.Require(catalog.Abilities?.ContainsKey(id) == true, $"{scene}: unknown ability restriction '{id}'.");
        foreach (var marker in definition.Markers?.Unlocks ?? []) {
          bool form = marker.Change.Kind == UnlockKind.Form;
          CombatValidation.Require(CharacterFlag(scene, r => r.Enabled) &&
            (form ? catalog.Characters.Values.Any(c => c.BaseForm != marker.Change.Id && c.Forms.Contains(marker.Change.Id)) :
              Rules.Characters?.Abilities != false && CharacterFlag(scene, r => r.Abilities) &&
              catalog.Abilities?.ContainsKey(marker.Change.Id) == true),
            $"{Manifest.Scenes[scene]}/{marker.Id}: disabled unlock or unknown target '{marker.Change.Id}'.");
        }
      }
    } catch (Exception error) when (error is InvalidDataException or IOException) {
      throw new InvalidDataException($"{path}: {error.Message}", error);
    }
  }

  public ResolvedRules FormRules(string scene, string id, TuningPatch? session = null) {
    var form = Characters!.Forms[id];
    var profile = Profiles.Single(p => p.Id == form.Profile);
    var actor = Catalog?.Actors.GetValueOrDefault(form.Actor ?? profile.Actor ?? "");
    var patch = Scenes[scene];
    return RuleResolver.Resolve(Rules, patch.Rules ?? new(), actor?.Movement ?? new(), patch.Placement ?? new(),
      session, profile.Movement, form.Movement);
  }
}
