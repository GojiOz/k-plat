# Sandbox content reference

The desktop executable reads `content/game.json` from its executable directory. Keys are case-sensitive. JSON types must match the tables. Omit optional fields to inherit. Null, duplicate keys and unknown properties are rejected. Paths must be relative to the owning manifest directory and stay inside it. There is one sandbox game with two movement scenes, two variants of a shared combat layout, and a dynamic environment layout.

## Manifest

| Key | Type | Meaning |
| --- | --- | --- |
| `id` | string | Required. `k-plat:sandbox`. |
| `entry` | string | Required. A declared scene ID. |
| `rules` | string | Required. Game rules file. |
| `input` | string | Required. Input bindings file. |
| `art` | string | Required. Artwork directory. |
| `scenes` | object | Required. Maps `course`, `practice` and optionally `combat-hp`, `combat-arcade` and `environment` to patch files. |
| `profiles` | string array | Required. At least two non-combat-only profiles. First eligible profile is selected at startup. |
| `combat` | string | Optional path to a combat catalog. |
| `environment` | string | Optional path to an environment archetype dictionary. |

A game rules document has optional `showHud` (boolean), `camera` (object), `movement` (object), `combat` (object) and `environment` (object). A scene patch document has optional `rules` (same structure as game rules) and `placement` (movement object for the sandbox's controlled actor). A profile has required `id` (unique nonempty string), `name` (nonempty display string), and `movement` (object, possibly empty).

Scene settings resolve engine → game → scene. Movement resolves engine → game → scene → profile/archetype → placement → session. Fields merge independently. A present zero or false overrides inherited values. F1 displays the source of each effective field. A scene cannot inherit a prior scene's overrides. For example, `practice.json` contains:

```json
{
  "rules": { "showHud": false, "camera": { "zoom": 0.85 }, "movement": { "gravity": 2000 } },
  "placement": { "buffer": 0.15 }
}
```

## Rules and camera

Ranges include endpoints. World coordinates increase to the right and down. A tile is 64 world units. The viewport is 1920×1080 virtual pixels and the simulation is 60 Hz.

| Key | Type and range | Engine default | Meaning |
| --- | --- | ---: | --- |
| `showHud` | boolean | true | Show regular HUD and help. F1 remains independent. |
| `camera.zoom` | number 0.25–4 | 1 | Virtual pixels per world unit. |
| `camera.deadX` | number 0–960 | 220 | Horizontal dead-zone half-width, virtual pixels. |
| `camera.deadY` | number 0–540 | 130 | Vertical dead-zone half-height, virtual pixels. |
| `camera.lookAhead` | number 0–0.75 | 0.16 | Horizontal velocity lead, seconds. Lead is clamped to ±320 world units. |

The camera centers axes on scenes smaller than the view. Otherwise, the view clamps to bounds. The default framing target is 64 units above the feet. Camera and actor render from the same simulation tick.

## Movement patches

All fields are optional finite numbers. Effective run speed must be at least walk speed. Fields outside the allowed ranges are rejected even if a higher-priority layer shadows them. Fractional timing windows are evaluated at fixed tick boundaries. Zero buffer or coyote disables that grace period while preserving immediate grounded jumps.

| Key | Range | Engine default | Units / meaning |
| --- | --- | ---: | --- |
| `acceleration` | 0–24000 | 3400 | Units/s² toward walk or run speed |
| `deceleration` | 0–24000 | 4400 | Units/s² toward rest on input release |
| `walkSpeed` | 0–2400 | 360 | Units/s |
| `runSpeed` | 0–2400 | 620 | Units/s |
| `gravity` | 100–16000 | 2200 | Units/s² downward |
| `jumpSpeed` | 0–2400 | 840 | Initial upward speed, units/s |
| `holdGravity` | 0–1 | 0.55 | Gravity multiplier during held rise |
| `holdTime` | 0–1 | 0.18 | Seconds of reduced gravity after jumping |
| `releaseSpeed` | 0–2400 | 340 | Caps upward speed when jump is released, units/s |
| `fallSpeed` | 100–2400 | 1300 | Terminal downward speed, units/s |
| `airControl` | 0–1 | 0.65 | Airborne horizontal acceleration/deceleration multiplier |
| `coyote` | 0–0.5 | 0.1 | Seconds of jump eligibility after stepping off support |
| `buffer` | 0–0.5 | 0.12 | Seconds a press can wait for support |

The motor uses swept axis contacts in substeps of at most 4 units per axis at validated speeds. One-way shapes land on their top plane after downward crossing and ignore the dropping actor until it clears that plane or moves outside the ledge. Slopes sample their top surface at the actor's foot center and follow connected, flush seams. Art is independent of the collider. The two bundled profiles use code-defined 44×104 and 52×110 axis-aligned colliders respectively, with feet at bottom center. Falling past the scene bottom resets a movement scene at its entry. Combat scenes apply the combat death policy.

## Input

`keyboard`, `buttons` and `axes` are required objects mapping case-sensitive action names to arrays of string bindings. Empty arrays or omitted actions leave that device action unbound. Actions are `Left`, `Right`, `Up`, `Down`, `Jump`, `Run`, `Pause`, `Debug`, `Reset`, `Fullscreen`, `Scene`, `Profile`, `Primary`, `Secondary`, `Special` and `Interact`. See the shipped `content/input.json` for a complete example.

Keyboard and button values use Raylib-cs 7.0.2 enum names, such as `Space` and `RightFaceDown`. Axes use a Raylib-cs axis name plus direction sign, such as `LeftX-` or `RightTrigger+`. Thresholds are optional numbers in 0.05–0.95. `stickThreshold` defaults to 0.28 on the signed stick axis. `triggerThreshold` defaults to 0.35 on the 0–1 travel range. Live tuning keys are fixed debug shortcuts. Combat bindings can be omitted in movement-only content.

## Artwork metadata

`art/sprite.json` uses optional integers `width` and `height` (1–1024, defaults 96 and 128), integers `footX` and `footY` (0 through width/height, defaults 48 and 128), and number `scale` (0.1–8, default 1). Anchors are measured from the top-left frame edge in source pixels. All seven frames share dimensions and anchor. See [ASSET_MANIFEST.md](ASSET_MANIFEST.md) for ordering and tile requirements.

## Combat rules and overrides

Omit `combat` from game rules for movement-only content. The optional `combat` object has these fields. Numeric ranges include endpoints unless specified. All times here are integer **60 Hz simulation ticks**.

| Key | Type / values | Default | Meaning |
| --- | --- | --- | --- |
| `enabled` | boolean | false | Game-wide availability at game scope. Scene may explicitly disable it. |
| `player`, `enemies` | actor policy object | empty | Defaults for the corresponding actor role. |
| `death` | `checkpoint`, `restart` | checkpoint | Destination after a death. Checkpoint falls back to scene entry until activated. Restart always uses entry. |
| `lives` | integer 0–99 | 0 | Zero is unlimited. Positive values count attempts including the current one. At zero remaining, F2 starts a new run. |
| `checkpoints` | boolean | true | Enable overlap activation. |
| `spawnIframes` | integer 0–3600 | 60 | Protection after a successful death respawn. |
| `healthHud`, `livesHud`, `chargeHud`, `ammoHud`, `scoreHud`, `bossHud` | booleans | true each | Independent fields under `showHud`. Charge and ammo appear on applicable profiles, boss HP appears during aggro. |

Combat policy resolves engine → game role → scene role → actor archetype `rules` → placement `rules`. The scene patch's top-level `player` is the controlled actor's placement policy. False and zero are explicit. Each authored field is range-checked even when shadowed. Only enemies accept renewal fields.

| Actor policy key | Type / values | Default | Meaning |
| --- | --- | --- | --- |
| `damage` | `numericHp`, `oneHit` | numericHp | A successfully applied positive hit kills a one-hit actor. |
| `hp` | number 1–10000 | 5 | Maximum numeric HP. One-hit mode always uses 1 HP. |
| `iframes` | integer 0–3600 | player 48, enemy 6 | Subsequent protected ticks after taking positive damage. Zero allows another hit in the same tick. |
| `respawn` | `never`, `timed`, `camera`, `checkpoint` | never | Enemy renewal mode. |
| `delay` | integer 0–36000 | 480 | Timed renewal delay. Zero permits renewal at the defeat tick's end. |
| `margin` | number 0–2048 | 128 | Camera hysteresis in world units. Camera spawn waits until its authored collider leaves the expanded viewport, then intersects the actual viewport again. |

For example, `"combat":{"enemies":{"damage":"oneHit","respawn":"timed","delay":360}}` in a scene's `rules` sets arcade defaults. A placement can specify `"rules":{"respawn":"never","delay":0}`. Only the active renewal mode uses its timing or margin. `checkpoint` renewal is armed by a death that returns the player to an active checkpoint. All renewal retries wait for authored geometry clearance and player collider clearance. Defeated `never` placements stay defeated through death and F3 trips. F2 clears the combat cache. Timers advance during active play, including each death tick, and survive ordinary death. Pause, hit-stop and inactive scenes freeze them. Scene-re-entry and conditional renewal modes are unsupported and rejected.

## Catalog and placements

The manifest's `combat` file contains the required dictionaries `actors`, `moves` and `projectiles`. IDs and faction names are case-sensitive and use ASCII letters, digits, `:`, `.`, `_` or `-`. References are catalog keys. Boxes use `{"x":0,"y":0,"width":40,"height":60}` with positive dimensions. Local boxes must fit the coordinate range −1024 through 1024 on both axes. Scene-space boxes must fit the scene bounds. Distances are world units. Speeds are world units per second.

| Actor key | Type / range | Default and behavior |
| --- | --- | --- |
| `team` | ID | `enemy`. Controlled actors use `player`. |
| `width`, `height` | numbers 1–512 | 48, 80. Movement collider anchored at bottom center. |
| `hurt` | local box | Collider dimensions. Coordinates relative to feet, independent of art. |
| `art` | art ID | Required. Idle and default attack presentation. |
| `meleeArt`, `shotArt` | art IDs | Optional pose sheet overrides. Default to `art`. |
| `movement` | tuning patch | Empty. Uses existing movement rules. |
| `rules` | actor policy patch | Empty. |
| `behavior` | `stationary`, `patrol`, `pursue`, `airborne` | stationary. Airborne oscillates around the authored point and shares solid collision. |
| `sight`, `deaggro`, `range` | numbers 0–4096 | 500, 650, 120. Radius to acquire, retain and act. Deaggro must be at least sight. Sight is distance-based across terrain. |
| `roam` | number 0–1024 | 130. Patrol half-range or air motion amplitude. |
| `turnAtLedge`, `turnAtWall` | booleans | true. Ledge avoidance applies to patrol and pursuit. Wall turns apply to patrol. |
| `attack` | move ID | Optional AI move. |
| `contact` | number 0–10000 | 0. Opposing placements can damage the player on hurtbox overlap, using the `contact` damage type. |
| `stompable` | boolean | true. Target may accept a descending stomp. |
| `resistance` | object mapping damage types to numbers 0–10 | Empty. Omitted types use 1; 0 is immunity. |
| `melee`, `airMelee` | melee move IDs | Optional Primary moves. Air falls back to `melee` subject to move restriction. |
| `shot`, `charged` | projectile move IDs | Optional Secondary moves. A charged move requires a normal shot. Special uses the normal shot. |
| `chargeTicks` | integer 1–3600 | 36. Held ticks including the initial press. |
| `ammo` | integer 0–9999 | Omitted means unlimited. Finite ammo starts at this amount. |
| `stomp`, `bounce` | numbers 0–10000 and >0–2400 | 0 damage and 650 upward speed. Stomp wins over contact if damage is applied at the descending top crossing. |
| `muzzleX`, `muzzleY` | numbers −512–512 | 30, −58 from feet. X mirrors with action facing. |
| `score` | integer 0–100000 | 0. Score is awarded on the first combat defeat per placement per run. |
| `phases` | array of two phase objects | Omitted for ordinary actors. Boss placements must resolve to numeric HP and never renewal. |

Each `phases` element requires `threshold` (first is 1, second strictly between 0 and 1) and `attack` (move ID). `behavior` defaults to stationary and accepts the same modes as actors. `period` is 2–3600, default 180. `openTicks` is positive and strictly less than period, default 85. The final openTicks of each phase cycle are vulnerable. Crossing the second threshold changes phase at the following active tick and cancels the old action.

| Move key | Type / range | Default and behavior |
| --- | --- | --- |
| `startup`, `active`, `recovery`, `cooldown` | integers 0–3600, active at least 1 | 0, 1, 12, 0. Cooldown follows recovery on an unchained action. |
| `restriction` | `any`, `ground`, `air` | any. Checked on action start after movement. |
| `damage`, `damageType` | number 0–10000, ID | 1, `impact`. Zero or immunity applies no flash, impulse or invulnerability. |
| `volume`, `projectile` | local box, projectile ID | Exactly one required. Melee volume mirrors in X around feet. Projectiles emit on the first active tick. |
| `chain` | move ID | Optional. Requires recovery. A new Primary edge during recovery queues the follow-up for the end of recovery. |
| `targets` | `opponents`, `allies`, `all` | opponents. Self is always excluded. |
| `ammoCost` | integer 0–9999 | 0. Finite ammunition is charged once when the action starts. |
| `knockX`, `knockY` | numbers 0–2400 | 220, 180. Apply a facing/up impulse and short hitstun on damage. |
| `hitStop` | integer 0–120 | 0. Freezes subsequent ticks. Edges during hit-stop are discarded. |
| `repeat` | boolean | false. A melee activation can damage each target once, or every eligible active tick when true. |

| Projectile key | Type / range | Default and behavior |
| --- | --- | --- |
| `speed` | number >0–48000 | 800. |
| `lifetime` | integer 1–3600 | 90. |
| `radius` | number >0–128 | 6. Square hit volume half-width and half-height. |
| `aim` | `horizontal`, `eightWay` | horizontal. Aim is locked at action start. |
| `terrain` | boolean | true. Sweep against static and dynamic solids, including checking the muzzle segment. One-ways and slopes are pass-through for projectiles. |
| `pierce` | boolean | false. A projectile can hit each eligible target once; nonpiercing shots stop on the first eligible target even if it is protected. Walls win ties, and tied actors use ordinal ID order. |
| `art` | art ID | `bolt`. |

Scene patches may reference `combatCourse`, a path relative to that scene patch. Enabled combat scenes require this file and a catalog. A profile can specify `actor` (catalog key) and `combatOnly` (boolean, false). F4 skips profiles with no actor in combat and skips combat-only profiles in movement scenes. In combat the profile movement patch overrides its actor movement patch before scene placement and session tuning.

| Course key | Type | Meaning |
| --- | --- | --- |
| `actors` | required array | Each placement requires unique `id`, `actor` catalog key and numeric `x`, `y` in scene bounds. Both coordinates refer to feet. Optional `rules` and `movement` are actor patches. |
| `checkpoints` | optional array | Each requires unique `id`, scene-space `area` box and safe numeric feet `x`, `y` for respawn. |
| `pickups` | optional array | Each requires unique `id` and scene-space `area`. `hp` (0–10000) and `ammo` (integer 0–9999) default to 0. Consumed on overlap if beneficial, once per run. |
| `goal` | optional scene-space box | Overlap after boss defeat records course clear. |

Enemies do not physically block one another or the player. A valid stomp tests the descending crossing and horizontal overlap before contact damage. On death the player gets a fresh motor, HP and starting ammo. Existing projectiles clear and held inputs must be released. F4 keeps the fraction of health, remaining lives and existing finite ammo stock, and clears the player's action and shots. Pause and focus changes cancel charge and queued chains. Combat PNG dimensions and anchors come from `art/combat-sprites.json`. Entries use `width`, `height`, `footX`, `footY`, and `scale` with the same bounds as movement artwork, plus `frames` (3 for actors and 1 for props/effects). Width, height, anchors and frames are required, scale defaults to 1. PNG filenames are the art IDs with `.png` appended. Art IDs cannot contain a colon.

## Dynamic environments

The optional game rules field `environment.available` is game-only (boolean, false). `environment.enabled` (boolean, false) can be overridden per scene. Enabling an unavailable environment or putting `available` in scene rules fails validation. An enabled scene needs an `environmentCourse` path relative to its scene patch. The manifest's `environment` file is an optional dictionary of archetypes. Environment scenes work without combat when effective damage, combat rewards, and melee/projectile block hits are absent. Non-damaging hazards may remain visible.

The optional game/scene `environment.objects` policy and archetype/placement `rules` use three booleans. Precedence is engine → game → scene → archetype → placement. `enabled` (true) instantiates the object, `damage` (true) permits hazard damage, and `reset` (false) opts into death reset at checkpoint or entry. False explicitly overrides true. Resets wait for clearance, and keys, keyed unlocks, and reward provenance persist. A claimed drop stays collected and an unclaimed drop persists. F2 clears the cache and all provenance.

An environment course has required `objects` (array, can be empty), and optional `goal` (scene-space box, overlap records course clear). Values are in world units. Each placement has these fields.

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | ID | Required, unique in scene and distinct from static shape IDs |
| `object` | ID | Required archetype reference |
| `area` | box | Required positive scene-space box |
| `path` | array of `{"x":number,"y":number}` | Used only by platforms and crushers. At least two distinct top-left positions. First equals area's top left. Each waypoint box must fit the bounds. |
| `signal` | ID | Published by a switch or plate. Read by a signal gate, lift, trap or block with a signal hit. |
| `key` | ID | Required on key pickups and keyed gates. Gate control is exactly one of key or signal. |
| `drop` | box | Required exactly when a block dispenses HP, ammo or score. The pickup spawns here. Must fit the scene and clear its source block and static solids. |
| `rules` | policy | Optional placement override |

### Archetypes

`kind` and `art` are required. `art` is a strip ID in the manifest's art directory with `.png` appended. Art IDs cannot include a colon. All times are integer active 60 Hz ticks. Numeric bounds include their endpoints unless shown otherwise. Fields that apply to one kind are inactive on other kinds unless incompatible configurations are explicitly rejected.

| Field | Type, range and default | Effect |
| --- | --- | --- |
| `kind` | enum | `platform`, `crusher`, `conveyor`, `ice`, `wind`, `spring`, `crumble`, `block`, `reward`, `switch`, `plate`, `key`, `gate`, `hazard`, `trap` |
| `surface` | `solid` (default), `oneWay` | Collider type. Blocks, rewards and crushers require solid. Regions, triggers and pickups have no collider. |
| `teams` | unique team ID array, omitted matches all | Filters surface effects, hazard damage, plate occupancy, switch/key use and actor block hits. Empty matches no actors. Geometry blocks independently. |
| `speed`, `dwell` | (0,2400] units/s, 120; 0–36000 ticks, 0 | Waypoint speed and full ticks waiting after arrival |
| `travel` | `pingPong` (default), `loop`, `signal` | Reverse at ends, travel last-to-first, or seek last while on and first while off. Signal reversal follows the same segments backward. |
| `belt` | −2400–2400 units/s, 0 | Support-only displacement independent of motor speed |
| `traction` | 0–4, 1 | Ground acceleration/deceleration multiplier on ice |
| `wind` | −2400–2400 units/s², 0 | Horizontal acceleration while overlapping. Overlapping wind sums clamp to ±2400. |
| `launch` | point, default (0,0) | Spring velocity. X −2400–2400, Y −2400 to below 0 required on springs. |
| `cooldown` | 0–36000, 30 | Shared spring or per-actor hazard/crusher cooldown. At most one activation per tick. |
| `activation` | `support` (default), `trigger`, `first` | Supported spring or sustained crumble contact. Spring-only `trigger` uses overlap instead of collision. Crumble-only `first` continues its warning after leaving. Springs require fresh contact and cancel held-jump effects on launch. |
| `delay` | 0–36000, 30 | Crumble warning ticks. Zero can remove the collider on the contact tick. |
| `regenerate` | optional 0–36000 | Only block/crumble. Omit for no timed restoration. Zero retries from the next tick. Restoration waits for clearance. |
| `hp` | (0,10000], 1 | Block HP. Head strikes subtract 1. Attack hits use move damage. Reward blocks activate on a single eligible hit. |
| `hits` | unique nonempty array of `head`, `melee`, `projectile`, `signal` | Required on blocks and rewards. Head requires an upward ceiling strike. Melee checks nearest intersecting solid with line of sight and the attack registry. Terrain-enabled projectile hits the earliest solid. A rising signal applies full block HP once. |
| `spentSolid` | boolean, true | Spent reward keeps collision |
| `rewardHp`, `rewardAmmo`, `rewardScore` | number 0–10000, integer 0–9999, integer 0–100000, defaults 0 | Block dispenses one pickup. Player overlap collects if HP/ammo benefits or score is positive. |
| `mode` | enum per kind | Switch requires `toggle` or `once`. Plate uses `momentary` (default) or `latched`. Trap uses periodic `momentary` or `signal`. Other kinds use default `momentary`. |
| `consumeKey` | boolean, true | Remove or retain one key of the gate's ID when first unlocked. |
| `damage`, `damageType` | number 0–10000, 1; ID, `hazard` | Shared damage pipeline for hazards, crushers and traps |
| `lethal` | boolean, false | A successful hit kills even with zero numeric damage. Immunity, iframes and boss vulnerability apply. |
| `knockX`, `knockY` | 0–2400 units/s, 180/240 | Horizontal impulse away from hazard and upward impulse |
| `warning`, `active`, `recovery` | 0–36000, 1–36000, 0–36000 defaults 30/30/60 | Trap phase lengths. A ready signal trap starts on a rising edge. Each actor can take one successful hit in the active phase. A zero warning starts active on the trigger tick. |

For example, a scene can enable dynamic objects but set `"objects":{"damage":false}`, then set `"rules":{"damage":true,"reset":true}` on a particular hazard placement in a combat course. Use `content/environment/` for complete shipped examples.

Interact uses a fresh edge and acts on the first eligible placement in ordinal ID order. Switches require overlap. A keyed gate can be unlocked within 28 world units. A plate samples living eligible actors after movement and damage. Multiple sources for a signal combine with logical OR. Consumers read the preceding active tick's snapshot and cannot emit derived signals. Key inventory is local to the cached scene.

Moving geometry stops and retries when the full tick displacement is blocked. A crusher may damage an actor on swept push contact even when blocked. Down + Jump ignores the moving one-way platform by ID until the actor leaves its horizontal extent, lands on another support, or their top passes the lowest top plane on its path. Slopes remain static. Solid terrain wins projectile ties against actors, and terrain IDs order tied solids. Gate closing and regrowth retry if occupied. Authored entry and checkpoint positions must clear dynamic hazards, initial solids and mobile travel paths. Pause, focus suspension, hit-stop, inactive scenes and game-over freeze timers.
