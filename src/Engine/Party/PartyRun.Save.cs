namespace KPlat.Engine;

public sealed record PartySave(string Leader, PartyMemberSave[] Members);
public sealed record PartyMemberSave(string Id, bool Recruited, bool Downed, bool Reserve, bool Regroup,
  long Ticks, int Facing, ControlledState? Combat, CharacterSave Character);

public sealed partial class PartyRun {
  public PartySave CaptureSave() => new(Active.Id, Members.Select((m, i) =>
    new PartyMemberSave(m.Id, m.Recruited, m.Downed, m.WaitingInReserve, m.Parked || m.Body is not null,
      m.Ticks, m.Body?.Motor.Facing ?? m.Facing, m.Body is { } body
        ? CombatScene.CaptureMember(body, m.State) : m.State, m.Character.CaptureSave(i == 0))).ToArray());

  public void RestoreSave(PartySave save, Func<PlacementClaim, bool> valid, Func<PlacementClaim, bool> validLoot,
    Func<DropSave, Box?> dropAnchor) {
    SaveData.Check(save.Members is not null && save.Members.Length == Members.Count);
    for (int i = 0; i < Members.Count; i++) {
      var state = save.Members[i];
      var member = Members[i];
      SaveData.Check(state is not null && state.Id == member.Id && state.Ticks is >= 0 and <= 10000000000L &&
        state.Facing is -1 or 1 && (state.Recruited || !member.Recruited && !state.Downed && !state.Regroup && state.Combat is null) &&
        (!state.Reserve || member.ReserveFallback));
      CombatScene.ValidateControlled(state.Combat);
      SaveData.Check(!state.Downed || state.Combat?.Hp == 0);
      member.Character.RestoreSave(state.Character, valid, validLoot, dropAnchor, i == 0);
      member.Recruited = state.Recruited;
      member.Downed = state.Downed;
      member.WaitingInReserve = state.Reserve;
      member.Parked = false;
      member.Body = null;
      member.Scene = null;
      member.Ticks = state.Ticks;
      member.Facing = state.Facing;
      member.State = state.Combat;
    }
    var leader = Members.FirstOrDefault(m => m.Id == save.Leader);
    SaveData.Check(leader is { Recruited: true, Controllable: true, Downed: false } &&
      Members.Count(m => m.Recruited) <= maxSize);
    Active = leader;
  }

  public void RestoreFormation(SceneInstance scene, string entry, PartySave save) {
    if (scene.Combat is not { } combat) return;
    AttachLeader(scene);
    var occupied = new List<Box> { combat.Player.Motor.Collider };
    foreach (var member in Members.Where(m => m != Active && m.Recruited && !m.Downed && m.Follows)) {
      var state = save.Members.Single(m => m.Id == member.Id);
      if (!state.Regroup) continue;
      var target = Target(scene, member);
      SaveData.Check(target?.Combat is not null);
      var anchor = scene.Definition.Markers?.PartySpawns?.FirstOrDefault(m => m.Member == member.Id && m.Entry == entry);
      var feet = combat.Player.Motor.Feet;
      IEnumerable<System.Numerics.Vector2> choices = anchor is not null ? [anchor.Feet] :
        Enumerable.Range(1, 8).Select(i => feet + new System.Numerics.Vector2((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 96, 0));
      var position = choices.Where(p => scene.SafeArrival(p, target.Size) && scene.Spawn(target.Size, p).Grounded &&
        !occupied.Any(box => box.Overlaps(Body(p, target.Size))) && (anchor is not null ||
          scene.TraversalPath(scene.Spawn(target.Size, p), p, feet))).Select(p => (System.Numerics.Vector2?)p).FirstOrDefault();
      if (position is null) throw new InvalidDataException($"Resume anchor has no safe formation for {member.Id}.");
      var body = combat.CreatePartyActor(Spawn(member, target.Combat, position.Value));
      Restore(scene, member, body, target);
      SaveData.Check(member.State is null || member.State.Hp <= body.MaxHp);
      occupied.Add(body.Motor.Collider);
    }
  }
}
