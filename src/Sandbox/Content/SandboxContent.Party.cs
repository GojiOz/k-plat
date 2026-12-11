using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public PartyCatalog? Party { get; private set; }
  public bool PartyEnabled => Party is not null && Rules.Party?.Enabled != false;

  public PartyRun CreateParty(LoadoutClaims claims, Action<SceneInstance, Motor, CharacterRun, FormTarget?> bind, RpgRun? rpg = null,
    string? testLeader = null, string? testForm = null) {
    var catalog = Party!;
    string leader = testLeader ?? catalog.Leader;
    HashSet<(string Scene, string Placement)> unlocks = [];
    var members = catalog.Members.Select(spec => new PartyMember(spec.Id, CreateCharacter(spec.Character, claims, unlocks, rpg, spec.Id == leader ? testForm : null),
      spec.Controllable, spec.Companion, (catalog.Characters?.GetValueOrDefault(spec.Character) ?? new()).Apply(spec.Policy), (!spec.Candidate || spec.Id == testLeader), spec.ReserveFallback)).ToArray();
    return new(Array.AsReadOnly(members), members.Single(m => m.Id == leader), catalog.Defeat,
      CharacterTarget, PartyPolicy, bind, catalog.MaxSize);
  }

  public PartyRules PartyPolicy(string scene) {
    var game = Rules.Party ?? new();
    var local = Scenes[scene].Rules?.Party ?? new();
    return new(game.Available, local.Enabled ?? game.Enabled, local.Travel ?? game.Travel,
      local.ShowHud ?? game.ShowHud, local.AllowSwitch ?? game.AllowSwitch,
      (game.BlockedMembers ?? []).Concat(local.BlockedMembers ?? []).ToArray(),
      (game.Companion ?? new()).Apply(local.Companion));
  }

  private void LoadParty(string path) {
    bool available = Rules.Party?.Available == true;
    CombatValidation.Require(available == (Manifest.Party is not null) && (!available || Characters is not null),
      $"{path}: party availability requires a party and character catalog.");
    if (available) {
      var catalog = Party = ContentJson.Read<PartyCatalog>(Resolve(path, Manifest.Party!));
      CombatValidation.Require(catalog.MaxSize is >= 1 and <= 8 && catalog.Members is { Length: > 0 } &&
        catalog.Members.Count(m => !m.Candidate) <= catalog.MaxSize && catalog.Defeat is "checkpoint" or "permanent" or "respawn",
        $"{path}: invalid party size or defeat policy.");
      HashSet<string> ids = new(StringComparer.Ordinal);
      foreach (var member in catalog.Members!) {
        CombatValidation.Id(member.Id);
        CombatValidation.Require(ids.Add(member.Id) && Characters!.Characters.ContainsKey(member.Character) &&
          (member.Controllable || member.Companion) && (!member.Candidate || Rpg is not null) &&
          (!member.ReserveFallback || member.Candidate && member.Controllable && member.Companion), $"{member.Id}: duplicate or invalid party member.");
        member.Policy?.Validate(member.Id);
      }
      CombatValidation.Require(catalog.Members.Any(m => m.Id == catalog.Leader && m.Controllable && !m.Candidate),
        $"{path}: leader must reference a controllable member.");
      foreach (var (id, patch) in catalog.Characters ?? []) {
        CombatValidation.Require(Characters!.Characters.ContainsKey(id), $"{id}: unknown companion character.");
        patch.Validate(id);
      }
    }

    ValidatePolicy(Rules.Party, "game");
    foreach (var (id, definition) in Definitions) {
      var local = Scenes[id].Rules?.Party;
      CombatValidation.Require(local?.Available is null, $"{id}: party availability is game-only.");
      ValidatePolicy(local, id);
      var markers = definition.Markers?.PartySpawns ?? [];
      CombatValidation.Require(available || markers.Count == 0 && definition.Markers?.Exits.Any(e => e.Party is not null) != true,
        $"{id}: party markers and exit policy require party availability.");
      if (Party is not { } party) continue;
      var members = party.Members.ToDictionary(m => m.Id, StringComparer.Ordinal);
      var scene = new SceneInstance(definition);
      var leader = members[party.Leader];
      if (id == Manifest.Entry) {
        var character = CreateCharacter(leader.Character);
        CombatValidation.Require(PartyPolicy(id).BlockedMembers?.Contains(leader.Id) != true &&
          CharacterTarget(id, character.Form) is not null, $"{id}: invalid initial party leader.");
      }
      HashSet<string> placed = new(StringComparer.Ordinal);
      List<Box> bodies = [];
      foreach (var marker in markers) {
        CombatValidation.Require(placed.Add(marker.Member) && members.TryGetValue(marker.Member, out _),
          $"{id}/{marker.Id}: duplicate or unknown party member.");
        marker.Policy?.Validate(marker.Id);
        CombatValidation.Require(marker.Entry is null || definition.Markers!.Entries.ContainsKey(marker.Entry),
          $"{id}/{marker.Id}: unknown companion entry.");

        var member = members[marker.Member];
        var character = CreateCharacter(member.Character);
        var target = CharacterTarget(id, character.Form);
        CombatValidation.Require(member.Companion && CombatRules[id].Enabled && target?.Combat is not null &&
          scene.SafeArrival(marker.Feet, target.Size), $"{id}/{marker.Id}: unsafe or incompatible companion placement.");
        Vector2 size = target!.Size;
        var body = new Box(marker.Feet.X - size.X / 2, marker.Feet.Y - size.Y, size.X, size.Y);
        CombatValidation.Require(!bodies.Any(b => b.Overlaps(body)) &&
          !Enemies[id].Any(a => body.Overlaps(new(a.Feet.X - a.Spec.Width / 2, a.Feet.Y - a.Spec.Height, a.Spec.Width, a.Spec.Height))),
          $"{id}/{marker.Id}: overlapping companion placement.");
        bodies.Add(body);
      }
    }

    void ValidatePolicy(PartyRules? policy, string id) {
      CombatValidation.Require(available || policy is null || policy is { Available: false, Enabled: null or false,
        Travel: null, ShowHud: null, AllowSwitch: null, BlockedMembers: null, Companion: null },
        $"{id}: party policy requires party availability.");
      CombatValidation.Require(policy?.Travel is null or "follow" or "park" or "reject" &&
        (policy?.BlockedMembers ?? []).Distinct().Count() == (policy?.BlockedMembers?.Length ?? 0) &&
        (policy?.BlockedMembers ?? []).All(member => Party?.Members.Any(m => m.Id == member) == true),
        $"{id}: invalid party travel policy or member restriction.");
      policy?.Companion?.Validate(id);
    }
  }
}
