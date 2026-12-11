using System.Numerics;

namespace KPlat.Engine;

public sealed partial class SceneTravel(TravelRules? game = null) {
  public PartyRun? Party { get; set; }
  public Func<SceneInstance, Motor, SceneExit, string?>? ExitGate { get; set; }
  public Action<SceneInstance, Motor, WorldMarker>? Progression { get; set; }
  public Func<SceneInstance, WorldMarker, bool>? ProgressionEnabled { get; set; }
  public Action? ActiveTick { get; set; }
  public string? Candidate { get; private set; }
  public string? Blocked { get; private set; }
  public ControlledState? State { get; private set; }
  private readonly Dictionary<string, int> visits = new(StringComparer.Ordinal);
  private readonly Dictionary<string, SceneMemory> memory = new(StringComparer.Ordinal);
  private readonly Dictionary<(string Scene, string Id), PhysicalTarget> away = [];
  private readonly Dictionary<SceneInstance, HashSet<string>> latched = [];
  private readonly Dictionary<(string Origin, string Id), (SceneInstance Host, Vehicle Vehicle)> routedVehicles = [];
  private int preCombatDeaths;
  private bool interactionUsed;

  public int Visits(string scene) => visits.GetValueOrDefault(scene);

  public int DormantDeaths => State?.Deaths ?? preCombatDeaths;

  public void ClampDormantHp(float? maxHp) {
    if (State is { } state && maxHp is float max) State = state with { Hp = Math.Min(state.Hp, max) };
  }

  internal void UseMemberState(ControlledState? member, float? maxHp, int? initialAmmo) {
    if (State is not { } shared) return;
    State = shared with {
      Hp = member?.Hp ?? maxHp ?? float.MaxValue, Ammo = member?.Ammo ?? initialAmmo,
      Iframes = member?.Iframes ?? 0, LoadoutCooldown = member?.LoadoutCooldown ?? 0
    };
  }

  public void MovementDeath() {
    if (State is { } state) State = state with { Deaths = state.Deaths + 1 };
    else preCombatDeaths++;
  }

  public string LifecycleSource(SceneDefinition scene) => scene.Travel?.Lifecycle is not null ? "scene" :
    game?.Lifecycle is not null ? "game" : "engine";

  public bool Enabled(SceneDefinition scene) => game?.Available == true &&
    (scene.Travel?.Enabled ?? game.Enabled ?? false);

  public string Lifecycle(SceneDefinition scene) => scene.Travel?.Lifecycle ?? game?.Lifecycle ?? "retain";

  public void DebugDepart(SceneInstance scene) {
    if (!Enabled(scene.Definition)) return;
    if (scene.Combat is { } combat) State = combat.Capture(State);
    memory[scene.Definition.Id] = new(scene);
    Candidate = Blocked = null;
  }

  public void DebugResume(SceneInstance scene) {
    if (Enabled(scene.Definition) && State is { } state && scene.Combat is { } combat &&
        (combat.Rules.Lives == 0 || state.Lives > 0)) combat.UseControlled(state);
  }

  public void Reset() {
    visits.Clear();
    memory.Clear();
    away.Clear();
    routedVehicles.Clear();
    latched.Clear();
    State = null;
    preCombatDeaths = 0;
    Candidate = Blocked = null;
  }

  public SceneTick Tick(SceneInstance scene, Motor actor, Tuning tuning, Actions held, Actions pressed,
    Actions released, Func<bool, bool, Box> view, Func<string, bool, TravelTarget?> destination,
    bool suspended = false, TuningPatch? session = null, Func<string, FormTarget?>? formTarget = null) {
    if (suspended) return new();
    scene.WorldInteraction = Progression is null || scene.Definition.Markers?.Progression is null
      ? null : ProgressionEnabled;
    if (Enabled(scene.Definition) && scene.Combat is not ({ Freeze: > 0 } or { GameOver: true } or { RespawnPending: true }))
      CollectRecovery(scene);
    if (actor.Character is { } run) tuning = run.Tune(tuning, session);
    if (scene.Combat is { } combat) {
      int before = combat.Deaths;
      int tick = combat.TickIndex;
      bool frozen = combat.Freeze > 0 || combat.GameOver || combat.RespawnPending;
      combat.Tick(tuning, held, pressed, () => view(combat.Deaths != before, combat.Deaths == before), released);
      if (combat.Deaths != before) {
        ActiveTick?.Invoke();
        return new(Active: true, Died: true);
      }
      if (frozen || combat.TickIndex == tick) return new();
    } else {
      if (!actor.Beyond(scene.Definition.Bounds)) scene.TickMovement(actor, tuning, held, pressed, released);
      bool died = actor.Beyond(scene.Definition.Bounds);
      view(false, !died);
      if (died) {
        ActiveTick?.Invoke();
        return new(Active: true, Died: true);
      }
    }
    var controlled = scene.Combat?.Player.Motor ?? actor;
    if (controlled.Character is { Available: true } character)
      foreach (var marker in scene.Definition.Markers?.Unlocks ?? [])
        if (marker.Area.Overlaps(controlled.Collider))
          character.ChangeUnlock(marker.Change, scene.Definition.Id, marker.Id);
    Motor? replacement = null;
    if (controlled.Character is { Loadout: { } loadoutState } owner)
      foreach (var pickup in (scene.Definition.Markers?.LoadoutPickups ?? []).Concat(loadoutState.Drops(scene.Definition.Id)))
        if (pickup.Area.Overlaps(controlled.Collider) &&
            (pickup.Activation == "overlap" || scene.TravelInteract) &&
            loadoutState.Take(owner, scene.Combat, scene.Definition.Id, pickup, Activate) && pickup.Activation == "interact")
          scene.TravelInteract = false;
    ActiveTick?.Invoke();
    bool interact = scene.TravelInteract;
    var arrival = TryTravel(scene, controlled, destination);
    return new(arrival, Active: true, Replacement: replacement, UnclaimedInteract: interact && !interactionUsed);

    bool Activate(string form) {
      var next = controlled.Character!.ActivatePickup(scene, controlled, form, formTarget?.Invoke(form));
      if (next == controlled) return false;
      controlled = replacement = next;
      if (scene.Combat is null) ClampDormantHp(formTarget?.Invoke(form)?.EffectiveHp(controlled.Character));
      return true;
    }
  }

  public TravelArrival? TryTravel(SceneInstance source, Motor actor,
    Func<string, bool, TravelTarget?> destination, bool active = true) {
    interactionUsed = false;
    if (!active || !Enabled(source.Definition) || actor.Beyond(source.Definition.Bounds) ||
        source.Combat is { Freeze: > 0 } or { GameOver: true } or { RespawnPending: true } ||
        source.Definition.Markers is not { } markers) return null;
    Motor controller = source.Combat?.Controller.Motor ?? actor;
    if (!latched.TryGetValue(source, out var suppress)) latched[source] = suppress = new(StringComparer.Ordinal);
    var worldMarkers = Progression is null ? [] : markers.Progression ?? [];
    suppress.RemoveWhere(id => !markers.Exits.Any(e => e.Id == id && e.Area.Overlaps(controller.Collider)) &&
      !worldMarkers.Any(e => e.Id == id && e.Area.Overlaps(controller.Collider)));
    bool interact = source.TravelInteract;
    source.TravelInteract = false;
    SceneExit? exit = markers.Exits.Where(e => e.Area.Overlaps(controller.Collider) &&
        (e.Activation == "interact" ? interact : !suppress.Contains(e.Id)) &&
        (e.Facing == 0 || controller.Facing == e.Facing))
      .OrderByDescending(e => e.Priority).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
    var marker = worldMarkers.Where(e => e.Area.Overlaps(controller.Collider) &&
        (e.Activation == "overlap" || interact) && !suppress.Contains(e.Id) &&
        ProgressionEnabled?.Invoke(source, e) != false)
      .OrderByDescending(e => e.Priority).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
    if (marker is not null && (exit is null || marker.Priority > exit.Priority ||
        marker.Priority == exit.Priority && StringComparer.Ordinal.Compare(marker.Id, exit.Id) < 0)) {
      interactionUsed = true;
      suppress.Add(marker.Id);
      Candidate = marker.Id;
      Blocked = null;
      Progression!(source, actor, marker);
      return null;
    }
    if (exit is null) {
      if (!markers.Exits.Any(e => e.Id == Candidate && e.Area.Overlaps(controller.Collider)))
        Candidate = Blocked = null;
      return null;
    }
    interactionUsed = true;
    Candidate = exit.Id;
    Blocked = null;
    if (exit.Activation == "overlap")
      suppress.UnionWith(markers.Exits.Where(e => e.Activation == "overlap" && e.Area.Overlaps(controller.Collider)).Select(e => e.Id));
    return TryArrival(source, actor, exit, destination);
  }

  public TravelArrival? TryArrival(SceneInstance source, Motor actor, SceneExit exit,
    Func<string, bool, TravelTarget?> destination, StageArrivalPolicy? stage = null) {
    Candidate = exit.Id;
    Blocked = null;
    if (!Enabled(source.Definition) || source.Combat is { RespawnPending: true } ||
        stage?.Failure != true && source.Combat is ({ Freeze: > 0 } or { GameOver: true }) ||
        stage?.Failure != true && actor.Beyond(source.Definition.Bounds))
      return Reject("The controller cannot travel right now.");
    if (stage is null && ExitGate?.Invoke(source, actor, exit) is { } denied) return Reject(denied);
    Motor controller = source.Combat?.Controller.Motor ?? actor;
    var mounted = source.Vehicles?.Occupied;
    Vector2 dismount = default;
    if (mounted is not null) {
      if (exit.Mounted == "reject") return Reject("Dismount before using this exit.");
      if (exit.Mounted == "leave" && !source.Vehicles!.TryExit(source.Combat!.Player, false, out dismount))
        return Reject("No safe dismount in the source room.");
      if (exit.Mounted == "transfer" && mounted.Policy.Transferable != true)
        return Reject("This vehicle cannot transfer.");
    }
    var transfer = exit.Mounted == "transfer" ? mounted : null;
    if (stage is not null && source.Definition.Id == exit.Scene &&
        (transfer is not null || (stage.Fresh || exit.Held == "transfer") && source.Physical?.Carried is not null ||
          stage.Fresh && mounted is not null))
      return Reject("Put down the attachment before restarting this room.");
    if (exit.Signal is string signal && source.Environment?.Signals.Contains(signal) != true)
      return Reject($"Signal '{signal}' is off.");
    if (exit.Key is string key && !(source.Environment?.CountKey(key) > 0))
      return Reject($"Key '{key}' is required.");
    if (exit.Goal && source.Environment?.Won != true && source.Combat?.Won != true)
      return Reject("Clear the local goal first.");
    var target = destination(exit.Scene, Visits(exit.Scene) > 0);
    if (target is null) return Reject("Destination is unavailable for the selected profile.");
    SceneInstance room = target.Scene;
    if (stage is null && room.Definition.Id == source.Definition.Id || room.Definition.Id != exit.Scene || !Enabled(room.Definition) || !TryEntry(room.Definition, exit.Entry, out Vector2 feet))
      return Reject("Invalid destination scene or named entry.");
    if (target.Spawn is { } combatSpawn && (room.Combat is null ||
        target.Size != new Vector2(combatSpawn.Spec.Width, combatSpawn.Spec.Height)) ||
        target.Spawn is null && room.Combat is not null)
      return Reject("Destination has inconsistent controller data.");
    bool rebuild = target.Rebuilt || stage?.Fresh == true || Lifecycle(room.Definition) == "resetOnReentry";
    if (rebuild) {
      if (room == source) return Reject("A rebuild requires a separate destination instance.");
      if (room.Definition.Id == source.Definition.Id) new SceneMemory(source).Apply(room);
      else if (memory.TryGetValue(room.Definition.Id, out var saved)) saved.Apply(room);
      Prepare(target);
    }
    if (transfer is not null && (room.Vehicles is null || room.Combat is null ||
        !room.Definition.VehicleCatalog.Contains(transfer.Definition.Catalog) ||
        transfer.Actor.Spawn.Traversal is not null && room.Definition.Traversal?.Enabled != true ||
        !transfer.Policy.Allows(actor.Character) || !room.SafeArrival(feet, transfer.Motor.Size)))
      return Reject("Destination cannot accept the occupied vehicle.");
    Box body = new(feet.X - target.Size.X / 2, feet.Y - target.Size.Y, target.Size.X, target.Size.Y);
    var parkedProp = room.Physical?.Carried;
    var parkedCarrier = room.Physical?.Carrier;
    if (parkedProp is not null && (parkedCarrier is null ||
        !room.Physical!.CanDrop(parkedProp, parkedCarrier) || parkedProp.Motor.Collider.Overlaps(body)))
      return Reject("A parked attachment blocks the destination.");
    if (!room.SafeArrival(feet, target.Size)) return Reject("Destination entry is obstructed.");
    var resources = source.Combat?.Capture(State) ?? State;
    bool reviveParty = false;
    if (stage is not null) {
      reviveParty = Party?.Exhausted == true && room.Combat is not null &&
        stage.Lives is > 0 && stage.Hp is > 0;
      if (Party?.Exhausted == true && !reviveParty && !(stage.Failure && room.Combat is null))
        return Reject("The party is exhausted.");
      if (room.Combat is not null &&
          (resources?.Hp <= 0 && stage.Hp is not > 0 ||
            resources is { Lives: <= 0, FiniteLives: true } && stage.Lives is not > 0))
        return Reject("A defeated pilot requires explicit life and health refills.");
      if (stage.Lives.HasValue || stage.Hp.HasValue || stage.Ammo.HasValue) {
        resources ??= new(target.Spawn?.Policy.Hp ?? float.MaxValue,
          target.Spawn?.Spec.Ammo, room.Combat?.Rules.Lives ?? 0, 0, preCombatDeaths, 0);
        resources = resources with {
          Lives = stage.Lives ?? resources.Lives, Hp = stage.Hp ?? resources.Hp,
          Ammo = stage.Ammo ?? resources.Ammo, LoadoutLives = stage.Lives.HasValue || resources.LoadoutLives,
          FiniteLives = room.Combat?.Rules.Lives > 0 || resources.FiniteLives
        };
      }
    }
    if (room.Combat is { Rules.Lives: > 0 } && resources is { Lives: <= 0 } &&
        source.Combat?.Rules.Lives is not > 0 && stage?.Lives != 0)
      return Reject("Destination requires an existing finite life pool.");
    if (source.Combat?.Rules.Lives > 0 && room.Combat?.Rules.Lives > 0 && resources?.LoadoutLives != true)
      resources = resources! with { Lives = Math.Min(resources!.Lives, room.Combat.Rules.Lives) };

    Motor arriving = room.Spawn(target.Size, feet, target.Traversal);
    var entryName = exit.Entry == "default" && room.Definition.Markers is { } entryMarkers &&
      !entryMarkers.Entries.ContainsKey(exit.Entry) ? entryMarkers.DefaultEntry : exit.Entry;
    int facing = room.Definition.Markers?.EntryFacing?.GetValueOrDefault(entryName) ?? 0;
    room.ConfigureArrival(arriving, facing == 0 ? controller.Facing : facing);
    var held = source.Physical?.Carried;
    Vector2? attachment = null;
    if (held is not null) {
      if (exit.Held == "reject") return Reject("Put down the held entity before entering.");
      if (exit.Held == "drop" && !source.Physical!.CanDrop(held, actor))
        return Reject("There is no clearance to drop the held entity.");
      if (exit.Held == "transfer") {
        if (held.Prop?.Placement.Transferable != true)
          return Reject("This held entity cannot transfer.");
        attachment = room.Physical?.Attachment(arriving, held, target.Physical ?? target.Spawn?.Physical);
        if (attachment is null || parkedProp is not null)
          return Reject("Destination cannot accept the held prop.");
      }
    }

    string? partyError = null;
    var partyArrival = Party?.PrepareTravel(source, actor, exit, room, feet, target.Size, !rebuild, out partyError);
    if (partyError is not null) return Reject(partyError);

    if (mounted is not null) {
      if (transfer is null) source.Vehicles!.Release(source.Combat!.Player, dismount);
      else {
        source.Vehicles!.Remove(transfer);
        routedVehicles[(transfer.Origin, transfer.Definition.Body.Id)] = (room, transfer);
      }
    }
    if (exit is { ConsumeKey: true, Key: { } consumed }) source.Environment!.SpendKey(consumed);
    if (held is not null && attachment is null) source.Physical!.DropForTravel(actor);
    if (attachment.HasValue) {
      source.Physical!.RemoveProp(held!);
      away[(held!.Origin!, held.Id)] = held;
      if (held.Origin == room.Definition.Id) away.Remove((held.Origin, held.Id));
    }
    if (parkedCarrier is not null && parkedProp is not null) {
      room.Physical!.DropForTravel(parkedCarrier);
      room.Physical.DetachForTravel(parkedCarrier);
    }
    source.Physical?.DetachForTravel(actor);
    source.Combat?.Depart();
    source.TravelOccupancy(null);
    memory[source.Definition.Id] = new(source);
    visits.TryAdd(source.Definition.Id, 1);
    int previous = Visits(room.Definition.Id);
    visits[room.Definition.Id] = previous + 1;
    room.Arrival = feet;
    room.ArrivalId = entryName;
    room.ArrivalFacing = arriving.Facing;
    if (room.Combat is { } combat && target.Spawn is { } spawn) {
      arriving = combat.Arrive(spawn with { Feet = feet }, resources, preCombatDeaths, actor.Character);
      room.ConfigureArrival(arriving, facing == 0 ? controller.Facing : facing);
      if (resources is null && actor.Character is { } run) combat.SeedCharacterAmmo(run);
      resources = combat.Capture(resources);
      if (previous > 0) combat.EnterAgain();
    }
    if (attachment is Vector2 anchor) room.Physical!.AcceptProp(held!, arriving, anchor, target.Physical ?? target.Spawn?.Physical);
    if (exit.PreserveVelocity && arriving.GravitySign == actor.GravitySign && attachment is null &&
        room.SafeArrivalMotion(arriving, actor.Velocity))
      arriving.Velocity = actor.Velocity;
    arriving.Character = actor.Character;
    actor.Character = null;
    arriving.CharacterPhysical = target.Physical;
    arriving.Character?.CancelInput();
    if (stage?.Abilities == true) arriving.Character?.Resources.Refill();
    if (previous > 0) arriving.Character?.Loadout?.Enter(room.Definition.Id);
    if (arriving.Character is not null) {
      if (Party is null) arriving.Locomotion?.InheritFormLimits(actor.Locomotion, arriving.Grounded);
      else arriving.Locomotion?.InheritPartyLimits(actor.Locomotion, arriving.Grounded);
    }
    if (transfer is not null)
      room.Vehicles!.Accept(transfer, room.Combat!.Player, feet, arriving.Facing, exit.PreserveVelocity);
    if (reviveParty) Party!.ReviveLeader();
    partyArrival?.Invoke(arriving);
    room.TravelOccupancy(arriving);
    room.TravelInteract = false;
    State = resources;
    latched.Remove(source);
    PrimeArrival(room, transfer?.Motor ?? arriving);
    return new(room, arriving, entryName);
  }

  public void RegisterInitialArrival(SceneInstance room, Motor actor) {
    if (!Enabled(room.Definition)) return;
    visits.TryAdd(room.Definition.Id, 1);
    PrimeArrival(room, actor);
  }

  private void PrimeArrival(SceneInstance room, Motor controller) {
    latched[room] = (room.Definition.Markers?.Exits ?? []).Where(e => e.Activation == "overlap" &&
      e.Area.Overlaps(controller.Collider)).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
    if (Progression is not null)
      latched[room].UnionWith((room.Definition.Markers?.Progression ?? []).Where(e => e.Activation == "overlap" &&
        e.Area.Overlaps(controller.Collider)).Select(e => e.Id));
  }

  private void CollectRecovery(SceneInstance scene) {
    foreach (var (key, record) in routedVehicles.ToArray()) {
      if (key.Origin != scene.Definition.Id || record.Host.Definition.Id == key.Origin || record.Vehicle.Actor.Alive ||
          record.Vehicle.Policy.Renewal is (null or "never") && !record.Vehicle.ResetPending || scene.Vehicles is not { } vehicles) continue;
      record.Host.Vehicles?.Remove(record.Vehicle);
      vehicles.Restore(record.Vehicle);
      routedVehicles[key] = (scene, record.Vehicle);
    }
    if (scene.Physical is not { } physical) return;
    foreach (var pair in away.Where(p => p.Key.Scene == scene.Definition.Id && !p.Value.Present &&
        p.Value.ResetPending).ToArray()) {
      physical.RestoreProp(pair.Value);
      away.Remove(pair.Key);
    }
  }

  public void Prepare(TravelTarget target) {
    if (target.Scene.Vehicles is { } vehicles) {
      string id = target.Scene.Definition.Id;
      foreach (var (key, record) in routedVehicles)
        if (key.Origin == id || record.Host.Definition.Id == id) {
          foreach (var existing in vehicles.Vehicles.Where(v => v.Origin == key.Origin &&
              v.Definition.Body.Id == key.Id).ToArray()) vehicles.Remove(existing);
          if (record.Host.Definition.Id == id) vehicles.Restore(record.Vehicle);
        }
    }
    if (target.Scene.Physical is not { } physical) return;
    foreach (var prop in physical.Targets.Where(t => t.Origin == target.Scene.Definition.Id &&
        away.ContainsKey((t.Origin!, t.Id))).ToArray()) physical.RemoveProp(prop);
  }

  private TravelArrival? Reject(string reason) {
    Blocked = reason;
    return null;
  }

  public static bool TryEntry(SceneDefinition scene, string id, out Vector2 feet) {
    feet = scene.Entry;
    if (scene.Markers is not { } markers) return id == "default";
    return markers.Entries.TryGetValue(id == "default" && !markers.Entries.ContainsKey(id)
      ? markers.DefaultEntry : id, out feet);
  }
}
