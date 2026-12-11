using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  private readonly Dictionary<string, RoomSave> savedRooms = new(StringComparer.Ordinal);
  private readonly HashSet<string> overlapSaves = new(StringComparer.Ordinal);
  private SavePoint? autoEvent;
  private string? overlapScene;
  private long runTicks;
  private bool restoringSave;

  public string SavePolicy { get; }
  public string? SaveStatus { get; set; }
  public string? LastSaveLocation { get; set; }
  public SavePoint? PendingManualSave { get; private set; }
  public Action<SavePoint>? Autosave { get; set; }
  public IEnumerable<SavePoint> SavePoints => (Scene.Definition.Markers?.SavePoints ?? [])
    .Where(p => p.Trigger == "interact" ? SandboxContent.ManualSave(SavePolicy) : SandboxContent.AutomaticSave(SavePolicy));
  public SavePoint? ManualPoint => SavePoints.Where(p => p.Trigger == "interact" && p.Area.Overlaps(Controller.Collider))
    .OrderBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();

  private bool AllowsSave(SavePoint point) => point.Condition is null ||
    World?.Check(point.Condition, Scene, Actor, Party) == true;

  public AdventureSave CaptureAdventure(SavePoint point) {
    if (Event is not null) throw new InvalidOperationException("Finish the event before saving.");
    if (!SavePoints.Contains(point) || !AllowsSave(point))
      throw new InvalidOperationException("This save point is unavailable or its requirement is unmet.");
    if (Dialogue is not null || JournalOpen || OpenShop is not null || SelectingCharacter || patch is not null || zoom is not null || movementRespawnPending ||
        Scene.Combat is { RespawnPending: true } or { GameOver: true } or { Player.Hp: <= 0 } ||
        Scene.Vehicles?.Occupied is not null || Scene.Physical?.Carried is not null || Scene.Physical?.Grip is not null ||
        Actor.GravitySign < 0 || Actor.Locomotion?.Exotic.BlocksPhysical == true || Actor.Beyond(Scene.Definition.Bounds) ||
        (point.Trigger is "interact" or "overlap" && (!Actor.Grounded || Actor.IsCrouched || Actor.Locomotion?.Mode is not (null or "normal") ||
          !point.Area.Overlaps(Actor.Collider))))
      throw new InvalidOperationException("Save requires a safe standing body. Release attachments and finish any recovery.");
    if (worldMode is not ("play" or "map" or "results"))
      throw new InvalidOperationException("This world screen has no supported resume context.");
    var rooms = new Dictionary<string, RoomSave>(savedRooms, StringComparer.Ordinal);
    foreach (var (id, room) in sceneCache) rooms[id] = room.CaptureSave();
    rooms[sceneId] = Scene.CaptureSave();
    var members = SaveMembers();
    var rpg = Character?.Rpg?.Run;
    return new(sceneId, point.Id, point.Entry, Profile.Id, runTicks, solo is { } single ? CanonicalizeLoot(single.CaptureSave()) : null,
      Party is { } party ? CaptureParty(party) : null,
      rpg?.CaptureSave(run => members.Single(m => m.Value == run).Key), World?.CaptureSave(),
      travel.CaptureSave(), Scene.Combat?.CaptureSave(travel.State), Actor.LocalResources?.CaptureSave(), rooms.Values.OrderBy(r => r.Scene, StringComparer.Ordinal).ToArray(),
      [.. pendingRebuild.Order()], worldMode == "map" ? WorldRegionId : worldMode == "results" ? resultRegion : null, Narrative?.CaptureSave(),
      Quests?.CaptureSave(), Shops?.CaptureSave(), EventHistory?.CaptureSave());
  }

  public void ClearManualSave() => PendingManualSave = null;

  private void EvaluateSaveTick(SavePoint? manual, bool overlap) {
    if (overlapScene != sceneId) {
      overlapSaves.Clear();
      overlapScene = sceneId;
    }
    if (manual is not null && ManualPoint == manual) {
      if (AllowsSave(manual)) PendingManualSave = manual;
      else SaveStatus = $"{manual.Title} is locked.";
    }
    if (overlap) {
      var inside = SavePoints.Where(p => p.Trigger == "overlap" && p.Area.Overlaps(Actor.Collider)).ToArray();
      overlapSaves.RemoveWhere(id => !inside.Any(p => p.Id == id));
      foreach (var point in inside.OrderBy(p => p.Id, StringComparer.Ordinal))
        if (overlapSaves.Add(point.Id) && travel.Blocked is null && AllowsSave(point)) autoEvent ??= point;
    }
    var automatic = autoEvent;
    autoEvent = null;
    if (automatic is not null) Autosave?.Invoke(automatic);
  }

  private void QueueAuto(string trigger, string value) {
    var point = SavePoints.Where(p => p.Trigger == trigger && p.Event == value && AllowsSave(p))
      .OrderBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
    if (point is not null) autoEvent = point;
  }

  public static SandboxSession RestoreAdventure(SandboxContent content, string policy, AdventureSave state) {
    RequireSave(state is not null && state.Scene is not null && content.Definitions.ContainsKey(state.Scene) &&
      state.ActiveTicks is >= 0 and <= 10000000000L && state.Rooms is not null &&
      state.Rooms.Length <= content.Definitions.Count && state.PendingRebuild is not null && state.Travel is not null);
    var candidate = new SandboxSession(content, policy, true) { sceneId = state.Scene, entryId = state.Entry, restoringSave = true };
    var definition = content.Definitions[state.Scene];
    var point = definition.Markers?.SavePoints?.SingleOrDefault(p => p.Id == state.Point && p.Entry == state.Entry);
    RequireSave(point is not null && (point.Trigger == "interact" ? SandboxContent.ManualSave(policy) :
      SandboxContent.AutomaticSave(policy)) && SceneTravel.TryEntry(definition, state.Entry, out _));
    SceneTravel.TryEntry(definition, state.Entry, out var feet);

    if (content.Characters is { } characters) {
      string protagonist = state.Character?.Id ?? characters.Protagonist;
      RequireSave(protagonist is not null && (protagonist == characters.Protagonist || characters.Roster?.Contains(protagonist) == true));
      candidate.CreateIdentities(protagonist);
    }
    RequireSave((state.Party is null) == (candidate.Party is null) && (state.Character is null) == (candidate.solo is null));
    candidate.ResetWorld(restoring: true);
    RequireSave((candidate.World is null) == (state.World is null));
    RequireSave((state.Narrative is null) == (candidate.Narrative is null));
    RequireSave((state.Quests is null) == (candidate.Quests is null) &&
      (state.ShopStock is null) == (candidate.Shops is null));
    candidate.Quests?.RestoreSave(state.Quests!);
    candidate.Shops?.RestoreSave(state.ShopStock!);
    RequireSave((state.Events is null) == (candidate.EventHistory is null));
    candidate.EventHistory?.RestoreSave(state.Events!, id => content.Events!.Sequences.ContainsKey(id),
      candidate.EventPlacementSequence, id => candidate.EventGrant(id) is not null);
    candidate.Narrative?.RestoreSave(state.Narrative!, candidate.World is not null);
    candidate.World?.RestoreSave(state.World!, (id, entry) => content.Definitions.TryGetValue(id, out var room) &&
      SceneTravel.TryEntry(room, entry, out _), candidate.ValidWorldClaim);
    if (candidate.Party is { } roster) {
      RequireSave(content.PartyPolicy(state.Scene).BlockedMembers?.Contains(state.Party!.Leader) != true);
      var leader = roster.Members.FirstOrDefault(m => m.Id == state.Party!.Leader);
      RequireSave(leader is not null);
      candidate.ApplyMemberRules(state.Scene, leader.Character);
    } else if (candidate.solo is { } solo) candidate.ApplyMemberRules(state.Scene, solo);
    candidate.Party?.RestoreSave(state.Party!, candidate.ValidUnlock, candidate.ValidLoot, candidate.DropAnchor);
    candidate.solo?.RestoreSave(state.Character!, candidate.ValidUnlock, candidate.ValidLoot, candidate.DropAnchor);
    var rpg = candidate.Character?.Rpg?.Run;
    RequireSave((rpg is null) == (state.Rpg is null));
    rpg?.RestoreSave(state.Rpg!, candidate.SaveMembers(), candidate.ValidRpgClaim);
    foreach (string claim in state.Events?.Claims ?? []) {
      RequireSave((candidate.World?.Claimed(claim) ?? candidate.Narrative!.Claimed(claim)) &&
        (candidate.EventGrant(claim)?.Rpg is not null) == (state.Rpg?.Claims.Contains(claim) == true));
    }
    if (candidate.Quests is { } quests)
      foreach (var (id, quest) in quests.Catalog.Quests) {
        string claim = $"quest:{id}";
        bool completed = quests.Completed(id);
        RequireSave(completed == (candidate.World?.Claimed(claim) ?? candidate.Narrative!.Claimed(claim)) &&
          (completed && quest.Reward?.Rpg is not null) == (state.Rpg?.Claims.Contains(claim) == true));
      }

    int profile = Array.FindIndex(content.Profiles, p => p.Id == state.Profile);
    RequireSave(candidate.Character is { } run ? candidate.Profile.Id == state.Profile : profile >= 0);
    if (profile >= 0) candidate.profileIndex = profile;
    candidate.travel.RestoreSave(state.Travel, content.Definitions.ContainsKey);
    foreach (string id in state.PendingRebuild)
      RequireSave(id is not null && content.Definitions.ContainsKey(id) && id != state.Scene && candidate.pendingRebuild.Add(id));
    foreach (var room in state.Rooms) {
      RequireSave(room is not null && room.Scene is not null && content.Definitions.TryGetValue(room.Scene, out _) &&
        candidate.savedRooms.TryAdd(room.Scene, room));
      if (room.Scene != state.Scene)
        new SceneInstance(content.Definitions[room.Scene]).RestoreSave(room, content.Enemies.GetValueOrDefault(room.Scene) ?? []);
    }
    RequireSave(candidate.savedRooms.ContainsKey(state.Scene));

    var target = candidate.TravelDestination(state.Scene, false, false);
    if (target is null) throw new InvalidDataException("The saved form or profile cannot resume in this scene.");
    var roomScene = target.Scene;
    var spawn = target.Spawn;
    if (spawn is not null && candidate.Party is { } party) spawn = PartyRun.Spawn(party.Active, spawn, feet);
    var actor = roomScene.ResumeAt(state.Entry, feet, target.Size, target.Traversal, spawn, candidate.Character);
    candidate.ApplyArrival(new(roomScene, actor, state.Entry));
    RequireSave(candidate.Character?.PendingReturn != true && (roomScene.Combat is null) == (state.Player is null));
    if (roomScene.Combat is { } combat) {
      if (state.Party is { } partyState) {
        var member = partyState.Members.Single(m => m.Id == partyState.Leader).Combat;
        RequireSave(member is not null && member.Hp == state.Player!.Hp && member.Ammo == state.Player.Ammo &&
          member.Iframes == state.Player.Iframes && member.LoadoutCooldown == state.Player.LoadoutCooldown);
      }
      combat.RestoreSave(state.Player!, combat.Checkpoint?.Id);
    }
    RequireSave((actor.LocalResources is null) == (state.LocalResources is null));
    actor.LocalResources?.RestoreSave(state.LocalResources!);
    candidate.Party?.RestoreFormation(roomScene, state.Entry, state.Party!);
    roomScene.PublishSaveOccupancy(actor);
    RequireSave(roomScene.SafeArrival(feet, actor.Size, exceptMotor: actor));
    if (state.MapRegion is { } region) {
      RequireSave(candidate.World is { InAttempt: false } world && world.Catalog.Regions.TryGetValue(region, out var map) &&
        map.Presentation is "list" or "grid" or "map");
      candidate.OpenWorld(region);
    }
    candidate.travel.SuppressResumeTriggers(roomScene, actor);
    candidate.overlapScene = state.Scene;
    candidate.overlapSaves.UnionWith(candidate.SavePoints.Where(p => p.Trigger == "overlap" && p.Area.Overlaps(actor.Collider)).Select(p => p.Id));
    candidate.runTicks = state.ActiveTicks;
    candidate.ActiveSeconds = state.ActiveTicks * FixedStep.Seconds;
    candidate.restoringSave = false;
    candidate.Track(true);
    return candidate;
  }

  private static void RequireSave([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool valid) {
    if (!valid) throw new InvalidDataException("Invalid save context, member, room or resume point.");
  }

  private Dictionary<string, CharacterRun> SaveMembers() => Party is { } party
    ? party.Members.ToDictionary(m => m.Id, m => m.Character, StringComparer.Ordinal)
    : solo is { } run ? new(StringComparer.Ordinal) { [run.Id] = run } : new(StringComparer.Ordinal);

  private PartySave CaptureParty(PartyRun party) {
    var save = party.CaptureSave();
    return save with { Members = save.Members.Select(m => m with { Character = CanonicalizeLoot(m.Character) }).ToArray() };
  }

  private CharacterSave CanonicalizeLoot(CharacterSave character) {
    if (character.Loadout is not { Ledger: { } ledger } loadout) return character;
    var claims = ledger.Claims.Select(claim => claim.Id.StartsWith("drop/vehicle:", StringComparison.Ordinal)
      ? claim with { Scene = VehicleOrigin(claim.Id[5..])?.Scene ?? claim.Scene } : claim).Distinct().ToArray();
    var drops = ledger.Drops.Select(drop => drop with { Scene = VehicleOrigin(drop.Id)?.Scene ?? drop.Scene })
      .Distinct().Where(drop => !claims.Contains(new(drop.Scene, $"drop/{drop.Id}"))).ToArray();
    return character with { Loadout = loadout with { Ledger = new(claims, drops) } };
  }

  private (string Scene, CombatSpawn Body)? VehicleOrigin(string id) {
    if (!id.StartsWith("vehicle:", StringComparison.Ordinal)) return null;
    foreach (var definition in content.Definitions.Values)
      foreach (var vehicle in definition.Vehicles ?? [])
        if (id == $"vehicle:{definition.Id}:{vehicle.Body.Id}") return (definition.Id, vehicle.Body);
    return null;
  }

  private Box? DropAnchor(DropSave drop) {
    if (!content.Definitions.TryGetValue(drop.Scene, out var definition)) return null;
    var enemy = content.Enemies.GetValueOrDefault(drop.Scene)?.FirstOrDefault(e => e.Id == drop.Id);
    var origin = VehicleOrigin(drop.Id);
    var vehicle = origin?.Scene == drop.Scene ? origin?.Body : null;
    var source = enemy ?? vehicle;
    if (source?.Spec.DropPickup != drop.Pickup) return null;
    float width = enemy is null ? 28 : 32;
    return new(source!.Feet.X - width / 2, source.Feet.Y - width, width, width);
  }

  private bool ValidLoot(PlacementClaim claim) {
    if (!content.Definitions.TryGetValue(claim.Scene, out var definition)) return false;
    int separator = claim.Id.IndexOf('/');
    if (separator < 0) return false;
    string origin = claim.Id[..separator];
    string id = claim.Id[(separator + 1)..];
    return origin switch {
      "marker" => definition.Markers?.LoadoutPickups?.Any(p => p.Id == id) == true,
      "reward" => definition.Environment?.Objects.Any(o => o.Placement.Id == id && o.Spec.RewardPickup is not null) == true,
      "drop" => content.Enemies.GetValueOrDefault(claim.Scene)?.Any(e => e.Id == id && e.Spec.DropPickup is not null) == true ||
        VehicleOrigin(id) is { } vehicle && vehicle.Scene == claim.Scene && vehicle.Body.Spec.DropPickup is not null,
      _ => false
    };
  }

  private bool ValidRpgClaim(string claim) => ValidWorldClaim(claim) ||
    claim.StartsWith("defeat:", StringComparison.Ordinal) &&
    content.Rpg?.Defeats?.TryGetValue(claim[7..], out var defeat) == true && !defeat.Renewable;

  private bool ValidWorldClaim(string claim) {
    if (Narrative?.HasCommitted(claim) == true) return true;
    if (claim.StartsWith("outcome:", StringComparison.Ordinal))
      return content.World?.Stages.Any(stage => stage.Value.Outcomes.Keys.Any(id => claim == $"outcome:{stage.Key}/{id}")) == true;
    return claim.StartsWith("placement:", StringComparison.Ordinal) &&
      content.Definitions.Values.Any(scene => scene.Markers?.Progression?.Any(marker =>
        marker.Kind == "Progression" && claim == $"placement:{scene.Id}/{marker.Id}") == true);
  }

  private bool ValidUnlock(PlacementClaim claim) => claim.Scene is not null && claim.Id is not null &&
    content.Definitions.TryGetValue(claim.Scene, out var definition) &&
    definition.Markers?.Unlocks?.Any(p => p.Id == claim.Id) == true;
}
