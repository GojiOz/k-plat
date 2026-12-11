using System.Numerics;

namespace KPlat.Engine;

public sealed partial class CombatScene {
  public PartyRun? Party { get; internal set; }
  public IEnumerable<PartyMember> Allies => Party?.Allies(scene.Definition.Id) ?? [];
  public CombatRules Rules { get; }
  public CombatActor Player { get; private set; }
  public CombatActor Controller => scene.Vehicles?.Occupied?.Actor ?? Player;
  public IReadOnlyList<SpawnState> Spawns => spawnView;
  private readonly List<SpawnState> spawns;
  private readonly IReadOnlyList<SpawnState> spawnView;
  public IReadOnlyList<CombatProjectile> Projectiles => projectiles;
  public IReadOnlyList<CombatEffect> Effects => effects;
  public IReadOnlySet<string> Collected => collected;
  public CheckpointSpec? Checkpoint { get; private set; }
  public int Lives { get; private set; }
  public int TickIndex { get; private set; }
  public int Freeze { get; private set; }
  public long Score { get; private set; }
  public int Deaths { get; private set; }
  public bool RespawnPending { get; private set; }
  public Func<CombatSpawn>? CharacterRespawn { get; set; }
  public bool CanChangeForm => Player.Alive && Player.Hitstun == 0 && !GameOver && !RespawnPending;
  public bool GameOver => Party?.Exhausted == true || Rules.Lives > 0 && Lives == 0;
  public bool GoalOpen => Spawns.Where(s => s.Definition.Spec.Phases is not null).All(s => s.Defeated);
  public bool Won { get; private set; }
  private readonly SceneInstance scene;
  private readonly CombatCatalog catalog;
  private readonly CombatCourse course;
  private readonly List<CombatProjectile> projectiles = [];
  private readonly List<CombatEffect> effects = [];
  private readonly HashSet<string> collected = new(StringComparer.Ordinal);
  private const float Dt = (float)FixedStep.Seconds;

  internal CombatScene(SceneInstance scene, CombatCatalog catalog, CombatRules rules,
    IEnumerable<CombatSpawn> spawns, CombatSpawn player) {
    this.scene = scene;
    this.catalog = catalog;
    course = scene.Definition.Combat!;
    Rules = rules;
    Lives = rules.Lives;
    Player = new(scene, player, player.Feet);
    this.spawns = spawns.OrderBy(s => s.Id, StringComparer.Ordinal)
      .Select(s => {
        CombatValidation.ActorTraversal(s.Id, s.Spec, s.Traversal);
        return new SpawnState(s, new(scene, s, s.Feet));
      }).ToList();
    spawnView = this.spawns.AsReadOnly();
    foreach (var spawn in Spawns) scene.Physical?.AddActor(spawn.Actor!);
  }

  internal Motor Arrive(CombatSpawn spawn, ControlledState? state, int priorDeaths, CharacterRun? arrivingCharacter = null) {
    projectiles.Clear();
    Player = new(scene, spawn, spawn.Feet);
    if (arrivingCharacter?.Rpg is not null) Player.Motor.Character = arrivingCharacter;
    if (state is not null) UseControlled(state);
    else Deaths = priorDeaths;
    Freeze = 0;
    RespawnPending = false;
    return Player.Motor;
  }

  internal ControlledState Capture(ControlledState? prior) => new(Player.Hp,
    Player.Ammo ?? Player.StoredAmmo ?? prior?.Ammo,
    Rules.Lives == 0 ? prior?.Lives ?? 0 : Lives, Score, Deaths, Player.Iframes, Party is null && Player.Motor.Character?.Loadout is null ? 0 : RemainingRecovery(Player),
    Player.Motor.Character?.Loadout is not null || prior?.LoadoutLives == true,
    Rules.Lives > 0 || prior?.FiniteLives == true);

  internal static ControlledState CaptureMember(CombatActor actor, ControlledState? prior) =>
    new(actor.Hp, actor.Ammo ?? actor.StoredAmmo ?? prior?.Ammo, 0, 0, 0, actor.Iframes, RemainingRecovery(actor));

  internal CombatActor CreatePartyActor(CombatSpawn spawn) => new(scene, spawn, spawn.Feet);

  internal void SetPartyPlayer(CombatActor actor) => Player = actor;

  public void SeedCharacterAmmo(CharacterRun run) {
    Player.StoredAmmo = run.InitialFiniteAmmo;
    if (Player.Ammo.HasValue) Player.Ammo = Player.StoredAmmo ?? 0;
  }

  internal void UseControlled(ControlledState state) {
    Player.Hp = Math.Min(Player.MaxHp, state.Hp);
    if (Player.Ammo.HasValue) Player.Ammo = Math.Min(9999, state.Ammo ?? 0);
    Player.StoredAmmo = state.Ammo;
    Player.Iframes = state.Iframes;
    Player.Cooldown = Math.Max(Player.Cooldown, state.LoadoutCooldown);
    Lives = Rules.Lives == 0 ? 0 : state.LoadoutLives ? state.Lives : Math.Min(Rules.Lives, state.Lives);
    Score = state.Score;
    Deaths = state.Deaths;
  }

  internal void Depart() {
    CancelInput();
    projectiles.Clear();
  }

  internal void EnterAgain() {
    foreach (SpawnState spawn in Spawns)
      if (spawn.Defeated && spawn.Definition.Policy.Respawn == "reentry") spawn.Pending = true;
  }

  internal void Restore(HashSet<string> pickups, HashSet<string> rewarded, HashSet<string> defeated) {
    collected.UnionWith(pickups);
    foreach (var spawn in Spawns) {
      spawn.Rewarded |= rewarded.Contains(spawn.Definition.Id);
      if (!defeated.Contains(spawn.Definition.Id) || spawn.Actor is not { } actor) continue;
      scene.Physical?.RemoveActor(actor);
      spawn.Actor = null;
    }
  }

  private static void ApplyHitstunGravity(Motor motor, Tuning tuning) {
    int sign = motor.GravitySign;
    float gravity = sign < 0 ? tuning.Gravity * motor.Locomotion!.Settings.InvertedGravity : tuning.Gravity;
    motor.Velocity = motor.Velocity with {
      Y = sign * Math.Min(tuning.FallSpeed, sign * motor.Velocity.Y + gravity * Dt)
    };
  }

  private bool CanTarget(string owner, string team, string targets, CombatActor actor) =>
    actor.Alive && owner != actor.Spawn.Id &&
    !(Party is not null && owner.StartsWith("party/", StringComparison.Ordinal) && team == actor.Spec.Team) &&
    !(scene.Vehicles?.Occupied is { } occupied && actor == occupied.Actor && owner == Player.Spawn.Id) &&
    (targets == "all" || (targets == "allies") == (team == actor.Spec.Team));

  public void CancelInput() {
    Controller.Charge = 0;
    Controller.Motor.Locomotion?.CancelInput();
    if (Controller.Attack is { } controlledAttack) controlledAttack.ChainQueued = false;
    Player.Charge = 0;
    Player.Motor.Locomotion?.CancelInput();
    if (Player.Attack is { } attack) attack.ChainQueued = false;
  }

  private CharacterRun? Credit(CombatActor actor) => actor.Motor.Character ??
    (scene.Vehicles?.Occupied?.Actor == actor ? Player.Motor.Character : null);

  public void RefreshRpg() {
    Player.Motor.Character?.Rpg?.ApplyHealth(Player);
    foreach (var member in Party?.Allies(scene.Definition.Id) ?? [])
      if (member.Body is { } ally) member.Character.Rpg?.ApplyHealth(ally);
  }

  private bool Damage(CombatActor target, float power, string type, Vector2 impulse, int stop, bool lethal = false, bool routed = false, CharacterRun? credit = null) {
    if (!routed && scene.Vehicles?.Occupied is { } occupied && target == occupied.Actor) {
      if (occupied.Policy.Damage == "pilot")
        return Damage(Player, power, type, impulse, stop, lethal, true);
      if (occupied.Policy.Damage == "both")
        Damage(Player, power, type, impulse, stop, lethal, true);
    }
    var character = target.Motor.Character;
    var loadout = character?.Loadout;
    if (!lethal && loadout?.Blocks(type) == true) return false;
    float scale = (target.Spec.Resistance?.GetValueOrDefault(type, 1) ?? 1) *
      (lethal ? 1 : loadout?.Modifiers(character!.Form).Resistance ?? 1);
    if (!lethal && character?.Rpg is { } rpg && scale > 0) scale = rpg.Resolve("resistance", scale, 0, 100);
    if (!target.Alive || !target.Vulnerable || target.Iframes > 0 || scale <= 0 || !lethal && power <= 0) return false;
    bool fatal = lethal || target.Policy.Damage == "oneHit" || loadout is not null && power * scale >= target.Hp;
    bool absorbed = character?.Damage(fatal) == true;
    if (!absorbed) target.Hp = lethal || target.Policy.Damage == "oneHit" ? 0 : Math.Max(0, target.Hp - power * scale);
    if (!target.Alive) target.DefeatedBy = credit;
    loadout?.Damage();
    target.Iframes = target.Policy.Iframes == 0 ? 0 : target.Policy.Iframes + 1;
    target.Charge = 0;
    target.Motor.Locomotion?.CancelMotion();
    target.Flash = 10;
    effects.Add(new(target.Motor.Feet - new Vector2(0, target.Spec.Height / 2), !target.Alive, TickIndex + 20));
    if (impulse != Vector2.Zero) {
      target.Motor.Impulse(impulse);
      target.Hitstun = 8;
    }
    Freeze = Math.Max(Freeze, stop);
    if (!target.Alive || target.Motor.Character?.PendingReturn == true) target.Attack = null;
    if (target == Player && (target.Spawn.Physical ?? scene.Physical?.Definition.Player)?.Values.DropOnDamage == true)
      scene.Physical?.Drop(target.Motor);
    return true;
  }

  internal void GrantPickup(LoadoutPickupSpec pickup) {
    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + pickup.Health);
    if (Rules.Lives > 0) Lives = Math.Min(9999, Lives + pickup.Lives);
    Score += pickup.Score;
  }

  private bool DamageMove(CombatActor target, MoveSpec move, int facing, CharacterRun? credit) =>
    Damage(target, move.Damage, move.DamageType, new(facing * move.KnockX, -move.KnockY), move.HitStop, credit: credit);

  private void Die() {
    scene.Vehicles?.Death();
    Deaths++;
    if (Rules.Lives > 0) Lives--;
    projectiles.Clear();
    Freeze = 0;
    CancelInput();
    scene.Physical?.RequestReset();
    scene.Environment?.RequestReset();
    if (Party?.DefeatLeader(scene, this) == true) {
      scene.TravelOccupancy(Player.Alive ? Player.Motor : null);
      return;
    }
    if (GameOver) {
      Player.Motor.Character?.Loadout?.Death();
      return;
    }
    if (Rules.Death == "checkpoint" && Checkpoint is not null)
      foreach (SpawnState spawn in Spawns)
        if (spawn.Defeated && spawn.Definition.Policy.Respawn == "checkpoint") spawn.Pending = true;
    Player.Motor.Character?.Death();
    ReplacePlayer(CharacterRespawn?.Invoke() ?? Player.Spawn);
  }

  private void EnemyInput(CombatActor actor) {
    if (actor.Boss is not null) {
      float fraction = actor.Hp / actor.MaxHp;
      int phase = fraction <= actor.Spec.Phases![1].Threshold ? 1 : 0;
      if (phase != actor.PhaseIndex) {
        actor.PhaseIndex = phase;
        actor.PhaseAge = 0;
        actor.Attack = null;
        actor.Cooldown = 0;
      }
    }

    ActorSpec spec = actor.Spec;
    string behavior = actor.Boss?.Behavior ?? spec.Behavior;
    var target = Allies.Where(m => Party!.Policy(scene, m).EnemyTarget == true)
      .Select(m => m.Body!).Prepend(Controller).Where(a => a.Alive && a.Spec.Team != actor.Spec.Team)
      .OrderBy(a => Vector2.DistanceSquared(actor.Motor.Feet, a.Motor.Feet)).FirstOrDefault() ?? Controller;
    Vector2 offset = target.Motor.Feet - actor.Motor.Feet;
    float distance = offset.Length();
    actor.Aggro = distance <= (actor.Aggro ? spec.Deaggro : spec.Sight);
    int toward = offset.X < 0 ? -1 : 1;
    if (actor.Aggro && behavior != "patrol" && actor.Attack is null) actor.Direction = toward;
    if (actor.Aggro && distance <= spec.Range && target.Alive)
      Start(actor, actor.Boss?.Attack ?? spec.Attack, actor.Direction, Actions.None);
    if (actor.Hitstun > 0) {
      actor.Motor.Locomotion?.Exotic.Advance(actor.Motor);
      if (behavior != "airborne") ApplyHitstunGravity(actor.Motor, actor.Spawn.Movement);
      scene.Move(actor.Motor, Dt);
      return;
    }
    if (behavior == "airborne") {
      Vector2 roamTarget = actor.Spawn.Feet + new Vector2(
        MathF.Sin(TickIndex / 42f), MathF.Sin(TickIndex / 21f) * 0.35f) * spec.Roam;
      actor.Motor.Velocity = Vector2.Clamp((roamTarget - actor.Motor.Feet) * 4, new(-1200), new(1200));
      scene.Move(actor.Motor, Dt);
      return;
    }
    bool walking = actor.Attack is null && (behavior == "patrol" || behavior == "pursue" && actor.Aggro);
    if (walking) {
      if (behavior == "patrol" && (Math.Abs(actor.Motor.Feet.X - actor.Spawn.Feet.X) >= spec.Roam &&
          (actor.Motor.Feet.X - actor.Spawn.Feet.X) * actor.Direction > 0 ||
          spec.TurnAtWall && actor.Motor.WallNormal.X * actor.Direction < 0)) actor.Direction *= -1;
      if (spec.TurnAtLedge && actor.Motor.Grounded && !GroundAhead(actor)) {
        if (behavior == "patrol") actor.Direction *= -1;
        walking = behavior == "patrol" && GroundAhead(actor);
      }
    }
    actor.Motor.Tick(scene, actor.Spawn.Movement,
      walking ? actor.Direction < 0 ? Actions.Left : Actions.Right : Actions.None, Actions.None);
  }

  private bool GroundAhead(CombatActor actor) {
    float x = actor.Motor.Feet.X + actor.Direction * (actor.Motor.Size.X / 2 + 12);
    return scene.Geometry.Any(s => x >= s.Bounds.X && x <= s.Bounds.Right &&
      (actor.Motor.GravitySign < 0 ? s.Surface == Surface.Solid &&
        Math.Abs(s.Bounds.Bottom - actor.Motor.Collider.Y) <= 18 :
        Math.Abs(s.Floor(x) - actor.Motor.Feet.Y) <= 18));
  }

  private void MoveAttack(CombatActor actor, CombatActor[] actors) {
    if (actor.Attack is not { } attack) return;
    if (attack.Phase == "active") {
      if (actor.Hitbox is Box hit) {
        scene.Environment?.Melee(actor.Spec.Team, new(actor.Motor.Feet.X, hit.Y + hit.Height / 2),
          hit, attack.Spec, attack.Hits);
        foreach (CombatActor target in actors)
          if (CanTarget(actor.Spawn.Id, actor.Spec.Team, attack.Spec.Targets, target) && hit.Overlaps(target.Hurtbox) &&
              (attack.Spec.Repeat || !attack.Hits.Contains(target.Spawn.Id)) &&
              DamageMove(target, attack.Spec, attack.Facing, Credit(actor))) attack.Hits.Add(target.Spawn.Id);
      } else if (attack.Age == attack.Spec.Startup && attack.Spec.Projectile is string id) {
        ProjectileSpec spec = catalog.Projectiles[id];
        Vector2 mount = actor.Motor.LocalPoint(new((attack.Weapon?.MuzzleX ?? actor.Spec.MuzzleX) * attack.Facing, attack.Weapon?.MuzzleY ?? actor.Spec.MuzzleY));
        Vector2 origin = mount;
        if (spec.Terrain) {
          Vector2 center = actor.Motor.Center;
          var muzzle = WallHit(center, mount - center, spec.Radius, false);
          if (muzzle.Shape is Shape obstruction) {
            if (scene.Environment is { } environment) {
              environment.Projectile(obstruction.Id, actor.Spec.Team, attack.Spec.Damage);
              return;
            }
            origin = center + (mount - center) * muzzle.Time;
          }
        }
        projectiles.Add(new(actor.Spawn.Id, actor.Spec.Team, origin, attack.Aim * spec.Speed, spec, attack.Spec) { Credit = Credit(actor) });
        projectiles[^1].Born = TickIndex;
      }
    }
  }

  private void MoveProjectile(CombatProjectile p, CombatActor[] actors) {
    Vector2 delta = p.Velocity * Dt;
    var terrain = p.Spec.Terrain ? WallHit(p.Position, delta, p.Spec.Radius, p.Born != TickIndex)
      : (Time: float.PositiveInfinity, Shape: (Shape?)null);
    float wall = terrain.Time;
    p.Previous = p.Position;
    var hits = actors.Where(a => CanTarget(p.Owner, p.Team, p.Move.Targets, a) && !p.Hits.Contains(a.Spawn.Id))
      .Select(a => (Actor: a, Time: ProjectileSweep.Time(p.Position,
        delta - new Vector2(a.Hurtbox.X - a.PreviousHurtbox.X, a.Hurtbox.Y - a.PreviousHurtbox.Y),
        a.PreviousHurtbox, p.Spec.Radius)))
      .Where(h => h.Time <= 1 && h.Time < wall)
      .OrderBy(h => h.Time).ThenBy(h => h.Actor.Spawn.Id, StringComparer.Ordinal);
    foreach (var hit in hits) {
      DamageMove(hit.Actor, p.Move, p.Velocity.X < 0 ? -1 : 1, p.Credit);
      p.Hits.Add(hit.Actor.Spawn.Id);
      if (!p.Spec.Pierce) {
        p.Position += delta * hit.Time;
        p.Remaining = 0;
        return;
      }
    }
    if (terrain.Shape is Shape obstruction)
      scene.Environment?.Projectile(obstruction.Id, p.Team, p.Move.Damage);
    p.Position += delta * Math.Min(1, wall);
    p.Remaining = float.IsFinite(wall) ? 0 : p.Remaining - 1;
  }

  private void PlayerInput(CombatActor actor, Tuning tuning, Actions held, Actions pressed, Actions released, bool move = true, Actions attackMask = (Actions)(-1)) {
    if (actor.Hitstun > 0) {
      var motor = actor.Motor;
      motor.Locomotion?.Exotic.Advance(motor);
      ApplyHitstunGravity(motor, tuning);
      if (move) scene.Move(actor.Motor, Dt);
      if (actor.Motor.IsCrouched && scene.CanStand(actor.Motor)) actor.Motor.StanceHeight = 0;
      actor.Charge = 0;
      return;
    }
    if (move) actor.Motor.Tick(scene, scene.Physical?.Tune(actor.Motor, tuning) ?? tuning, held, pressed, released);
    if (move && actor.Motor.Locomotion is { SlamLanding: { } landed } locomotion)
      scene.Environment?.Slam(actor.Motor, landed, locomotion.Settings.SlamDamage);
    held &= attackMask;
    pressed &= attackMask;
    released &= attackMask;
    var owner = actor.Motor.Character;
    var loadout = owner?.Loadout;
    int step = (pressed.HasFlag(Actions.NextWeapon) ? 1 : 0) - (pressed.HasFlag(Actions.PreviousWeapon) ? 1 : 0);
    bool switched = step != 0 && owner?.PendingReturn != true && loadout?.Cycle(owner!.Form, step,
      actor.Attack is not null, scene.Physical?.Carrier == actor.Motor,
      actor.Motor.Locomotion?.Mode is "flight" or "dash" or "slide" or "pull" or "swing" or "swim" or "climb") == true;
    if (switched) CancelInput();
    if (owner?.PendingReturn == true || actor.Motor.Locomotion?.AllowsAttack == false) {
      actor.Charge = 0;
      actor.Attack = null;
      return;
    }
    if (switched) return;
    var weapon = loadout?.Weapon(owner!.Form);
    var meleeWeapon = weapon?.ReplaceMelee == true ? weapon : null;
    var rangedWeapon = weapon?.ReplaceRanged == true ? weapon : null;
    string? melee = meleeWeapon is null ? actor.Spec.Melee : meleeWeapon.Melee;
    string? air = meleeWeapon is null ? actor.Spec.AirMelee : meleeWeapon.AirMelee;
    string? shot = rangedWeapon is null ? actor.Spec.Shot : rangedWeapon.Shot;
    string? chargedShot = rangedWeapon is null ? actor.Spec.Charged : rangedWeapon.Charged;
    int chargeTicks = rangedWeapon?.ChargeTicks ?? actor.Spec.ChargeTicks;
    int facing = actor.Motor.Facing;
    if (pressed.HasFlag(Actions.Primary)) {
      if (actor.Attack is { Phase: "recovery", Spec.Chain: not null } attack)
        attack.ChainQueued = true;
      else
        Start(actor, actor.Motor.Grounded ? melee : air ?? melee, facing, held, weapon: meleeWeapon);
    }
    bool secondary = pressed.HasFlag(Actions.Secondary);
    if (chargedShot is null) {
      if (secondary) Start(actor, shot, facing, held, weapon: rangedWeapon);
    } else {
      bool down = held.HasFlag(Actions.Secondary);
      bool release = released.HasFlag(Actions.Secondary);
      if (release && actor.Charge > 0) FireCharge();
      if (secondary || actor.Charge > 0 && down)
        actor.Charge = Math.Min(chargeTicks, actor.Charge + 1);
      if (!down && actor.Charge > 0) FireCharge();

      void FireCharge() {
        bool charged = actor.Charge >= chargeTicks;
        Start(actor, charged ? chargedShot : shot, facing, held,
          charged ? AbilityAction.ChargedShot : AbilityAction.Shot, rangedWeapon);
        actor.Charge = 0;
      }
    }
    if (pressed.HasFlag(Actions.Special)) Start(actor, rangedWeapon?.Special ?? shot, facing, held, weapon: rangedWeapon);
  }

  private void Renew(Box view) {
    foreach (SpawnState spawn in Spawns) {
      if (!spawn.Defeated) continue;
      CombatSpawn definition = spawn.Definition;
      ResolvedActorPolicy policy = definition.Policy;
      Vector2 size = new(definition.Spec.Width, definition.Spec.Height);
      Box body = new(definition.Feet.X - size.X / 2, definition.Feet.Y - size.Y, size.X, size.Y);
      if (policy.Respawn == "timed" && !spawn.NewlyDefeated) {
        spawn.Remaining = Math.Max(0, spawn.Remaining - 1);
        spawn.Pending |= spawn.Remaining == 0;
      }
      if (policy.Respawn == "camera") {
        float m = policy.Margin;
        Box outer = new(view.X - m, view.Y - m, view.Width + 2 * m, view.Height + 2 * m);
        if (!outer.Overlaps(body)) spawn.CameraExited = true;
        spawn.Pending = spawn.CameraExited && view.Overlaps(body);
      }
      spawn.NewlyDefeated = false;
      if (!spawn.Pending || body.Overlaps(Player.Motor.Collider) ||
          !scene.SafeArrival(definition.Feet, size)) continue;
      spawn.Actor = new(scene, definition, definition.Feet);
      scene.Physical?.AddActor(spawn.Actor);
      spawn.Pending = spawn.CameraExited = false;
    }
  }

  private static int RemainingRecovery(CombatActor actor) => actor.Attack is { } attack
    ? Math.Max(actor.Cooldown, attack.Spec.Startup + attack.Spec.Active + attack.Spec.Recovery - attack.Age + attack.Spec.Cooldown + 1)
    : actor.Cooldown;

  private void ReplacePlayer(CombatSpawn definition) {
    if (Player.Motor.Character is not null && scene.Arrival is Vector2 actualEntry)
      definition = definition with { Feet = actualEntry };
    Vector2 feet = Rules.Death == "checkpoint" && Checkpoint is { } checkpoint
      ? new(checkpoint.X, checkpoint.Y) : definition.Feet;
    Vector2 size = new(definition.Spec.Width, definition.Spec.Height);
    if (!Fits(feet)) feet = definition.Feet;
    if (!Fits(feet) && scene.Arrival is null && scene.Physical is not null) {
      // Move the respawn horizontally along the authored entry floor until it clears displaced bodies.
      for (int i = 1; i <= 64; i++) {
        float offset = ((i + 1) / 2) * (i % 2 == 1 ? 16 : -16);
        Vector2 candidate = definition.Feet + new Vector2(offset, 0);
        if (!Fits(candidate)) continue;
        feet = candidate;
        break;
      }
    }
    if ((scene.Arrival.HasValue || Player.Motor.Character is not null) && !Fits(feet)) {
      RespawnPending = true;
      return;
    }
    RespawnPending = false;
    var character = Player.Motor.Character;
    int recovery = character?.Loadout is null ? 0 : RemainingRecovery(Player);
    if (character is not null && scene.Arrival is Vector2 arrival) definition = definition with { Feet = arrival };
    Player = new(scene, definition, feet) { Iframes = Rules.SpawnIframes == 0 ? 0 : Rules.SpawnIframes + 1, Cooldown = recovery };
    Player.Motor.Character = character;
    if (character?.Rpg is not null) Player.Hp = Player.MaxHp;
    Party?.AttachLeader(scene);
    if (scene.Arrival.HasValue) scene.ConfigureArrival(Player.Motor, scene.ArrivalFacing);

    bool Fits(Vector2 position) => (scene.Arrival.HasValue ? scene.SafeArrival(position, size) : scene.Safe(position, size)) &&
      scene.Physical?.CanPlace(new(position.X - size.X / 2, position.Y - size.Y, size.X, size.Y)) != false;
  }

  private void ResolveContact(CombatActor[] enemies) {
    var previous = Controller.PreviousHurtbox;
    var current = Controller.Hurtbox;
    foreach (CombatActor enemy in enemies) {
      if (!Controller.Alive || !enemy.Alive || Controller.Spec.Team == enemy.Spec.Team || TopRide(enemy) ||
          scene.Physical?.Target(enemy.Motor)?.Settings.Values is { Rideable: true, Top: "contact" }) continue;
      Box before = enemy.PreviousHurtbox;
      Box after = enemy.Hurtbox;
      float start = previous.Bottom - before.Y;
      float end = current.Bottom - after.Y;
      bool slam = Controller.Motor.Locomotion?.SlamStep == true;
      float power = slam ? Controller.Motor.Locomotion!.Settings.SlamDamage : Controller.Spec.Stomp;
      if (Controller.Motor.GravitySign > 0 && Controller.Motor.Locomotion?.Exotic.Face is null &&
          power > 0 && enemy.Spec.Stompable && current.Bottom > previous.Bottom &&
          start <= 0 && end >= 0 && end > start) {
        float t = -start / (end - start);
        float playerX = previous.X + t * (current.X - previous.X);
        float enemyX = before.X + t * (after.X - before.X);
        if (playerX < enemyX + after.Width && playerX + current.Width > enemyX &&
            Damage(enemy, Credit(Controller)?.Rpg?.Resolve("damage", power, 0, 10000) ?? power,
              slam ? "slam" : "stomp", Vector2.Zero, 0, credit: Credit(Controller))) {
          Controller.Motor.Impulse(new(Controller.Motor.Velocity.X, -Controller.Spec.Bounce));
          Controller.Motor.Locomotion?.RefillAfterBounce();
          return;
        }
      }
    }
    foreach (CombatActor enemy in enemies)
      if (enemy.Alive && !TopRide(enemy) && Controller.Spec.Team != enemy.Spec.Team && current.Overlaps(enemy.Hurtbox))
        Damage(Controller, enemy.Spec.Contact, "contact",
          new(Controller.Motor.Feet.X < enemy.Motor.Feet.X ? -300 : 300, -240), 0);
  }

  private bool TopRide(CombatActor actor) => scene.Physical?.Target(actor.Motor) is { } target &&
    Controller.Motor.Support?.Id == target.Id;

  private void Start(CombatActor actor, string? id, int facing, Actions held, AbilityAction? requestedAction = null,
    WeaponSpec? weapon = null) {
    if (id is null || actor.Attack is not null || actor.Cooldown > 0 || actor.Hitstun > 0) return;
    MoveSpec move = catalog.Moves[id];
    var owner = actor.Motor.Character;
    var loadout = owner?.Loadout;
    bool legacyCost = weapon is null || weapon.LegacyCost;
    if ((move.Restriction == "ground" && !actor.Motor.Grounded) ||
        (move.Restriction == "air" && actor.Motor.Grounded) || legacyCost && actor.Ammo < move.AmmoCost ||
        weapon is not null && !loadout!.CanPay(weapon, move.AmmoCost)) return;
    var action = requestedAction ?? (move.Projectile is null ? AbilityAction.Melee : AbilityAction.Shot);
    if (!(weapon?.Actions?.GetValueOrDefault(action) is { } binding
        ? owner?.CanUse(action, binding: binding) == true : actor.Motor.UseAbility(action))) return;
    if (legacyCost) actor.Ammo -= move.AmmoCost;
    if (weapon is not null) loadout!.Pay(weapon, move.AmmoCost);
    if (loadout is not null) move = move with { Damage = move.Damage * loadout.Modifiers(owner!.Form).Damage };
    if (Credit(actor)?.Rpg is { } rpg) move = move with { Damage = rpg.Resolve("damage", move.Damage, 0, 10000) };
    loadout?.AttackStarted();
    int y = 0, x = facing;
    if (move.Projectile is string projectile && catalog.Projectiles[projectile].Aim == "eightWay") {
      y = (held.HasFlag(Actions.Down) ? 1 : 0) - (held.HasFlag(Actions.Up) ? 1 : 0);
      if (y != 0)
        x = (held.HasFlag(Actions.Right) ? 1 : 0) - (held.HasFlag(Actions.Left) ? 1 : 0);
    }
    actor.Attack = new(id, move, Vector2.Normalize(new Vector2(x, y)), facing) { Weapon = weapon };
  }

  internal Motor ChangeForm(CombatSpawn definition, int iframes, Motor motor) {
    var member = Party?.Owner(motor);
    CombatActor old = member?.Body ?? Player;
    if (member is not null) definition = PartyRun.Spawn(member, definition, motor.Feet);
    if (old == Player && scene.Arrival is Vector2 arrival) definition = definition with { Feet = arrival };
    var resources = CaptureMember(old, null);
    var replacement = new CombatActor(scene, definition, old.Motor.Feet) {
      Hp = Math.Min(old.Hp, definition.Policy.Damage == "oneHit" ? 1 :
        old.Motor.Character?.Rpg?.Resolve("hp", definition.Policy.Hp, 1, 100000) ?? definition.Policy.Hp),
      StoredAmmo = resources.Ammo,
      Iframes = Math.Max(old.Iframes, iframes == 0 ? 0 : iframes + 1),
      Cooldown = RemainingRecovery(old),
      Hitstun = old.Hitstun,
      Flash = old.Flash
    };
    if (replacement.Ammo.HasValue) replacement.Ammo = resources.Ammo ?? 0;
    if (member is not null) Party!.ReplaceBody(member, replacement);
    if (old == Player) Player = replacement;
    return replacement.Motor;
  }

  public bool SwitchPlayer(CombatSpawn definition) {
    if (GameOver) return false;
    if (scene.Arrival is Vector2 arrival) definition = definition with { Feet = arrival };
    CombatActor old = Player;
    Vector2 size = new(definition.Spec.Width, definition.Spec.Height);
    Vector2 feet = old.Motor.Feet;
    Box body = new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
    if (scene.Physical is { } physical) {
      if (!scene.Safe(feet, size) || !physical.CanPlace(body) ||
          scene.Definition.Traversal?.Enabled == true && physical.Carrier == old.Motor &&
          physical.Carried!.Motor.Collider.Overlaps(body)) return false;
      physical.Drop(old.Motor, size.X);
    } else if (!scene.Safe(feet, size)) {
      if (scene.Definition.Traversal?.Enabled == true) return false;
      feet = definition.Feet;
    }
    Player = new(scene, definition, feet) { Iframes = old.Iframes, Flash = old.Flash };
    Player.Hp = Player.MaxHp * (old.Hp / old.MaxHp);
    Player.StoredAmmo = old.Ammo ?? old.StoredAmmo;
    if (Player.Ammo is not null)
      Player.Ammo = Player.StoredAmmo ?? Player.Ammo;
    projectiles.RemoveAll(p => p.Owner == definition.Id);
    return true;
  }

  public void Tick(Tuning tuning, Actions held, Actions pressed, Func<Box> updateView, Actions released = Actions.None) {
    scene.TravelInteract = false;
    if (GameOver) return;
    if (Freeze > 0) {
      Freeze--;
      CancelInput();
      return;
    }
    if (RespawnPending) {
      scene.TickVacant(Player.Spawn.Feet, Player.Motor.Size);
      ReplacePlayer(CharacterRespawn?.Invoke() ?? Player.Spawn);
      return;
    }
    TickIndex++;
    effects.RemoveAll(e => e.Expires <= TickIndex);
    var vehicles = scene.Vehicles;
    var previousVehicle = vehicles?.Occupied;
    vehicles?.Board(Player, pressed);
    var occupied = vehicles?.Occupied;
    if (previousVehicle != occupied) {
      const Actions edges = Actions.Primary | Actions.Secondary | Actions.Special | Actions.Jump |
        Actions.Traversal | Actions.Dash | Actions.Grapple | Actions.Context | Actions.Grab;
      held &= ~edges;
      pressed &= ~edges;
      released &= ~edges;
    }
    CombatActor[] enemies = Spawns.Select(s => s.Actor).OfType<CombatActor>().Where(a => a.Alive).ToArray();
    CombatActor[] machines = vehicles?.Vehicles.Where(v => v.Actor.Alive).Select(v => v.Actor).ToArray() ?? [];
    var companions = Allies.ToArray();
    foreach (var member in companions) Party!.AdvanceAlly(scene, member);
    CombatActor[] actors = [Player, ..companions.Select(m => m.Body!), ..enemies, ..machines];
    foreach (CombatActor actor in actors) {
      actor.PreviousHurtbox = actor.Hurtbox;
      if (scene.Physical?.Excluded(actor.Motor) == true) continue;
      actor.Motor.LocalResources?.Tick(actor.Motor.Grounded);
      actor.Iframes = Math.Max(0, actor.Iframes - 1);
      actor.Flash = Math.Max(0, actor.Flash - 1);
      actor.Cooldown = Math.Max(0, actor.Cooldown - 1);
    }
    EnvironmentScene? environment = scene.Environment;
    PhysicalScene? physical = scene.Physical;
    List<EnvironmentBody> bodies = environment is null ? [] : actors
      .Where(a => (occupied is null || a != Player) && physical?.Excluded(a.Motor) != true)
      .Select(a => {
        var policy = vehicles?.Vehicles.FirstOrDefault(v => v.Actor == a)?.Policy;
        var member = companions.FirstOrDefault(m => m.Body == a);
        var allyPolicy = member is null ? null : Party!.Policy(scene, member);
        return new EnvironmentBody(a.Motor, a.Spec.Team, Plate: (policy?.Plate ?? allyPolicy?.Plate) != false,
          PlateMass: policy?.PlateMass ?? allyPolicy?.PlateMass);
      }).ToList();
    Vector2 safeFeet = Rules.Death == "checkpoint" && Checkpoint is { } safe
      ? new(safe.X, safe.Y) : Player.Spawn.Feet;
    Vector2 size = Player.Motor.Size;
    Box reserve = new(safeFeet.X - size.X / 2, safeFeet.Y - size.Y, size.X, size.Y);
    physical?.Begin(Controller.Motor, Controller.Spawn.Physical ?? physical.Definition.Actor(true, Controller.Spec.Physical, null),
      Controller.Spec.Team, reserve);
    if (environment is not null) physical?.AddBodies(bodies);
    environment?.Begin(bodies.ToArray(), reserve);
    vehicles?.Sync(Player);
    if (occupied is not null) {
      if (pressed.HasFlag(Actions.Context)) pressed |= Actions.Interact;
      pressed &= ~(Actions.Context | Actions.Grab);
      held &= ~(Actions.Context | Actions.Grab);
    }
    pressed = scene.PendingFormInteraction(Player.Motor, pressed);
    if (Player.Hitstun == 0) pressed = scene.CarryContext(Player.Motor, pressed);
    pressed = (occupied is null ? physical?.Input(Player.Motor, held, pressed, Player.Hitstun > 0) : null) ??
      (pressed.HasFlag(Actions.Context) ? pressed | Actions.Interact : pressed);
    foreach (CombatActor actor in enemies.Where(Rides))
      if (Active(actor)) {
        Vector2 start = actor.Motor.Feet;
        Shape? support = actor.Motor.Support;
        EnemyInput(actor);
        physical!.TransportRider(Controller.Motor, actor.Motor, actor.Spawn.Id, start, support);
      }
    if (occupied is null) PlayerInput(Player, tuning, held, pressed, released);
    else {
      vehicles!.Input(occupied, ref held, ref pressed);
      const Actions attacks = Actions.Primary | Actions.Secondary | Actions.Special;
      Actions vehicleAttacks = occupied.Policy.Attacks switch {
        "vehicle" => attacks, "split" => Actions.Secondary, _ => Actions.None
      };
      Actions pilotAttacks = occupied.Policy.Attacks switch {
        "pilot" => attacks, "split" => Actions.Primary | Actions.Special, _ => Actions.None
      };
      PlayerInput(occupied.Actor, occupied.Actor.Spawn.Movement, held, pressed, released,
        attackMask: ~(attacks & ~vehicleAttacks));
      vehicles.Sync(Player);
      if (pilotAttacks != Actions.None)
        PlayerInput(Player, tuning, held & pilotAttacks, pressed & (pilotAttacks | Actions.NextWeapon | Actions.PreviousWeapon),
          released & pilotAttacks, false);
    }
    if (vehicles is not null)
      foreach (var parked in vehicles.Vehicles.Where(v => v != occupied && v.Actor.Alive)) {
        if (parked.Actor.Spec.Behavior != "stationary") EnemyInput(parked.Actor);
        else parked.Motor.Tick(scene, parked.Actor.Spawn.Movement, Actions.None, Actions.None);
      }
    foreach (var member in companions) {
      var ally = member.Body!;
      var policy = Party!.Policy(scene, member);
      var movement = member.Character.Tune(ally.Spawn.Movement);
      float walk = Math.Min(movement.WalkSpeed, policy.Speed!.Value);
      movement = movement with { WalkSpeed = walk };
      var (aiHeld, aiPressed) = CompanionInput.Decide(scene, member, Controller, enemies, policy, movement, TickIndex);
      PlayerInput(ally, movement, aiHeld, aiPressed, Actions.None);
    }
    foreach (CombatActor actor in enemies.Where(a => !Rides(a)))
      if (Active(actor)) EnemyInput(actor);
    physical?.Tick((throwable, target, power) => {
      var rule = throwable.Settings.Values;
      return Damage(target, power, rule.DamageType!,
        new(MathF.Sign(throwable.Motor.Velocity.X) * rule.Knock!.Value, -rule.Knock.Value * 0.5f), 0, credit: throwable.ThrowCredit);
    }, (throwable, power) => Damage(throwable.Actor!, power, throwable.Settings.Values.DamageType!, Vector2.Zero, 0, credit: throwable.ThrowCredit));
    environment?.TickSurfaces(Alive);
    CombatActor[] contacts = enemies.Where(Active).ToArray();
    ResolveContact(contacts);
    foreach (var member in companions) {
      var ally = member.Body!;
      foreach (var enemy in contacts)
        if (enemy.Alive && ally.Spec.Team != enemy.Spec.Team && ally.Hurtbox.Overlaps(enemy.Hurtbox))
          Damage(ally, enemy.Spec.Contact, "contact",
            new(ally.Motor.Feet.X < enemy.Motor.Feet.X ? -300 : 300, -240), 0);
    }
    CombatActor[] hittable = actors.Where(a => (occupied is null || a != Player) && physical?.Excluded(a.Motor) != true).ToArray();
    foreach (CombatActor actor in actors) {
      if (physical?.Excluded(actor.Motor) != true) actor.Hitstun = Math.Max(0, actor.Hitstun - 1);
      if (!actor.Alive || !Active(actor)) continue;
      MoveAttack(actor, hittable);
      if (actor.Attack is { } attack && ++attack.Age >= attack.Spec.Startup + attack.Spec.Active + attack.Spec.Recovery) {
        actor.Attack = null;
        if (attack.ChainQueued) Start(actor, attack.Spec.Chain, attack.Facing, actor == Controller ? held : Actions.None, weapon: attack.Weapon);
        if (actor.Attack is null) actor.Cooldown = attack.Spec.Cooldown + 1;
      }

    }
    foreach (CombatProjectile projectile in projectiles) MoveProjectile(projectile, hittable);
    projectiles.RemoveAll(p => p.Remaining <= 0);
    scene.TravelInteract = Controller.Hitstun == 0 && pressed.HasFlag(Actions.Interact);
    if (environment is not null) {
      foreach (var body in bodies) {
        if (!Alive(body.Motor)) continue;
        if (body.Physical is not null) {
          environment.HitPhysical(body);
        } else {
          var actor = actors.First(a => a.Motor == body.Motor);
          environment.Hits(body, (obj, impulse) =>
            Damage(actor, obj.Definition.Spec.Damage, obj.Definition.Spec.DamageType, impulse, 0, obj.Definition.Spec.Lethal));
        }
      }
      if (Player.Alive)
        foreach (var obj in environment.Objects) {
          if (obj.Drop is not Box drop || !Player.Motor.Collider.Overlaps(drop)) continue;
          var spec = obj.Definition.Spec;
          if (spec.RewardPickup is { } reward) {
            if (Player.Motor.Character is { Loadout: { } rewardLoadout } run &&
                rewardLoadout.Take(run, this, scene.Definition.Id,
                  new(obj.Definition.Placement.Id, drop, reward, Origin: "reward"))) environment.CollectReward(obj);
            continue;
          }
          if (spec.RewardScore == 0 && (spec.RewardHp == 0 || Player.Hp >= Player.MaxHp) &&
              (spec.RewardAmmo == 0 || Player.Ammo is null or >= 9999)) continue;
          environment.CollectReward(obj);
          Score += spec.RewardScore;
          Player.Hp = Math.Min(Player.MaxHp, Player.Hp + spec.RewardHp);
          if (Player.Ammo is int ammo) Player.Ammo = Math.Min(9999, ammo + spec.RewardAmmo);
        }
      scene.TravelInteract = environment.Finish(Controller.Motor, Controller.Hitstun > 0 ? Actions.None : pressed, Alive);
    }

    bool Active(CombatActor actor) => physical?.Target(actor.Motor) is not { Held: true } and not { Settling: true };
    bool Rides(CombatActor actor) => physical?.Target(actor.Motor)?.Settings.Values is { Rideable: true, Top: "ride" };
    bool Alive(Motor motor) => physical?.Excluded(motor) != true &&
      (physical?.Target(motor)?.Prop is not null || actors.Any(a => a.Motor == motor && a.Alive &&
        !motor.Beyond(scene.Definition.Bounds)));
    foreach (CombatActor actor in enemies)
      if (Active(actor) && actor.Boss is { } phase) actor.PhaseAge = (actor.PhaseAge + 1) % phase.Period;
    foreach (SpawnState spawn in Spawns) {
      if (spawn.Actor is not { } actor || actor.Alive && !actor.Motor.Beyond(scene.Definition.Bounds)) continue;
      physical?.RemoveActor(actor);
      spawn.Actor = null;
      spawn.Remaining = spawn.Definition.Policy.Delay;
      spawn.NewlyDefeated = true;
      if (!actor.Alive && Player.Motor.Character is { Rpg: { Enabled: true } current } controller &&
          current.Catalog.Defeats?.GetValueOrDefault($"{scene.Definition.Id}/{spawn.Definition.Id}") is { } reward) {
        var credited = reward.Recipient == "credited" ? actor.DefeatedBy ?? controller : controller;
        current.Run.Grant(credited, new(reward.Experience, reward.Items, reward.Currency, Recipient: reward.Recipient),
          Party, scene, $"defeat:{scene.Definition.Id}/{spawn.Definition.Id}", reward.Renewable);
      }
      if (!actor.Alive && !spawn.Rewarded) {
        if (actor.Spec.DropPickup is { } pickup && Player.Motor.Character?.Loadout is { } dropLoadout) {
          Box area = new(actor.Motor.Feet.X - 16, actor.Motor.Feet.Y - 36, 32, 32);
          if (!scene.SafeArrival(new(area.X + 16, area.Bottom), new(32, 32)))
            area = new(spawn.Definition.Feet.X - 16, spawn.Definition.Feet.Y - 36, 32, 32);
          if (scene.SafeArrival(new(area.X + 16, area.Bottom), new(32, 32)))
            dropLoadout.Drop(scene.Definition.Id, spawn.Definition.Id, pickup, area);
        }
        Score += actor.Spec.Score;
        spawn.Rewarded = true;
      }
    }

    if (vehicles is not null) {
      foreach (var v in vehicles.Vehicles) {
        if (v.Motor.Beyond(scene.Definition.Bounds)) v.Actor.Hp = 0;
        if (!v.Actor.Alive && v.Actor.Spec.DropPickup is { } drop && !v.DropGranted &&
            Player.Motor.Character?.Loadout is { } drops) {
          Vector2 feet = v.Motor.Feet;
          if (!scene.SafeArrival(feet, new(28, 28))) feet = v.Definition.Body.Feet;
          if (scene.SafeArrival(feet, new(28, 28))) {
            drops.Drop(scene.Definition.Id, v.Actor.Spawn.Id, drop, new(feet.X - 14, feet.Y - 28, 28, 28));
            v.DropGranted = true;
          }
        }
      }
      if (occupied is not null && !occupied.Actor.Alive) {
        if (Player.Alive && vehicles.TryExit(Player, true, out var exitFeet)) vehicles.Release(Player, exitFeet);
        else Player.Hp = 0;
      }
      vehicles.Recover(Player, Checkpoint is not null);
    }
    RefreshRpg();
    Party?.DefeatAllies(scene);
    if (!Player.Alive || Player.Motor.Beyond(scene.Definition.Bounds)) Die();
    else UpdateTriggers(pressed);
    if (occupied != vehicles?.Occupied) scene.TravelOccupancy(Player.Alive ? Player.Motor : null);
    Box view = updateView();
    if (!GameOver) Renew(view);
    physical?.Finish(Controller.Motor);
  }

  private void UpdateTriggers(Actions pressed) {
    if (resumeCheckpointOverlaps.Count > 0)
      foreach (var checkpoint in course.Checkpoints ?? [])
        if (!Controller.Motor.Collider.Overlaps(checkpoint.Area)) resumeCheckpointOverlaps.Remove(checkpoint.Id);
    var activeCheckpoint = Rules.Checkpoints ? (course.Checkpoints ?? []).LastOrDefault(point =>
      !resumeCheckpointOverlaps.Contains(point.Id) && Controller.Motor.Collider.Overlaps(point.Area) &&
      scene.Safe(new(point.X, point.Y), Player.Motor.Size)) : null;
    if (activeCheckpoint is not null) {
      bool activated = Checkpoint != activeCheckpoint;
      if (activated) {
        CheckpointActivations++;
        Player.Motor.Character?.Checkpoint(scene.Definition.Id);
        Controller.Motor.LocalResources?.Checkpoint();
      }
      Checkpoint = activeCheckpoint;
      if (activated || pressed.HasFlag(Actions.Interact)) Party?.Recover(scene);
    }
    foreach (PickupSpec pickup in course.Pickups ?? []) {
      bool heals = pickup.Hp > 0 && Player.Hp < Player.MaxHp;
      bool reloads = pickup.Ammo > 0 && Player.Ammo is < 9999;
      if ((!heals && !reloads) || !Player.Motor.Collider.Overlaps(pickup.Area) || !collected.Add(pickup.Id)) continue;
      Player.Hp = Math.Min(Player.MaxHp, Player.Hp + pickup.Hp);
      if (Player.Ammo is int ammo) Player.Ammo = Math.Min(9999, ammo + pickup.Ammo);
    }
    if (GoalOpen && course.Goal is Box goal && Player.Motor.Collider.Overlaps(goal)) Won = true;
  }

  private (float Time, Shape? Shape) WallHit(Vector2 start, Vector2 delta, float radius, bool relative) {
    float wall = float.PositiveInfinity;
    Shape? hit = null;
    foreach (Shape shape in scene.Definition.Geometry) {
      if (shape.Surface == Surface.Solid) Consider(shape, shape.Bounds, delta);
    }
    if (scene.Environment is { } environment)
      foreach (var obj in environment.Objects)
        if (obj.Collider is { Surface: Surface.Solid } shape)
          Consider(shape, relative ? obj.Previous : obj.Area, relative ? delta - obj.Displacement : delta);
    if (scene.Physical is { } physical)
      foreach (var prop in physical.Targets.Where(t => t.Prop is not null && t.Collider is not null))
        Consider(prop.Collider!, relative ? prop.Previous : prop.Motor.Collider,
          relative ? delta - EnvironmentSweep.Delta(prop.Previous, prop.Motor.Collider) : delta);
    return (wall, hit);

    void Consider(Shape shape, Box bounds, Vector2 motion) {
      float time = ProjectileSweep.Time(start, motion, bounds, radius);
      if (time < wall || time == wall && hit is not null && StringComparer.Ordinal.Compare(shape.Id, hit.Id) < 0) {
        wall = time;
        hit = shape;
      }
    }
  }
}
