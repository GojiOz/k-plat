using System.Numerics;

namespace KPlat.Engine;

public sealed partial class PartyRun(IReadOnlyList<PartyMember> members, PartyMember leader, string defeat,
  Func<string, string, FormTarget?> resolve, Func<string, PartyRules> rules,
  Action<SceneInstance, Motor, CharacterRun, FormTarget?> bind, int maxSize = 8) {
  public IReadOnlyList<PartyMember> Members { get; } = members;
  public PartyMember Active { get; private set; } = leader;
  public string DefeatPolicy => defeat;
  public string? Denied { get; private set; }
  public bool Exhausted { get; private set; }
  internal PartyMember? Owner(Motor motor) => Members.FirstOrDefault(m => m.Body?.Motor == motor);

  internal void ReplaceBody(PartyMember member, CombatActor actor) {
    member.Body = actor;
    member.Lifetime++;
    member.AttackAt = member.JumpAt = member.HoldJumpUntil = 0;
    member.Landing = null;
  }

  public IEnumerable<PartyMember> Allies(string scene) => Members.Where(m =>
    m != Active && m.Body is { Alive: true } && m.Scene == scene && !m.Downed && !m.Parked)
    .OrderBy(m => m.Id, StringComparer.Ordinal);

  public void AttachLeader(SceneInstance scene) {
    if (scene.Combat is not { } combat) return;
    combat.Party = this;
    if (Active.Body != combat.Player) ReplaceBody(Active, combat.Player);
    Active.Scene = scene.Definition.Id;
  }

  public void AdvanceAlly(SceneInstance scene, PartyMember member) {
    var body = member.Body!;
    var motor = body.Motor;
    member.Ticks++;
    member.Character.Advance(motor.Grounded);
    member.Character.TickForm(scene, motor, Actions.None, form => resolve(scene.Definition.Id, form));
  }

  public void AdvanceLeader() => Active.Ticks++;

  internal bool DefeatLeader(SceneInstance scene, CombatScene combat) {
    if (defeat == "respawn" || rules(scene.Definition.Id).Enabled == false) return false;
    var old = Active;
    old.Downed = true;
    combat.Player.Hp = 0;
    scene.Physical?.DetachForTravel(combat.Player.Motor);
    Save(old, combat.Player.Motor, combat);
    old.Body = null;
    Vector2 fallback = combat.Checkpoint is { } checkpoint
      ? new(checkpoint.X, checkpoint.Y) : scene.Arrival ?? combat.Player.Spawn.Feet;
    var next = rules(scene.Definition.Id).AllowSwitch == false ? null : Members.FirstOrDefault(m => m.Recruited && m.Controllable && !m.Downed && !m.Parked && !m.Character.PendingReturn &&
      Target(scene, m)?.Combat is not null && (m.Body?.Alive == true ||
        scene.SafeArrival(fallback, Target(scene, m)!.Size)));
    if (next is null || combat.Rules.Lives > 0 && combat.Lives <= 0) {
      Exhausted = true;
      return true;
    }
    if (next.Body is not { } body) {
      var target = Target(scene, next)!;
      body = combat.CreatePartyActor(Spawn(next, target.Combat!, fallback));
      Restore(scene, next, body, target);
    }
    SetLeader(scene, next, body);
    return true;
  }

  internal void DefeatAllies(SceneInstance scene) {
    foreach (var member in Members.Where(m => m != Active && m.Scene == scene.Definition.Id && m.Body is not null)) {
      var body = member.Body!;
      if (body.Alive && !body.Motor.Beyond(scene.Definition.Bounds)) continue;
      body.Hp = 0;
      Save(member, body.Motor, scene.Combat);
      member.Downed = true;
      member.Body = null;
      member.Navigation = member.Controllable ? "incapacitated" : "escort defeated";
    }
  }

  public bool Eligible(SceneInstance scene, PartyMember member) => member.Recruited && !member.Downed &&
    (member.Controllable || member.Follows) &&
    (member == Active || rules(scene.Definition.Id).Enabled != false && Target(scene, member) is not null);

  internal void ReviveLeader() {
    Active.Downed = false;
    Exhausted = false;
  }

  public void Enter(SceneInstance scene) {
    AttachLeader(scene);
    if (scene.Combat is null || rules(scene.Definition.Id).Enabled == false) return;
    foreach (var marker in scene.Definition.Markers?.PartySpawns ?? []) {
      var member = Members.Single(m => m.Id == marker.Member);
      if (!member.Recruited || !member.Follows || member == Active || member.Downed || member.Parked || member.Body is not null) continue;
      if (Target(scene, member) is { Combat: { } spawn } target &&
          scene.SafeArrival(marker.Feet, target.Size) && !scene.Combat.Player.Motor.Collider.Overlaps(Body(marker.Feet, target.Size)))
        Restore(scene, member, scene.Combat.CreatePartyActor(Spawn(member, spawn, marker.Feet)), target);
    }
    scene.TravelOccupancy(scene.Combat.Player.Motor);
  }

  public CompanionPolicy Policy(SceneInstance scene, PartyMember member) => CompanionPolicy.Default
    .Apply(rules(scene.Definition.Id).Companion).Apply(member.Policy)
    .Apply(scene.Definition.Markers?.PartySpawns?.FirstOrDefault(s => s.Member == member.Id)?.Policy);

  public void Order(SceneInstance scene) {
    foreach (var ally in Allies(scene.Definition.Id))
      ally.Order = ally.Order switch { "follow" => "hold", "hold" => "engage", "engage" => "passive", _ => "follow" };
  }

  internal Action<Motor>? PrepareTravel(SceneInstance source, Motor actor, SceneExit exit, SceneInstance room,
    Vector2 feet, Vector2 controllerSize, bool retain, out string? error) {
    error = null;
    string mode = exit.Party ?? rules(room.Definition.Id).Travel ?? "follow";
    var followers = Allies(source.Definition.Id).ToArray();
    var dormant = Members.Where(m => m != Active && m.Recruited && m.Follows && !m.Downed && !m.Parked && m.Body is null)
      .OrderBy(m => m.Id, StringComparer.Ordinal);
    if (mode == "reject" && followers.Length > 0 ||
        followers.Length > 0 && (source.Vehicles?.Occupied is not null || source.Physical?.Carrier == actor)) {
      error = "This exit cannot move the current party or its attachments.";
      return null;
    }
    if (rules(room.Definition.Id).BlockedMembers?.Contains(Active.Id) == true) {
      error = "The leader is restricted in the destination.";
      return null;
    }
    if (room == source) {
      if (mode == "park" && followers.Length > 0) {
        error = "This entry cannot park companions in the same room.";
        return null;
      }
      return _ => AttachLeader(room);
    }
    List<(PartyMember Member, FormTarget Target, Vector2 Feet)> placements = [];
    List<Box> occupied = [Body(feet, controllerSize)];
    bool enabled = room.Combat is not null && rules(room.Definition.Id).Enabled != false;
    var returning = Members.Where(m => m.Parked && m.Scene == room.Definition.Id && m.Body is { Alive: true } &&
      retain && enabled && Target(room, m) is not null).ToArray();
    if ((returning.Length > 0 || enabled && mode == "follow" && dormant.Any()) &&
        (source.Vehicles?.Occupied is not null || source.Physical?.Carrier == actor)) {
      error = "Leave attachments behind before regrouping.";
      return null;
    }
    if (returning.Any(m => occupied[0].Overlaps(m.Body!.Motor.Collider))) {
      error = "A parked companion blocks the entry.";
      return null;
    }
    occupied.AddRange(returning.Select(m => m.Body!.Motor.Collider));
    if (mode == "follow" && enabled) {
      var formation = followers.Concat(dormant).Concat(Members.Where(m => m.Parked && m.Body is not null &&
        !retain && m.Scene == room.Definition.Id)).OrderBy(m => m.Id, StringComparer.Ordinal);
      foreach (var member in formation) {
        var target = Target(room, member);
        var anchor = room.Definition.Markers?.PartySpawns?.FirstOrDefault(m => m.Member == member.Id && m.Entry == exit.Entry);
        Vector2? position = null;
        if (target?.Combat is not null) {
          IEnumerable<Vector2> choices = anchor is null
            ? Enumerable.Range(1, 8).Select(i => feet + new Vector2((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 96, 0))
            : [anchor.Feet];
          foreach (var candidate in choices)
            if (room.SafeArrival(candidate, target.Size) && room.Spawn(target.Size, candidate).Grounded && !occupied.Any(box => box.Overlaps(Body(candidate, target.Size))) &&
                (anchor is not null || room.TraversalPath(room.Spawn(target.Size, candidate), candidate, feet))) {
              position = candidate;
              break;
            }
        }
        if (position is null) {
          error = $"No safe arrival for {member.Id}.";
          return null;
        }
        occupied.Add(Body(position.Value, target!.Size));
        placements.Add((member, target, position.Value));
      }
    }

    return arriving => {
      if (source.Combat is not null) Save(Active, actor, source.Combat);
      Active.Body = null;
      foreach (var member in followers) {
        Save(member, member.Body!.Motor, source.Combat);
        member.Parked = mode == "park";
        if (!member.Parked) member.Body = null;
      }
      source.TravelOccupancy(null);
      foreach (var member in returning) member.Parked = false;
      // Reset-on-reentry discards the old scene body, while preserving the member snapshot.
      foreach (var member in Members.Where(m => m.Parked && !retain && m.Scene == room.Definition.Id)) {
        member.Parked = false;
        member.Body = null;
      }
      AttachLeader(room);
      foreach (var (member, target, position) in placements) {
        member.Character.CancelInput();
        member.Character.Loadout?.Enter(room.Definition.Id);
        Restore(room, member, room.Combat!.CreatePartyActor(Spawn(member, target.Combat!, position)), target);
      }
      room.TravelOccupancy(arriving);
    };
  }

  public bool CanRecruit(SceneInstance scene, string id) => RecruitmentDenial(scene, id) is null;

  public string? RecruitmentDenial(SceneInstance scene, string id) {
    if (rules(scene.Definition.Id).Enabled == false) return "The party is unavailable here.";
    if (Members.FirstOrDefault(m => m.Id == id) is not { } member) return "Unknown candidate.";
    if (member.Recruited) return "This candidate already joined.";
    if (Members.Count(m => m.Recruited) >= maxSize) return "The party is full.";
    if (Target(scene, member) is null) return "This candidate is restricted here.";
    if (member.Companion && !member.ReserveFallback && RecruitmentPosition(scene, member) is null)
      return "No safe position for the companion.";
    return null;
  }

  internal void Recruit(SceneInstance scene, string id) {
    var member = Members.Single(m => m.Id == id);
    member.Recruited = true;
    if (!member.Companion) return;
    if (RecruitmentPosition(scene, member) is not { } feet) {
      member.WaitingInReserve = true;
      return;
    }
    var target = Target(scene, member)!;
    var combat = scene.Combat!;
    Restore(scene, member, combat.CreatePartyActor(Spawn(member, target.Combat!, feet)), target);
    scene.TravelOccupancy(combat.Player.Motor);
  }

  private Vector2? RecruitmentPosition(SceneInstance scene, PartyMember member) {
    if (scene.Combat is not { } combat || scene.Vehicles?.Occupied is not null || scene.Physical?.Carried is not null ||
        Target(scene, member) is not { Combat: not null } target) return null;
    var player = combat.Player.Motor;
    var anchor = scene.Definition.Markers?.PartySpawns?.FirstOrDefault(m => m.Member == member.Id);
    IEnumerable<Vector2> choices = anchor is null
      ? Enumerable.Range(1, 6).Select(i => player.Feet + new Vector2((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 96, 0))
      : [anchor.Feet];
    foreach (var position in choices)
      if (scene.SafeArrival(position, target.Size) && scene.Spawn(target.Size, position).Grounded &&
          !player.Collider.Overlaps(Body(position, target.Size))) return position;
    return null;
  }

  internal void Recover(SceneInstance scene) {
    if (defeat != "checkpoint" || rules(scene.Definition.Id).Enabled == false || scene.Combat?.Checkpoint is not { } checkpoint) return;
    foreach (var member in Members.Where(m => m.Downed && m != Active)) {
      if (Target(scene, member) is not { Combat: { } spawn } target) continue;
      var marker = scene.Definition.Markers?.PartySpawns?.FirstOrDefault(m => m.Member == member.Id);
      Vector2? arrival = null;
      foreach (var candidate in Enumerable.Range(1, 6).Select(i =>
        new Vector2(checkpoint.X + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 80, checkpoint.Y))
        .Concat(marker is null ? [] : [marker.Feet])) {
        if (!scene.SafeArrival(candidate, target.Size) || !scene.Spawn(target.Size, candidate).Grounded ||
            scene.Combat.Player.Motor.Collider.Overlaps(Body(candidate, target.Size))) continue;
        arrival = candidate;
        break;
      }
      if (arrival is null) continue;
      member.Downed = false;
      // A checkpoint restores HP only. Captured ammo and recovery remain unchanged.
      member.State = member.State is { } previous ? previous with { Hp = spawn.Policy.Hp } : null;
      if (member.Follows) Restore(scene, member, scene.Combat.CreatePartyActor(Spawn(member, spawn, arrival.Value)), target);
    }
    scene.TravelOccupancy(scene.Combat.Player.Motor);
  }

  public static CombatSpawn Spawn(PartyMember member, CombatSpawn spawn, Vector2 feet) =>
    spawn with { Id = $"party/{member.Id}", Feet = feet };

  public Motor? Switch(SceneInstance scene, Motor actor, int direction, SceneTravel travel) {
    Denied = null;
    if (direction is not (-1 or 1)) return null;
    var combat = scene.Combat;
    var config = rules(scene.Definition.Id);
    if (config.Enabled == false || config.AllowSwitch == false) return Reject("Party switching is disabled here.");
    if (!actor.Grounded || actor.IsCrouched || actor.GravitySign < 0 ||
        actor.Locomotion?.Mode is not (null or "normal") || combat?.CanChangeForm == false || combat?.Freeze > 0 ||
        scene.Vehicles?.Occupied is not null || Active.Character.PendingReturn ||
        scene.Physical?.Carrier == actor || scene.Physical?.Grip is not null ||
        scene.Physical?.Targets.Any(t => t.SeparatingFrom == actor || t.Id == actor.Support?.Id) == true)
      return Reject("Finish movement, hitstun, or the physical interaction first.");

    int index = Members.ToList().IndexOf(Active);
    var next = Enumerable.Range(1, Members.Count - 1)
      .Select(step => Members[(index + direction * step + Members.Count) % Members.Count])
      .FirstOrDefault(m => m.Recruited && m.Controllable && !m.Downed && !m.Parked && !m.Character.PendingReturn && Target(scene, m) is not null);
    if (next is null) return Reject("No eligible party member.");
    var target = Target(scene, next)!;
    var body = next.Body;
    bool live = combat is not null && body is { Alive: true } && next.Scene == scene.Definition.Id;
    var nextMotor = live ? body!.Motor : null;
    if (live && (body!.Hitstun > 0 || nextMotor!.IsCrouched || nextMotor.GravitySign < 0 ||
        nextMotor.Locomotion?.Mode is not (null or "normal")))
      return Reject("The target is in hitstun or special movement.");
    if (!live && !scene.SafeArrival(actor.Feet, target.Size, exceptMotor: actor))
      return Reject("The target collider does not fit.");
    if (combat is not null && target.Combat is null) return Reject("The member cannot enter combat here.");

    var old = Active;
    old.Landing = null;
    old.HoldJumpUntil = 0;
    Save(old, actor, combat, travel.State);
    combat?.CancelInput();
    old.Character.CancelInput();
    scene.Physical?.DetachForTravel(actor);
    if (!live || !old.Follows || config.BlockedMembers?.Contains(old.Id) == true) {
      old.Body = null;
      actor.Character = null;
    }
    if (combat is not null) {
      if (!live) {
        body = combat.CreatePartyActor(Spawn(next, target.Combat!, actor.Feet));
        Restore(scene, next, body, target);
      }
      SetLeader(scene, next, body!);
      nextMotor = body!.Motor;
    } else {
      Active = next;
      travel.UseMemberState(next.State, target.EffectiveHp(next.Character), next.Character.InitialFiniteAmmo);
      nextMotor = scene.Spawn(target.Size, actor.Feet, target.Traversal);
      scene.ConfigureArrival(nextMotor, next.Facing);
      nextMotor.Locomotion?.InheritPartyLimits(next.PriorMotor?.Locomotion, nextMotor.Grounded);
      bind(scene, nextMotor, next.Character, target);
    }
    scene.TravelOccupancy(nextMotor);
    return nextMotor;
  }

  private static Box Body(Vector2 feet, Vector2 size) => new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);

  private Motor? Reject(string reason) {
    Denied = reason;
    return null;
  }

  private void Restore(SceneInstance scene, PartyMember member, CombatActor body, FormTarget target) {
    ReplaceBody(member, body);
    member.Scene = scene.Definition.Id;
    bind(scene, body.Motor, member.Character, target);
    scene.ConfigureArrival(body.Motor, member.Facing);
    body.Motor.Locomotion?.InheritPartyLimits(member.PriorMotor?.Locomotion, body.Motor.Grounded);
    body.StoredAmmo = member.State?.Ammo ?? member.Character.InitialFiniteAmmo;
    if (body.Ammo.HasValue) body.Ammo = body.StoredAmmo ?? 0;
    if (member.State is not { } state) return;
    body.Hp = Math.Min(state.Hp, body.MaxHp);
    body.Cooldown = state.LoadoutCooldown;
    body.Iframes = state.Iframes;
  }

  private void Save(PartyMember member, Motor motor, CombatScene? combat, ControlledState? dormant = null) {
    member.Facing = motor.Facing;
    member.PriorMotor = motor;
    if (member.Body is not null || member == Active && combat is not null) {
      member.State = CombatScene.CaptureMember(member == Active && combat is not null ? combat.Player : member.Body!, member.State);
    } else if (dormant is not null) member.State = dormant;
  }

  private void SetLeader(SceneInstance scene, PartyMember member, CombatActor body) {
    Active = member;
    scene.Combat!.SetPartyPlayer(body);
    body.Charge = 0;
    body.Motor.Locomotion?.CancelInput();
    if (body.Attack is { } attack) attack.ChainQueued = false;
    member.Landing = null;
    member.HoldJumpUntil = 0;
    member.Character.CancelInput();
  }

  private FormTarget? Target(SceneInstance scene, PartyMember member) =>
    rules(scene.Definition.Id).BlockedMembers?.Contains(member.Id) == true ||
    resolve(scene.Definition.Id, member.Character.BaseForm) is null ? null :
      resolve(scene.Definition.Id, member.Character.Form);
}
