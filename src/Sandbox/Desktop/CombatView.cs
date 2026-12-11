using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class CombatView : IDisposable {
  private static readonly Color Ink = new(213, 229, 211, 255);
  private static readonly Color Mint = new(151, 218, 183, 255);
  private static readonly Color Amber = new(248, 181, 109, 255);
  private static readonly Color Panel = new(13, 24, 32, 240);
  private readonly Dictionary<string, (CombatSprite Sprite, Texture2D Texture)> art = new();
  private readonly string bindings;
  private readonly string board;

  public CombatView(string root, Dictionary<string, CombatSprite> sprites, DesktopInput input) {
    board = input.Help(Actions.Board);
    bindings = input.Help(Actions.Primary, Actions.Secondary, Actions.Special);
    try {
      foreach (var (id, sprite) in sprites) {
        Texture2D texture = LoadTexture(Path.Combine(root, id + ".png"));
        if (texture.Id == 0) throw new InvalidDataException($"Could not decode combat artwork {id}.");
        art.Add(id, (sprite, texture));
        SetTextureFilter(texture, TextureFilter.Point);
      }
    } catch {
      Dispose();
      throw;
    }
  }

  public void Dispose() {
    foreach (var (_, texture) in art.Values) UnloadTexture(texture);
  }

  private void DrawActor(CombatActor actor, bool player, bool debug, TraversalView? traversal, bool form = false) {
    int facing = actor.Attack?.Facing ?? (player ? actor.Motor.Facing : actor.Direction);
    int frame = actor.Attack?.Phase switch { "startup" => 1, "active" => 2, _ => 0 };
    string id = actor.Spec.Art;
    if (!actor.Alive) return;
    Vector2 feet = actor.Motor.Feet;
    if (actor.Attack?.Spec.Projectile is not null || player && actor.Charge > 0) {
      id = actor.Spec.ShotArt ?? id;
      if (player && actor.Charge > 0) frame = 1;
    } else if (actor.Hitbox is not null) {
      id = actor.Spec.MeleeArt ?? id;
    }
    Color tint = actor.Flash > 0 && actor.Flash % 4 >= 2 ? Amber :
      actor.Boss is not null && !actor.Vulnerable ? Color.Gray : Color.White;
    if (form) {
      DrawForm(id, actor.Motor, tint, frame, facing);
    } else if (traversal?.DrawExoticPose(actor.Motor, actor.Flash > 0) != true) DrawSprite(id, feet, tint, frame, facing);
    if (actor.Attack?.Phase == "startup")
      DrawCircleV(feet - new Vector2(0, art[id].Sprite.Height * art[id].Sprite.Scale + 18), 8, Amber);
    if (actor.Boss is not null && actor.Vulnerable)
      DrawCircleLines((int)feet.X, (int)(feet.Y - 78), 47, Mint);
    if (debug) {
      DrawRectangleLinesEx(Rect(actor.Motor.Collider), 2, Color.Blue);
      DrawRectangleLinesEx(Rect(actor.Hurtbox), 2, Mint);
      if (actor.Hitbox is Box hit) DrawRectangleLinesEx(Rect(hit), 3, frame == 2 ? Color.Red : Amber);
      DrawCircleV(actor.Motor.LocalPoint(new(actor.Spec.MuzzleX * facing, actor.Spec.MuzzleY)), 4, Amber);
      DrawText($"{actor.Spawn.Id} HP {actor.Hp:0.##} IF {actor.Iframes}", (int)feet.X - 55, (int)actor.Hurtbox.Y - 57, 17, Mint);
      DrawText($"{actor.Attack?.Id ?? "-"} {actor.Attack?.Phase ?? "-"} CD {actor.Cooldown}  aggro {actor.Aggro}",
        (int)feet.X - 55, (int)actor.Hurtbox.Y - 37, 16, Amber);
    }
  }

  public static void DrawDebug(CombatScene combat) {
    DrawRectangle(515, 18, 975, Math.Min(1020, 192 + combat.Spawns.Count * 25), Panel);
    DrawText($"Tick {combat.TickIndex}  Hit-stop {combat.Freeze}  Checkpoint {combat.Checkpoint?.Id ?? "-"}",
      530, 31, 20, Mint);
    var p = combat.Player;
    DrawText($"Player {p.Policy.Damage} [{p.Policy.Sources["damage"]}]  HP {p.Hp:0.##}/{p.MaxHp}  IF {p.Iframes}  Charge {p.Charge}  IF setting {p.Policy.Iframes} [{p.Policy.Sources["iframes"]}]",
      530, 60, 18, Ink);
    DrawText($"Combat {Source("enabled")}  Lives {combat.Rules.Lives} {Source("lives")}  Death {combat.Rules.Death} {Source("death")}",
      530, 87, 17, Ink);
    DrawText($"Checkpoint enabled {combat.Rules.Checkpoints} {Source("checkpoints")}",
      530, 112, 17, Ink);
    DrawText($"HUD health {Flag("healthHud", combat.Rules.HealthHud)}  lives {Flag("livesHud", combat.Rules.LivesHud)}  charge {Flag("chargeHud", combat.Rules.ChargeHud)}",
      530, 137, 16, Ink);
    DrawText($"HUD ammo {Flag("ammoHud", combat.Rules.AmmoHud)}  score {Flag("scoreHud", combat.Rules.ScoreHud)}  boss {Flag("bossHud", combat.Rules.BossHud)}",
      530, 159, 16, Ink);
    int y = 187;
    foreach (var spawn in combat.Spawns.Take(33)) {
      var policy = spawn.Definition.Policy;
      string status = !spawn.Defeated ? "alive" : spawn.Pending ? "waiting for safe spawn" :
        spawn.CameraExited ? "outside margin" : spawn.Remaining > 0 ? $"{spawn.Remaining} ticks" : "defeated";
      string setting = policy.Respawn switch {
        "timed" => $"  delay {policy.Delay} [{policy.Sources["delay"]}]",
        "camera" => $"  margin {policy.Margin} [{policy.Sources["margin"]}]",
        _ => ""
      };
      DrawText($"{spawn.Definition.Id}  {policy.Damage} [{policy.Sources["damage"]}]  {policy.Respawn} [{policy.Sources["respawn"]}]  {status}{setting}",
        530, y, 17, spawn.Defeated ? Amber : Ink);
      y += 25;
    }

    string Source(string field) => $"[{combat.Rules.Sources[field]}]";
    string Flag(string field, bool value) => $"{value} {Source(field)}";
  }

  public void DrawHud(SandboxSession session, CombatScene combat) {
    if (session.Scene.Definition.VehicleHud && session.Scene.Vehicles is { } vehicles) {
      var vehicle = vehicles.Occupied ?? vehicles.Candidate;
      if (vehicle is not null) {
        string vehicleStats = vehicles.Occupied is null ? "" :
          $"  HP {vehicle.Actor.Hp:0.#}/{vehicle.Actor.MaxHp}" +
          (vehicle.Actor.Ammo is int ammo ? $"  Ammo {ammo}" : "") +
          (vehicle.Motor.LocalResources is { } resources ? "  " + string.Join("  ", resources.PoolStatus) : "");
        string prompt = vehicles.Denied ?? (vehicles.Occupied is null ? "Board" : "Dismount");
        DrawText($"{board}   {prompt}   {vehicle.Definition.Name}{vehicleStats}", 35, 960, 20, Mint);
      }
    }
    var rules = combat.Rules;
    List<string> stats = [];
    if (rules.HealthHud) stats.Add($"HP {combat.Player.Hp:0.##}/{combat.Player.MaxHp}");
    if (rules.LivesHud) stats.Add(rules.Lives == 0 ? "Lives unlimited" : $"Lives {combat.Lives}");
    if (rules.ChargeHud && combat.Player.Spec.Charged is not null)
      stats.Add($"Charge {100 * combat.Player.Charge / combat.Player.Spec.ChargeTicks}%");
    if (rules.AmmoHud && combat.Player.Spec.Shot is not null)
      stats.Add(combat.Player.Ammo is int ammo ? $"Ammo {ammo}" : "Ammo unlimited");
    if (rules.ScoreHud) stats.Add($"Score {combat.Score}");
    var boss = combat.Spawns.Select(s => s.Actor).FirstOrDefault(a => a?.Boss is not null);
    if (rules.BossHud && boss is not null && boss.Aggro)
      stats.Add($"Boss {boss.Hp:0.##}/{boss.MaxHp}   Phase {boss.PhaseIndex + 1}   {(boss.Vulnerable ? "OPEN" : "SHIELDED")}");
    DrawRectangle(18, 952, 1884, 109, Panel);
    DrawText($"{session.Scene.Definition.Id} / {session.Profile.Name}", 35, 965, 21, Mint);
    DrawText(string.Join("     ", stats), 35, 995, 22, Ink);
    DrawText(bindings + (session.WorldControls ? "    F5 retry    F2 fresh run" : "    F3 scene    F4 profile    F2 fresh run"), 35, 1027, 17, Mint);
  }

  internal void DrawPortrait(string id, Vector2 position) {
    var (sprite, texture) = art[id];
    DrawTexturePro(texture, new(0, 0, sprite.Width, sprite.Height), new(position.X, position.Y, 28, 28),
      Vector2.Zero, 0, Color.White);
  }

  internal void DrawSprite(string id, Vector2 anchor, Color tint, int frame = 0, int facing = 1) {
    var (s, texture) = art[id];
    float x = facing > 0 ? s.FootX : s.Width - s.FootX;
    DrawTexturePro(texture, new(frame * s.Width, 0, s.Width * facing, s.Height),
      new(anchor.X - x * s.Scale, anchor.Y - s.FootY * s.Scale, s.Width * s.Scale, s.Height * s.Scale),
      Vector2.Zero, 0, tint);
  }

  internal void DrawForm(string id, Motor motor, Color tint, int frame = 0, int facing = 1) {
    var (s, texture) = art[id];
    float x = facing > 0 ? s.FootX : s.Width - s.FootX;
    Vector2 normal = motor.SupportNormal;
    float rotation = normal.X != 0 ? (normal.X > 0 ? 90 : -90) : normal.Y > 0 || motor.GravitySign < 0 ? 180 : 0;
    Vector2 anchor = rotation == 0 ? motor.Feet : motor.LocalPoint(Vector2.Zero);
    DrawTexturePro(texture, new(frame * s.Width, 0, s.Width * facing, s.Height),
      new(anchor.X, anchor.Y, s.Width * s.Scale, s.Height * s.Scale),
      new(x * s.Scale, s.FootY * s.Scale), rotation, tint);
  }

  public static void DrawStatus(CombatScene combat) {
    if (!combat.GameOver && !combat.Won) return;
    DrawRectangle(695, 440, 530, 134, Panel);
    DrawText(combat.GameOver ? "GAME OVER" : "COURSE CLEARED", 753, 460, 42, Amber);
    DrawText("F2 starts a fresh sandbox run", 753, 522, 22, Ink);
  }

  public void DrawWorld(SandboxSession session, CombatScene combat, TraversalView? traversal) {
    var course = session.Scene.Definition.Combat!;
    if (session.Scene.Definition.Id is "combat-hp" or "combat-arcade")
      foreach (var sign in CombatLayout.Signs) DrawText(sign.Text, sign.X, sign.Y, 21, Ink);
    foreach (var point in course.Checkpoints ?? []) {
      bool active = combat.Checkpoint?.Id == point.Id;
      DrawSprite("checkpoint", new(point.Area.X + point.Area.Width / 2, point.Area.Bottom), active ? Mint : Color.Gray);
      if (session.Debug) DrawRectangleLinesEx(Rect(point.Area), 2, Mint);
    }
    if (session.Scene.Environment is { } environment)
      foreach (var obj in environment.Objects)
        if (obj.Drop is Box drop)
          DrawSprite("pickup", new(drop.X + drop.Width / 2, drop.Bottom), Color.White);
    foreach (var pickup in course.Pickups ?? [])
      if (!combat.Collected.Contains(pickup.Id))
        DrawSprite("pickup", new(pickup.Area.X + pickup.Area.Width / 2, pickup.Area.Y + pickup.Area.Height / 2), Color.White);
    if (course.Goal is Box goal) {
      DrawRectangleLinesEx(Rect(goal), 4, combat.GoalOpen ? Mint : Amber);
      DrawText(combat.GoalOpen ? "OPEN" : "LOCKED", (int)goal.X, (int)goal.Y - 30, 21, Ink);
    }
    foreach (var spawn in combat.Spawns) {
      if (spawn.Actor is { } actor) DrawActor(actor, false, session.Debug, traversal);
      if (session.Debug) DrawCircleV(spawn.Definition.Feet, 5, Amber);
    }
    foreach (var member in combat.Allies) {
      DrawActor(member.Body!, false, session.Debug, traversal);
      var feet = member.Body!.Motor.Feet;
      DrawText(session.PartyIdentity(member).Name, (int)feet.X - 36, (int)(feet.Y - member.Body.Motor.Size.Y - 24), 18, Mint);
    }
    var vehicles = session.Scene.Vehicles;
    if (vehicles is not null)
      foreach (var vehicle in vehicles.Vehicles) {
        DrawActor(vehicle.Actor, true, session.Debug, traversal);
        if (session.Debug && vehicle.Actor.Alive) DrawCircleV(vehicle.Seat, 5, Amber);
      }
    if (vehicles?.Occupied is { } mounted && mounted.Policy.VisibleRider == true) {
      var (sprite, texture) = art[combat.Player.Spec.Art];
      var body = mounted.Motor.Collider;
      float scale = Math.Min(body.Width * 0.4f / sprite.Width,
        Math.Max(0, mounted.Seat.Y - body.Y) / sprite.Height);
      if (scale > 0)
        DrawTexturePro(texture, new(0, 0, sprite.Width * mounted.Motor.Facing, sprite.Height),
          new(mounted.Seat.X - sprite.Width * scale / 2, mounted.Seat.Y - sprite.Height * scale,
            sprite.Width * scale, sprite.Height * scale), Vector2.Zero, 0, Color.White);
    }
    if (vehicles?.Occupied is null && (combat.Player.Attack is not null || combat.Player.Charge > 0 || session.Debug))
      DrawActor(combat.Player, true, session.Debug, traversal, session.Character is not null);
    foreach (var projectile in combat.Projectiles) {
      DrawSprite(projectile.Spec.Art, projectile.Position, Color.White);
      if (!session.Debug) continue;
      DrawRectangleLinesEx(Rect(projectile.Bounds), 2, Amber);
      DrawLineV(projectile.Previous, projectile.Position, Mint);
    }
    foreach (var effect in combat.Effects) DrawSprite(effect.Death ? "death" : "hit", effect.Position,
      Fade(Color.White, Math.Clamp((effect.Expires - combat.TickIndex) / 16f, 0, 1)));
  }

  private static Rectangle Rect(Box box) => new(box.X, box.Y, box.Width, box.Height);
}
