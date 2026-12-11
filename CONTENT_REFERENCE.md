# Sandbox content reference

The desktop discovers games under the `content` directory beside the executable. Keys are case-sensitive. JSON types must match the tables. Omit optional fields to inherit. Engine JSON rejects null, duplicate keys and unknown properties. Paths resolve relative to the file that owns the reference, with explicit sharing under the installed content root. Path components must match the authored case. Symlinks and case-colliding paths are rejected. See [TILED_REFERENCE.md](TILED_REFERENCE.md) for the Tiled schema.

## Game descriptor

Add `content/games/<id>/game.json` and point it to a manifest. For example, `content/games/rpg/game.json` refers to `../../rpg-game.json`, a shared flat manifest that also supports the legacy flag. For a new game, its manifest and scene patches can live beside the descriptor and explicitly reference shared data via paths within `content`. Rebuild to copy repository edits to the development output, or restart the packaged executable after editing its installed content. Validate via `--game <id> --validate-content` or `--validate-all`.

| Key | Type | Meaning |
| --- | --- | --- |
| `id` | string | Required, unique across descriptors. Must match its directory exactly. 1–48 lowercase ASCII letters and digits, with optional separating hyphens. Windows device names are reserved. |
| `title` | string | Required display text, 1–80 characters. |
| `description` | string | Required display text, 1–320 characters. |
| `manifest` | string | Required relative path to the flat runtime manifest. The manifest supplies initial scene, input and optional systems. |
| `author` | string | Optional display text, 1–80 characters. |
| `version` | string | Optional display text, 1–64 characters. |
| `cover` | string | Optional relative PNG path. |
| `savePolicy` | string | Defaults to `none`. Use `savePoints`, `autosaves` or `both` for authored schema-2 writes. `manual` supports reading compatible static movement schema-1 slots. |

Display text must be nonblank and excludes control characters. Individual descriptor errors are reported to the terminal during discovery. Duplicate IDs and case-colliding game directories are excluded from selection.

## Manifest

| Key | Type | Meaning |
| --- | --- | --- |
| `id` | string | Required. A valid descriptor-style ID or legacy `k-plat:sandbox`. The descriptor ID identifies the save namespace. |
| `entry` | string | Required. A declared scene ID. |
| `rules` | string | Required. Game rules file. |
| `input` | string | Required. Input bindings file. |
| `art` | string | Required. Artwork directory. |
| `scenes` | object | Required. Maps scene IDs to patch files in F3 order. A patch with `map` accepts a new scene ID. A patch without it uses the legacy builder for `course`, `practice`, `combat-hp`, `combat-arcade`, `environment`, `physical`, `traversal` or `exotic`. |
| `profiles` | string array | Required. At least two non-combat-only profiles. First eligible profile is selected at startup. |
| `combat` | string | Optional path to a combat catalog. |
| `environment` | string | Optional path to an environment archetype dictionary. |
| `physical` | string | Optional path to a prop archetype dictionary. |
| `dialogue` | string | Optional path to a dialogue catalog, relative to the manifest. |
| `quests` | string | Optional path to a quest catalog, relative to the manifest. |
| `shops` | string | Optional path to a shop catalog, relative to the manifest. |

A game rules document has optional `showHud` (boolean), `camera` (object), `movement` (object), `combat` (object), `environment` (object) and `physical` (object). A scene patch document has optional `rules` (same structure as game rules) `placement` (movement object for the sandbox's controlled actor), and `map` (relative Tiled .tmj or .json path). A profile has required `id` (unique nonempty string), `name` (nonempty display string), and `movement` (object, possibly empty).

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

The motor uses swept axis contacts in substeps of at most 4 units per axis at validated speeds. One-way shapes land on their top plane after downward crossing and ignore the dropping actor until it clears that plane or moves outside the ledge. Slopes sweep the actor's center foot along the substep's combined horizontal and vertical displacement. A descending foot must cross the top from above within the slope span. Supported feet follow connected, flush seams. Art is independent of the collider. The two bundled profiles use code-defined 44×104 and 52×110 axis-aligned colliders respectively, with feet at bottom center. Falling past the scene bottom resets a movement scene at its entry. Combat scenes apply the combat death policy.

## Input

`keyboard`, `buttons` and `axes` are required objects mapping case-sensitive action names to arrays of string bindings. Empty arrays or omitted actions leave that device action unbound. Actions are `Left`, `Right`, `Up`, `Down`, `Jump`, `Run`, `Pause`, `Debug`, `Reset`, `Fullscreen`, `Scene`, `Profile`, `Primary`, `Secondary`, `Special`, `Interact`, `Grab`, `Context`, `Dash` and `Traversal`. See the shipped `content/input.json` for a complete example.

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
| `respawn` | `never`, `timed`, `camera`, `checkpoint`, `reentry` | never | Enemy renewal mode. |
| `delay` | integer 0–36000 | 480 | Timed renewal delay. Zero permits renewal at the defeat tick's end. |
| `margin` | number 0–2048 | 128 | Camera hysteresis in world units. Camera spawn waits until its authored collider leaves the expanded viewport, then intersects the actual viewport again. |

For example, `"combat":{"enemies":{"damage":"oneHit","respawn":"timed","delay":360}}` in a scene's `rules` sets arcade defaults. A placement can specify `"rules":{"respawn":"never","delay":0}`. Only the active renewal mode uses its timing or margin. `checkpoint` renewal is armed by a death that returns the player to an active checkpoint. All renewal retries wait for authored geometry clearance and player collider clearance. Defeated `never` placements stay defeated through death and F3 trips. F2 clears the combat cache. Timers advance during active play, including each death tick, and survive ordinary death. Pause, hit-stop and inactive scenes freeze them. Scene-reentry renewal uses authored travel. Conditional renewal is unsupported and rejected.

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
| `hits` | unique nonempty array of `head`, `melee`, `projectile`, `throw`, `slam`, `signal` | Required on blocks and rewards. Head requires an upward ceiling strike. Melee checks nearest intersecting solid with line of sight and the attack registry. Terrain-enabled projectile hits the earliest solid. A rising signal applies full block HP once. |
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

## Physical interactions

A game may omit every physical field. The manifest's optional `physical` path points to a dictionary of prop archetypes. A scene patch's optional `physicalCourse` points to an array of placements. Each placement requires `id`, `prop` (catalog ID), `x` and `y` (bottom-center feet), and accepts `rules` (the policy below). IDs share the scene namespace with terrain, environment objects and combat placements. Relative paths resolve from their owning JSON. The layout and catalog can also be supplied directly to the engine.

`physical.available` is a game-only boolean (default false). `physical.enabled` is a scene activation setting inherited from the game (default false). A scene needs availability to enable it. Game and scene `physical` accept role defaults under `player`, `actors` (other combat actors), and `props`. Archetype and actor placement patches use `physical`; prop archetypes and placements use `rules`; the scene patch's `physicalPlayer` is the controlled actor placement patch. Values resolve engine → game role → scene role → archetype → placement. Each supplied value is checked even if shadowed. False and zero override inherited values. Arrays replace the previous value. The feature gate applies before instantiation and cannot be overridden by an actor or prop. An enabled empty scene is valid. Harmless props need neither combat nor an environment course.

### Prop archetype

| Field | Type and default | Meaning |
| --- | --- | --- |
| `art` | Required ID without a colon | Four-frame 128×32 PNG strip in the art directory |
| `width`, `height` | Number 1–512, 48 each | Collider dimensions in world units |
| `gravity` | Number 0–16000, 2200 | Downward acceleration in world units/s². Velocity caps at 2400 units/s. |
| `friction` | Number 0–16000, 600 | Ground velocity decay in units/s² |
| `traction` | Number 0–4, 1 | Multiplier on grip push/pull speed |
| `hp` | Optional number above 0 through 10000 | Props with HP take hazard, thrown-prop and authored impact damage. Props without HP are durable unless the response explicitly breaks them. |
| `team` | ID, `prop` | Used by plates, hazards, surface effects and throw filtering |
| `rooted` | Boolean, false | Requires `lift` and forbids `push`/`pull`. Extraction requires a grounded player standing over the prop. |
| `rolling` | Boolean, false | Pushing imparts horizontal velocity that decays with grounded friction |
| `surface` | `solid` or `oneWay`, solid | One-way props admit upward and side movement and provide downward top support. They cannot be push/pull targets. |
| `fallDamage`, `fallThreshold` | Numbers 0–10000 and 0–2400, 0 and 650 | An unheld, unthrown, non-settling prop falling faster than the threshold can hit eligible enemy hurtboxes through combat. Deliberate drops settle harmlessly. |
| `rules` | Optional physical policy object | Archetype defaults |

### Physical policy

Use the carrier fields on the player and the target fields on props or eligible actors. Times are integer active 60 Hz ticks. Speeds are in world units/s.

| Field | Type and default | Behavior |
| --- | --- | --- |
| `enabled` | Boolean, true | Enables the role. On the player, permits physical input. On another actor, opts it out of physical targeting. On a prop, controls instantiation. |
| `canPush`, `canPull`, `canLift`, `ride` | Boolean, true each | Player ability toggles. `ride` allows one-way top support from eligible creatures. |
| `strength`, `range` | Numbers 0–10000 and 0–512, 0 and 40 | Mass limit and edge-to-edge grab reach |
| `classes` | Optional unique ID array, all if omitted | Allowed weight classes. An empty array excludes every class. |
| `anchor` | `overhead` or `front`, overhead | Attachment position. Overhead puts held feet above the player's top edge; front puts the target alongside the player, vertically centered. |
| `offsetX`, `offsetY` | Numbers −512–512, 0 and 4 | An authored X offset mirrors at pickup; positive Y raises the target. Offset and facing lock to the attachment until released. |
| `carrySpeed`, `carryJump` | Numbers 0–1, 0.8 and 0.85 | Temporary walk/run and jump speed multipliers |
| `throwX`, `throwY`, `inherit` | Numbers 0–2400, 0–2400, 0–1; defaults 780, 650, 0 | Throw axis speeds multiplied by normalized aim, plus a fraction of carrier velocity |
| `dropOnDamage` | Boolean, true | A successful player hit releases the target when enabled. Death always releases it. |
| `push`, `pull`, `lift`, `rideable` | Booleans, false each | Target permissions. Push/pull apply to grounded solid props. Lift applies to props or living actors. Rideable props may carry the player when shifted. Rideable actors may provide one-way support as permitted by `top`. |
| `top` | `ride`, `stomp`, `contact`; ride | For rideable actors, safe physical top, ordinary stomp resolution, or contact with stomp disabled. Side contact still uses the actor damage rules. |
| `mass`, `weightClass` | Number 0–10000 and ID, 1 and `light` | Mass and categorical eligibility |
| `pushSpeed`, `gripPush` | Number 0–2400, 160; boolean, false | Speed cap scaled by traction and strength divided by twice mass (clamped to 0–1). GripPush requires Grab or Context held during contact pushing. |
| `throwDamage`, `selfDamage` | Numbers 0–10000, 0 each | Shared combat impact damage and damage on the thrown entity. Self damage on a prop requires HP. Damaging launches or falls require combat. |
| `response` | `stop`, `bounce`, `break`; stop | Stops the attack and settles, reflects with energy loss, or breaks a prop on impact. Live actors use stop/settle for break responses. |
| `targets`, `damageType`, `knock` | `opponents`/`allies`/`all`, ID, number 0–2400 | Defaults `opponents`, `impact`, 230. Filter actors and prop targets by team; knockback uses horizontal sign and half-strength upward impulse. |
| `throwTicks`, `rearm`, `releaseStun` | Integers 0–3600, 90, 8, 10 | Maximum attacking flight, re-grab delay from release, and actor release stun. An active throw or unsettled release cannot be grabbed. Zero throw ticks produces a non-attacking release. |
| `drop` | `adjacent` or `inPlace`, adjacent | Prefer horizontal clearance on the facing side, then the other side, or start settling immediately at the held position. Adjacent falls back to the held position if neither side clears. |
| `reset`, `recover`, `recoveryTicks` | Booleans false/true; integer 0–3600, 90 | Opt into death reset and recovery after loss in a pit or breakage. Recovery delay advances on active ticks. Restore waits for safe clearance and allocates a new lifetime ID. These fields apply to props. Actors retain combat renewal policy. |
| `surfaces`, `plate`, `blocksPlatforms` | Booleans false/false/true | Prop participation in conveyors, springs and crumbles, pressure plate eligibility, and moving collider/gate clearance checks. Solid props require blocking. A one-way prop may opt out of side/blocking checks. |

For example, a light crate archetype can use `"rules":{"lift":true,"push":true,"pull":true,"mass":2,"plate":true,"surfaces":true}` and a keyed placement can supply `"rules":{"reset":true}`. A non-combat course may use this crate unchanged.

### Input, sweep and state

Bind a device input to `Context` for a shared button. One edge checks for an existing carried entity first, then an eligible candidate, then falls back to Interact. `Grab` is dedicated and `Interact` remains independent. Candidates sort by edge gap, then ordinal ID, and require facing or overlap, clear sight, strength/class eligibility and a safe attachment path. A valid grab temporarily removes the target from its independent motor, AI, attacks, hurtboxes, support and plate occupancy. The carrier can still move, jump and attack with the profile's usual input. Collision clamps carried movement if the attachment path is obstructed.

Grab releases horizontally with facing by default. Up gives upward aim; Up or Down with Left/Right gives diagonal aim. Down alone plus Grab drops safely. Down + Run + Grab throws straight down. Downward throws use an adjacent clear launch point when space allows. A throw uses the original motor, lifetime and a new hit registry. The releasing player is excluded from its attacks. On release, the prop or creature and the releasing motor also ignore each other's body collision. This includes the one-way rider-clearance surface normally provided by the player. Separation ends after both motors have moved and their colliders have a gap on an axis that is no longer closing. Throw velocity uses the carrier velocity at release, before that tick's movement input. Terrain, other props, and eligible enemy hurtboxes participate from the first throw tick. Deliberate drops retain ordinary body clearance throughout. Sweeps compare the full collider against solid terrain, descending one-way tops and eligible hurtboxes. Terrain wins ties; equal-time colliders and actors sort by ordinal ID. Props themselves carry independent trackable lifetimes. Standard projectile terrain tests see solid props. Damage applies through the existing combat health and score rules. A block opts into physical hits with `"hits":["throw"]`; prop impacts respect its team filter. Held objects cannot receive damage. While down/jump passes through an eligible creature, a hostile side overlap can still cause contact damage.

Plates add `acceptProps` (boolean, false) and `minMass` (0–10000, default 0; requires `acceptProps`). A prop must opt in, match the plate's `teams`, meet mass, and overlap at the end of the tick. M3A OR aggregation and prior-tick consumers apply. Props use the existing transport and hazard machinery. A prop-only hazard can run in an environment without combat as long as its team filter excludes the movement player and there are no combat rewards or melee, projectile or throw block hits. Transport pushes a stack as a transaction and stops if the sweep is blocked. There is no side-by-side chain push. Slopes retain the center-foot top surface convention; carry clearance on slopes uses a conservative center check.

F3 retains the physical scene's player profile, grip/ownership, positions, and timers in memory. F4 releases safely when the new collider fits and otherwise rejects the switch. F2 starts a new run. Prop recovery is independent of enemy defeat and pickup/block reward provenance. No carried-entity transfer between scenes is currently supported; named scene transfer is deferred to M4.

## Milestone 3C.1 traversal

The optional `traversal` rules object accepts `available` (game-only boolean, default false), `enabled` (game or scene boolean, default false), `showHud` (game or scene boolean, default true), and `player` and `enemies` role patches. The global HUD rule also applies. Capability patches resolve engine → game role → scene role → actor catalog entry `traversal` → profile `traversal` → placement `traversal`. The controlled actor placement patch is `traversalPlayer` on the scene patch. Profile `traversalOnly` defaults to false and restricts selection to active traversal scenes when true. Explicit false and zero override inherited fields. Authored numeric fields are validated before merging. Enablement requires game availability. For example:

```json
{
  "rules": { "traversal": { "enabled": true, "player": { "airJumps": 1 } } },
  "traversalCourse": "regions.json",
  "traversalPlayer": { "airJumpSpeed": 720 }
}
```

`traversalCourse` is an optional path relative to its scene patch. Its JSON root is an array of region objects. Each takes a unique scene-local `id`, `kind` of `ladder`, `rope`, `vine`, or `water`, and an `area` rectangle. The rectangle must fit the scene and be at least 4×4. Eligible overlaps prefer the greatest integer `priority` (−1000–1000, default 0), then ordinal ID. Climb regions accept `align` and `automatic` (default false), `topEntry` and `bottomEntry` (default true). Alignment moves toward center through ordinary collision. Water accepts `currentX` and `currentY` (finite speeds −1200–1200, default 0). Climb regions require zero current. Water requires the default values for climbing fields. The engine `Shape.Traversable` flag controls eligibility on code-built static solid rectangles (default true). Moving solids, props, one-way sides and slopes are excluded from wall and ledge ability checks.

### Capability patch keys

Speeds are world units/s, acceleration and decay are world units/s², heights and reach are world units, and timers are integer 60 Hz ticks. The table lists inclusive ranges. Each key is optional.

| Key | Type and range | Default | Meaning |
| --- | --- | --- | --- |
| `airJumps` | integer 0–8 | 0 | Extra jump edges per support cycle. |
| `airJumpSpeed` | number 1–2400 | 680 | Upward impulse. |
| `airJumpVariable` | boolean | false | Use ordinary held rise and release cut. |
| `refillOnBounce` | boolean | false | Restore budgets on stomp or spring. Otherwise the remaining budget is retained. |
| `refillInRegion` | boolean | false | Recharge once across climb or water entry before next dry support. |
| `refillOnWall` | boolean | false | Recharge on transition to a wall facing a different direction. |
| `groundDash` | boolean | false | Enable a grounded dash. |
| `airDashes` | integer 0–8 | 0 | Dash edges per support cycle. |
| `eightWayDash` | boolean | false | Allow directional diagonals and vertical dash. |
| `dashSteer` | boolean | false | Update aim within duration from nonzero input. |
| `dashSpeed` | number 1–2400 | 1300 | Dash speed and initial slide speed. |
| `dashGravity` | number 0–2 | 0 | Gravity scale during dash. |
| `dashTicks` | integer 1–180 | 12 | Dash duration. |
| `dashCooldown` | integer 0–600 | 24 | Minimum interval between dash starts. |
| `crouchHeight` | number 0–512 | 0 | Movement height at fixed feet. Zero disables stance. |
| `crouchHurtHeight` | number 0–512 | 0 | Combat hurtbox height anchored at its authored bottom. Zero retains the base hurtbox. |
| `crawlSpeed` | number 0–2400 | 140 | Crouched movement speed. |
| `slide` | boolean | false | Enable Down + Dash grounded slide. Requires a crouch height. |
| `slideTicks` | integer 1–180 | 24 | Maximum slide duration. |
| `slideDecay` | number 1–24000 | 2200 | Per-second slide deceleration. |
| `wallSlide` | boolean | false | Enable falling slide on wall contact. |
| `wallJump` | boolean | false | Enable launch from wall contact. |
| `wallHold` | boolean | true | Require input into the wall. |
| `wallFall` | number 1–2400 | 130 | Maximum downward slide speed. |
| `wallJumpX` | number 1–2400 | 440 | Away speed. |
| `wallJumpY` | number 1–2400 | 680 | Upward speed. |
| `wallLock` | integer 0–120 | 10 | Horizontal steering lock after jump. |
| `wallCooldown` | integer 0–120 | 14 | Delay to reattach after wall or ledge release. |
| `ledge` | boolean | false | Enable ledge grab and mantle. |
| `autoLedge` | boolean | false | Allow grab in facing direction without steering input. |
| `ledgeReach` | number 1–64 | 18 | Side gap from collider to ledge. |
| `ledgeHeight` | number 1–192 | 64 | Maximum ledge top distance below collider top. |
| `mantleTicks` | integer 2–120 | 18 | Time for upward then inward mantle movement. |
| `climb` | boolean | false | Enable directional climb attach. |
| `climbSpeed` | number 1–1200 | 260 | Climb and alignment speed. |
| `climbAttack` | boolean | false | Allow ordinary combat from the climb state. |
| `climbCarry` | boolean | false | Permit an attachment during climb. |
| `swim` | boolean | false | Enable directional swimming and surface breach. |
| `swimAttack` | boolean | false | Allow ordinary combat in water. |
| `swimCarry` | boolean | false | Permit powered swimming with an attachment. |
| `waterGravity` | number 0–2 | 0.28 | Gravity scale for non-swimmers. |
| `swimSpeedX` | number 1–1200 | 320 | Horizontal swimming speed before current. Non-swimmers use half this speed. |
| `swimSpeedY` | number 1–1200 | 280 | Vertical swimming speed before current. Also caps non-swimmer fall. |
| `swimAcceleration` | number 1–24000 | 2100 | Response to swim direction and horizontal current. |
| `waterDrag` | number 0–60 | 4 | Velocity drag coefficient per second. |
| `breachSpeed` | number 1–2400 | 610 | Upward jump speed near the water surface. |
| `charge` | boolean | false | Enable grounded Down + Traversal charge. |
| `chargeTicks` | integer 1–180 | 45 | Ticks from minimum to maximum jump charge. |
| `chargeMin` | number 1–2400 | 500 | Uncharged release speed. |
| `chargeMax` | number 1–2400 | 1000 | Fully charged release speed, at least chargeMin. |
| `slam` | boolean | false | Enable airborne Down + Traversal descent. |
| `slamSpeed` | number 1–2400 | 1500 | Downward slam speed. |
| `slamRecovery` | integer 0–120 | 12 | Grounded recovery after a slam. |
| `slamDamage` | number 0–1000 | 0 | Shared damage to stompable actors and blocks that accept slam. Zero permits pure movement. |
| `glide` | boolean | false | Allow slowed descent with Traversal held. |
| `glideGravity` | number 0–2 | 0.20 | Gravity multiplier while gliding. |
| `glideFall` | number 1–2400 | 170 | Maximum glide fall speed. |
| `glideControl` | number 0–2 | 1 | Horizontal acceleration scale while gliding. |
| `hover` | boolean | false | Allow vertical stabilization with Traversal held. |
| `hoverTicks` | integer 1–600 | 75 | Hover budget per support cycle. |
| `flight` | boolean | false | Allow directional powered flight. |
| `unlimitedFlight` | boolean | false | Explicit unlimited directional budget. Requires flight. |
| `flightTicks` | integer 1–1200 | 120 | Directional flight budget per support cycle. |
| `flightCooldown` | integer 0–600 | 30 | Cooldown after flight budget exhaustion. |
| `flightSpeed` | number 1–2400 | 540 | Directional target speed. |
| `flightAcceleration` | number 1–24000 | 3200 | Powered steering acceleration. |

Effective `crouchHeight` must be shorter than the initial collider. `crouchHurtHeight` requires crouching and must fit within initial collider height. Attack volumes and muzzle offsets retain their combat metadata. The `slam` environment hit type is valid for solid blocks and rewards. It uses ordinary block HP, team filters, regeneration and reward provenance. Enemy slam damage uses the `slam` damage type and the stompable target filter.

### Tick order and compatibility

Physical Grab and Context resolve before movement, including release and inherited throw velocity. Down + Jump on one-way support wins over charge, climb and air jump. An active hang or mantle handles release or movement, then eligible regions take over ordinary movement. Slam and charge precede dash, followed by the wall steering lock, ordinary ground or coyote jump eligibility, ledge and wall actions, extra jumps and the held aerial actions. Dash gives way to a fresh Jump. Directional flight takes priority over hover. Hover takes priority over glide. Ordinary movement and combat continue in normal stance.

| Mode or context | Carry and grip | Combat |
| --- | --- | --- |
| Ground, ordinary air and riding | Usual movement and throw apply. Grip follows its existing grounded policy. | Usual combat. |
| Crouch, slide, charge, dash | Carry or grip blocks entry. Grabbing while in these special modes is rejected, except existing ownership may release. | Usual move restrictions. |
| Ladder, rope, vine | Requires climbCarry for existing or new carry while climbing. | Requires climbAttack. |
| Water | SwimCarry permits powered swim when carrying. Other carry retains ordinary movement for an enabled swimmer or reduced wading for a non-swimmer. | Requires swimAttack while swimming or wading. |
| Wall, ledge, slam, glide, hover, flight | Carry and grip block special movement. Usual release remains independent. | Wall slide and powered aerial moves allow ordinary combat. Hang, mantle, slam and slam recovery suppress attacks. |

An obstruction can leave an actor crouched after releasing Down. Mantles follow two bounded swept legs and abort if later geometry closes the path. Wall contact and region entry leave the airborne budget unchanged by default. Landing supplies a new budget. Hit-stop and inactive scenes freeze cooldowns and budgets. Pause, focus changes and scene switches discard pending charge input. Damage interrupts special movement. Death and successful profile changes construct a standing motor with fresh transient state. Rejected profile changes retain the current motor and profile. No traversal state is written to disk.

## Milestone 3C.2 exotic traversal

Exotic capabilities use the same `traversal` gate, HUD rules and typed precedence as conventional capabilities. Each flag defaults to false except where indicated. A profile can use `exoticOnly: true` to appear only in enabled traversal scenes with an `exoticCourse` or imported grapple points or gravity zones. `Grapple` and `GravityFlip` are remappable input actions. Surface crawl uses `Traversal`.

The scene patch can specify `"exoticCourse":"placements.json"`, relative to its file. The JSON object accepts optional `points` and `zones` arrays, empty by default. IDs are unique across traversal regions, points and zones.

| Object | Required fields | Optional fields |
| --- | --- | --- |
| Grapple point | `id` (ID), `x`, `y` (finite coordinates) | `platform` (environment platform placement ID), `mode` (`pull` or `swing`, either when omitted), `enabled` (boolean, true), `tag` (ID, unrestricted when omitted) |
| Gravity zone | `id` (ID), `area` (world box at least 4×4 fully inside scene), `up` (boolean) | `priority` (integer −1000–1000, 0), `returnOnExit` (boolean, true) |

An unparented point uses world X/Y and must be in bounds and outside solid interiors. A parented point uses X/Y offsets from the platform's top left. It must remain inside scene bounds at every waypoint, no farther than 128 units outside the platform box and outside a solid platform's interior. The point is unavailable while its platform has no live collider. World line-of-sight tests solid static and dynamic geometry and props, including gates. One-way and slope tops affect body movement, while the rope line passes through them. The closest aim angle wins, then shortest distance, then ordinal ID. Neutral aim is horizontal facing by default. A matching authored tag is required for tagged points. Disabled, out-of-cone, out-of-range and blocked points spend no uses.

Coordinates stay X right and Y down. `Feet` stays at the bottom center of the AABB. Inverted support comes from the top edge of the AABB touching a solid underside. Crawl records a static face and exposes its outward world normal. World aim and left/right facing are unchanged. Jump and the rising/falling speed rules are relative to active gravity. Inverted combat offsets mirror Y about a new local origin at the top center. When crawling on a side, the local origin is on that side at mid-height, local X points down, and negative local Y points away from the wall. Ceiling crawl uses the same offset transform as inversion. Crawl hurtboxes use the fixed body AABB. Camera tracks the body center in exotic modes and uses the ordinary framing elsewhere.

### Grapple settings

All numbers are finite and ranges are inclusive. Lengths are world units, speeds are units/s, accelerations are units/s², and tick counts use active 60 Hz ticks.

| Key | Type and range | Default | Behavior |
| --- | --- | --- | --- |
| `grapplePull`, `grappleSwing`, `grappleAttack`, `grappleNeutralUp` | boolean | false each | Enable pull, swing, combat while attached, or up aim at neutral input. |
| `grappleRange` | number 16–2400 | 800 | Maximum target distance. Pull requires a range above its stop distance. Swing requires a range at least its minimum rope length. |
| `grappleAimCos` | number 0–1 | 0.65 | Minimum dot product with eight-direction aim. |
| `grappleTag` | ID or empty string | empty | Empty selects untagged points. An ID additionally allows points tagged with that ID. |
| `grappleAttachX`, `grappleAttachY` | number −0.45–0.45 | 0 each | World-axis fractions of standing width and height, relative to collider center. |
| `pullAcceleration`, `pullSpeed` | number 1–24000 and 1–2400 | 3600, 1050 | Acceleration toward the anchor and maximum pull speed. |
| `pullStop`, `pullAutoRelease` | number 8–2400, boolean | 80, true | Stop distance. Auto release exits at that distance. False holds at rest in range until manual release or the anchor moves away. |
| `ropeMin`, `ropeMax`, `ropeInitial` | number 8–2400, 8–2400, 0–2400 | 80, 800, 0 | Length range and initial length. Zero initial chooses current distance clamped to the range. A nonzero initial must fit that range. Swing targets must be within 64 units beyond the chosen initial length or default maximum. |
| `ropeReelSpeed`, `ropePump` | number 0–1200 and 0–12000 | 200, 850 | Up/Down reel speed and horizontal tangent steering. Zero disables the respective input. |
| `ropeGravity`, `ropeTangentCap` | number 0–4 and 1–2400 | 1, 1200 | Gravity multiplier and tangential speed cap relative to the anchor. |
| `grappleCooldown`, `grappleTicks`, `grappleUses` | integer 0–3600, 0–3600, 0–32 | 18, 0, 0 | Full ticks blocked after detach, duration including the first attached tick, and successful attachments allowed before recharge. Zero duration or uses is unlimited. |
| `grappleRecharge` | boolean | true | Recharge on eligible support. False retains spent uses for this motor lifetime. |

A dual-mode profile uses Run + Grapple for pull and Grapple for swing. Jump or Grapple detaches with current world velocity and no extra jump impulse. Pull limits speed near the stop distance. An anchor disappears from consideration while obstructed or disabled. Swing permits slack, clamps tangential speed and removes outward radial velocity at tension relative to the anchor. The body follows the normal sweep and a second bounded correction only when needed. A correction beyond 96 units, an obstructed correction, a blocked rope or an anchor position discontinuity over 41 units detaches. There is no multi-segment wrapping.

### Gravity and surface settings

| Key | Type and range | Default | Behavior |
| --- | --- | --- | --- |
| `gravityFlip`, `gravityZones`, `gravityStartsUp` | boolean | false each | Manual reversal, zone participation and fresh motor orientation. A starting upward orientation requires manual flip or zone participation. |
| `invertedGravity` | number 0.05–4 | 1 | Gravity scale during inversion. |
| `flipCooldown`, `flipUses` | integer 0–3600 and 0–32 | 24, 1 | Full ticks blocked after manual change and flips per support cycle. Zero uses is unlimited. |
| `flipVelocity` | `preserve`, `reflect`, `clear` | `preserve` | Preserve world momentum, reverse Y, or clear Y on an orientation change. |
| `surfaceCrawl`, `crawlWalls`, `crawlCeiling`, `crawlAttack` | boolean | false, true, true, false | Enable crawling, side faces, undersides, and combat. Crawling needs at least one face type. |
| `surfaceSpeed`, `surfaceReach`, `surfaceJump` | number 1–1200, 0–64, 1–2400 | 290, 18, 560 | Tangent speed, maximum perpendicular snap distance and jump impulse along the outward normal. |
| `surfaceLock`, `surfaceCooldown`, `surfaceTicks`, `surfaceUses` | integer 0–120, 0–3600, 0–3600, 0–32 | 10, 18, 0, 0 | Steering lock after jump, full ticks blocked after detach, maximum cling time, and attachments per support cycle. Zero cling time or uses is unlimited. |

Zones sample collider center just before input movement and choose highest priority then ordinal ID. The active zone retains eligibility for two units beyond its bounds to limit boundary jitter. Its direction wins over manual flip. Exit from a returning zone restores the pre-zone orientation. A retaining zone leaves its direction in effect. Flips clear jump support and buffers with no relocation. Crouched actors need standing clearance. Moving solid undersides support the inverted motor. Solid props block from below without supplying inverted support. World-oriented one-way and slope tops block downward crossings only, with no inverted refill. Belt, traction, support spring and crumble behavior applies to upright top support. Authored world-space overlap triggers, wind, projectiles and hazards still apply. The bottom-center point crossing the upper scene boundary while inverted invokes the existing pit/death policy. Scripted airborne enemies cannot author a starting inverted orientation or participate in gravity zones.

Surface attach sweeps a short perpendicular approach to an eligible static `Traversable` solid face. The nearest clear face wins, then ordinal shape ID. No moving, one-way, slope or floor attachment. Horizontal input moves along the ceiling. Vertical input moves along a wall. Turns require perpendicular contacts on connected static faces at an inside corner. Reach an unsupported edge to release, hit ordinary floor support to land, press Traversal to detach, or press Jump to launch outward. Corner transfers do not recharge or spend another use.

### Compatibility and clock

| Context | Priority and compatibility |
| --- | --- |
| Physical Grab / Context | Resolves before movement. Existing carry/grip rejects a new exotic activation even in a gravity zone. No forced drop. An exotic attachment, surface jump lock or inversion blocks new grabs and active pushing. Inversion cannot ride creatures. |
| Normal movement | Down + Jump retains priority over manual exotic activation on one-way support. Gravity zones and an eligible Gravity Flip precede a fresh Grapple. Grapple precedes an attempted surface attach. Conventional modes already active can reject manual exotic entry. |
| Pull or swing | Only in ordinary gravity with free hands. Grapple or Jump releases. Conventional locomotion waits until the following tick. Attacks require `grappleAttack`. |
| Surface crawl | Only in ordinary gravity with free hands. Traversal or Jump releases. Ordinary combat requires `crawlAttack`. Crouch, conventional wall/ledge actions and powers wait until detach. |
| Inversion | Supports locomotion, coyote, buffering and variable regular jump from an underside. Crouch/slide, wall actions, extra jump, dash, charge/slam, swim/climb, glide/hover/flight, grapple and crawl are disabled while inverted. Ordinary attacks use world aim. Inverted stomp and slam are disabled. |
| Moving geometry, combat and hazard | Motion and clearance use the shared solver. Blocked rope and displaced/invalid crawl contact release. Damage cancels exotic attachments and keeps world-space knockback. A hit preserves an inverted gravity assignment. |

Recharge uses actual ground or ceiling support for the active gravity. A wall touch, a rope attachment and turning a corner cannot recharge. Timers stop on pause, hit-stop and while a cached scene is inactive. Suppressed input cannot fabricate a toggle or release. F3 retains motor and scene state, F2 deliberately starts fresh, and checkpoint or accepted profile change constructs a new motor with default orientation and standing clearance. Ordinary death preserves existing permanent defeat and reward provenance.


## Milestone 4A Tiled placement sources

The map supplies bounds, static collision and named entries. The usual scene patch owns rules and catalog references remain in the game manifest. A Tiled scene may mix map placements and JSON sidecars by category. Combat, environment, physical props, traversal regions, and exotic points/zones are each exclusive within their own category. IDs are unique across the imported scene, including map and sidecar placements. Empty enabled systems may use empty definitions in Tiled scenes. The game availability gates still apply.

Facility-specific placement patch files use the same strict JSON as sidecars. An Actor patch wraps optional `rules`, `movement`, `physical` and `traversal` objects. Environment and Prop patches contain the fields of their existing placement `rules` object directly. A Tiled Environment object may set `enabled`, which takes precedence over its patch's `enabled`. Ordinary scene, archetype and placement precedence still preserves explicit false and zero.

## Milestone 4B travel rules

The game and scene rules accept an optional `travel` object. Omitted fields inherit.

| Field | Scope | Type and default | Effect |
| --- | --- | --- | --- |
| `available` | Game | Boolean, false | Enables the game-wide travel capability. |
| `enabled` | Game or scene | Boolean, false | Activates authored exits and requires travel availability. An active exit links to another enabled scene. |
| `lifecycle` | Game or scene | `retain` (default), `resetOnReentry` | Selects the destination policy on authored arrivals. |
| `allowCombatProfiles` | Game or scene | Boolean, false | Permits combat-only profiles in a movement room when their other requirements are satisfied. |

Exit policies and camera zone settings apply to their marker only. See [TILED_REFERENCE.md](TILED_REFERENCE.md) for exact names, defaults and types. F1 shows the effective travel lifecycle and exit rejection. Normal travel uses the selected profile if eligible in both scenes. Incompatible profiles reject with no fallback. Existing labs with travel disabled keep their F3 navigation.

A successful arrival creates a fresh motor with the destination's collider, orientation, zone, and optional facing. Standing clearance uses the live terrain, platforms, props, active or potential hazard areas, and enemies. Attachments have an additional clearance check. Velocity clears by default. Optional velocity preservation requires matching gravity and one fixed tick of clearance. A scene keeps its local checkpoint until it rebuilds. When the combat death policy uses checkpoints, respawn tries the active safe checkpoint then the named arrival. Other connected deaths use the arrival directly. Blocked positions retry without consuming another life. Movement-only pit deaths use the last named arrival. Cross-scene checkpoint return is deferred.

HP carries in absolute units, clamped to the destination maximum, including a maximum of 1 in one-hit rules. Returning to a higher maximum does not heal. Finite ammo carries up to the normal 9999 runtime cap. Unlimited ammo is active only while the current weapon grants it and retains the last finite pool. A finite profile with no such pool starts at zero on travel from another combat scene. A first combat entry starts with authored resources. Finite lives carry up to the destination's configured count and are dormant in unlimited scenes. An existing run with no finite life pool rejects arrival into a finite-lives scene. Score and death counts carry. Combat state is dormant in movement rooms, including active invulnerability time. F2 deliberately clears the run state and the active scene starts fresh. Ordinary death retains the existing refill policy at the respawn.

| State | Retain | Reset on authored reentry |
| --- | --- | --- |
| Enemies | Active lifetime, HP, and renewal counters stay frozen. Defeated `reentry` spawns arm on return and retry clearance. | Rebuild renewable enemies, preserve permanent defeats and per-placement score provenance. |
| Props | Keep present and absent targets, including recovery timers. | Rebuild ordinary local props. Travelled props retain their exact state and origin ownership. |
| Platforms, traps, destructible and reward blocks | Keep phase, position, damage, deadlines and unclaimed drops. | Rebuild renewable geometry and deadlines. Claimed rewards stay spent. Unclaimed drops can be earned again. |
| Gates, plates and switches | Keep unlocked gates and switch state. Occupancy is resampled when the player enters or leaves. | Preserve keyed unlocks and rebuild renewable signal states. |
| Keys and combat pickups | Keep collected placement IDs, key counts and spent pickups. | Preserve the same collection provenance and key counts. |
| Checkpoints, goal and clocks | Keep the local checkpoint, goal and elapsed ticks. Freeze every inactive clock. | Rebuild the local checkpoint, goal and clocks. |
| Controlled character | Resource state follows the run. Clear support, drop-through state, attachments, attacks, charge and source projectiles. | Apply the same arrival policy. |

`transferable` is an optional Boolean on a prop placement, default false. Travel transfers the same prop object, lifetime, HP and origin placement. The destination needs an enabled physical subsystem, compatible catalog entry and a carry-capable profile. A transferred prop stays in its current scene until moved again. An absent recovery-enabled prop returns to its origin when that scene is active and the authored feet clear. The origin suppresses its ordinary copy while the prop is away, even across a reset. A prop destroyed without recovery stays absent. Living enemies can be dropped by a drop door. Enemy transfer and conditional renewal are deferred.

## Characters, forms and ability resources

A manifest can opt into a `characters` catalog path relative to the manifest, with `characters.available: true` in game rules. Without that pair, the legacy profile flow applies. The supplied authored game is `content/character-game.json`. It uses the same scene, combat, physical and traversal definitions.

The game-only `available` flag defaults false. `enabled` (forms and acquisition) and `abilities` (bound actions) inherit game → scene and default true in a character game. A scene cannot enable abilities when disabled in the game. Optional `blockedForms` and `blockedAbilities` arrays contain catalog IDs and accumulate from game and scene. The base form cannot be blocked. A door requires its destination to resolve the current form and the character's base form. A rejected door leaves the run unchanged. Scene restrictions preserve ownership. `showIdentity`, `showResources` and `showSelector` inherit game → scene, default true and respect `showHud`. F1 always provides diagnostics.

The catalog has `protagonist` (character ID), optional ordered `roster` (only listed characters may be selected, and the protagonist must be listed), `characters`, `forms` and optional `abilities` objects keyed by stable IDs. Omit the roster to start directly as the protagonist.

| Character field | Type and defaults |
| --- | --- |
| `name` | Required display string. |
| `baseForm`, `forms` | Required base form ID and ordered list of one or more unique form IDs containing the base. |
| `startingForm` | Optional owned form. Defaults to base. |
| `unlockedForms`, `unlockedAbilities` | Optional arrays of IDs, empty by default. Base is always owned. Authored actions bound to other IDs are initially unavailable until granted. |
| `pools` | Optional object keyed by pool ID. A pool belongs to the character and is shared across forms. |
| `portrait` | Optional single-frame ID in `art/combat-sprites.json`. |
| `retainOnDeath` | Boolean, false. Keep an active valid form at death when true. Pending returns use the base form. Unlocks stay owned at ordinary death. |

| Form field | Type and defaults |
| --- | --- |
| `name`, `profile` | Required display string and reusable profile ID. F4 profile eligibility flags apply to legacy debug selection only. |
| `actor` | Optional player actor ID. Defaults to the referenced profile's actor, if any. When absent the form is valid in movement rooms only. |
| `width`, `height`, `hurt` | Optional collider dimensions in world units, 1–512 each, and ordinary actor-local hurt rectangle. Defaults to actor values or 44 × 104 for a movement-only form. |
| `movement`, `traversal`, `physical`, `rules` | Optional ordinary movement, traversal, physical and actor policy patches. `rules` requires an actor and supports HP and invulnerability settings. Damage mode uses the ordinary actor and scene policy. Movement precedence is game → scene → actor → profile → form → placement → F1 session tuning. Traversal uses game → scene → actor → profile → form → placement. Physical and HP use game → scene → actor → form → placement. One-hit rules still apply to HP and damage. |
| `resistance`, `art` | Optional replacement damage-factor map (0–10) and three-frame sprite ID. Omission inherits the actor. Custom form art supplies attack frames as well. Movement-only forms can use the ordinary movement art or a three-frame form sprite. |
| `melee`, `shot`, `charged` | Optional compatible move IDs. Omission inherits the actor. `meleeEnabled` / `rangedEnabled` false clears the corresponding attacks. |
| `activation`, `actions` | Optional transform ability ID and object mapping typed actions to ability IDs. Unbound actions use existing rules and remain free of pool costs. |
| `from` | Optional list of allowed source form IDs. Omitted accepts any other owned form. An empty list prevents manual entry. Forced returns bypass this list. |
| `duration`, `cooldown`, `startup`, `effect` | Integers 0–216000 active ticks. Zero duration means unlimited, zero startup is instant, and zero effect hides the transformation ring. Cooldown gates the next manual change across all forms. |
| `manualReturn`, `keepVelocity` | Boolean defaults true and false respectively. Optional retained velocity must pass one fixed step of clearance and use matching gravity. Facing persists. |
| `damage` | `normal` (default), `revert` (damage then return), or `absorb` (return and absorb the first eligible hit). One-hit damage rules and lethal geometry take precedence. |
| `iframes` | Optional transformation invulnerability, 0–3600 active combat ticks; defaults 0. Existing invulnerability is retained. |
| `revertOnDepletion` | Boolean, false. Stop powered flight on exhaustion and request base reversion for this form. Requires a flight binding. |

Manual replacement checks the destination collider at the current bottom-center anchor against live terrain, platforms, actors, props and hazard areas before spending. Carry, grip, creature rides and unresolved throw separation reject replacement. An incompatible mode or hitstun rejects a manual change. A replacement clears active attacks, charge, ropes, stance and support references and checks destination support anew. Existing attack lock time survives. Airborne replacements forfeit remaining local aerial counters until the destination locomotion can legitimately refill them. The old motor's local cooldowns carry when a destination locomotion exists. Attached state and all local traversal timers reset on ordinary respawn as usual.

Forced return can wait for clearance. While waiting, the current collider remains and control uses base movement, with special traversal and attacks suppressed. A held object can be put down with Grab or Context in a safe position. The engine retries each active tick. No further hits are absorbed while waiting. Travel can carry this state to a compatible safe entry. Normal combat respawn chooses the checkpoint where safe and then the named arrival or authored entry. Respawn keeps the existing combat refill rules, while generic ability pools refill only when authored. HP is clamped in absolute units on a form change. Returning to a larger maximum cannot heal. An unlimited weapon leaves the last finite ammo dormant. At the first combat entry, the starting form's finite ammo or the base form's finite ammo seeds the character pool, including when the arriving form uses unlimited ammo.

### Pools and bound actions

Pools use integer units. `max` is 1–1000000; `initial` and `regen` are 0–max. `regen` defaults 0, and `delay` defaults 0 (0–216000 ticks). `onSupport`, `onCheckpoint` and `onDeath` default false and refill to maximum on that event. An active tick that decrements a positive delay does not also regenerate. The engine also exposes a capped explicit pool grant operation.

The ability object has `action` (`dash`, `grapple`, `flight`, `melee`, `shot`, `chargedShot`, or `transform`), optional `cost` and flight-only `drain` maps from pool IDs to 0–pool maximum, `cooldown` and `recharge` (0–216000 ticks), `charges` (0–10000), and `chargeOnSupport`, `chargeOnCheckpoint`, `chargeOnDeath` (false). Zero charges means unlimited. A finite pool starts with full charges, spends one per eligible activation, and may refill one charge per recharge interval. A recharge of zero needs an authored refill event. Cooldown starts at activation and applies even if another form binds the same ability or playback moves to another room. Flight debits cost and drain together on the first powered tick, then drain only on continuing ticks. Airborne flight without sufficient flux falls back to ordinary physics. Dash spends on actual movement in the dash direction, grapple on attachment to a valid visible target, melee and shots when the move starts, transform only after commit clearance. Ammo and local traversal counters still apply. Defining costs for other movement or physical actions is outside this milestone. Nonplayer combat actors can use `abilities: {"pools":{…},"abilities":{…},"actions":{…}}` to bind their existing attacks and movement where their AI uses the relevant action. Each lifetime owns its resource state, all listed abilities initially unlocked.

All timers use active fixed simulation ticks. Pause, focus loss, hit-stop, inactive rooms and the roster stop the run clocks. A movement-only active room retains combat resources and may advance generic resource clocks if abilities are enabled. Travel and reconstruction do not themselves grant resource ticks. Checkpoint refills fire on entering a different valid checkpoint. The one-shot unlock marker claims scene + placement provenance for the current character run, including across room rebuilds. F2 resets ownership, pools and claims. F3/F4 are legacy-only in the supplied character game.

To add a character without changing C#, add a character object and include it in the roster, or make it the fixed protagonist. Give it one base form referencing a known profile. For a transformation assign another form ID to its form list, use the normal patch fields and either list it in `unlockedForms` or add a Tiled Unlock rectangle. To cost its dash, author a pool such as `"flux": {"max":100,"initial":50,"regen":1,"delay":60}`, an ability such as `"burst": {"action":"dash","cost":{"flux":20},"cooldown":30}`, bind `"actions":{"dash":"burst"}` on the form, and enable the existing dash capability. Add the ability to `unlockedAbilities` or grant it through a marker.

## Milestone 5B loadouts

`loadout-game.json` is the example manifest. Optional manifest `loadout` points to a JSON catalog relative to the manifest. It requires `characters` and game `loadout.available: true`. A catalog can provide any subset of `weapons`, `reserves`, `equipment`, `effects`, and `pickups` maps. Weapon move references require a combat catalog. A movement-only character can receive compatible equipment, effects and traversal grants.

| Scope | Fields and resolution |
| --- | --- |
| Game and scene `loadout` rule | `available` is game-only. `enabled`, `showHud`, `showWeapon`, `showEffects`, `showEquipment`, and `showSelector` resolve scene, then game, then true. Global `showHud` gates presentation. |
| Game and scene restrictions | `blockedWeapons`, `blockedEquipment`, `blockedEffects` union across both scopes. Lists contain catalog IDs. Blocking suppresses applicability and pickup eligibility. Ownership and per-form selections persist. |
| Character | `startingWeapons` and `startingEquipment` are ordered ID lists. The last starting item in a slot equips. `loadout` supplies policy defaults. |
| Character or form `loadout` policy | `weapons`, `categories`, `equipment`, and `equipmentCategories` are optional allowlists. An empty list denies all. Each form field overrides the corresponding character field. `intrinsic` is an always-owned weapon that bypasses form allowlists. `default` is preferred when compatible. |
| Switching | `switching`, `switchDuringAttack` default true. `switchWhileCarrying`, `switchDuringTraversal` default false. Selection uses ordinal IDs and is remembered per form. An unavailable selection falls back to the compatible default, intrinsic preference, or first compatible ID. A fixed intrinsic weapon takes precedence when `switching` is false. |

`weapons` entries require `name` and `category`. The optional `replaceMelee` and `replaceRanged` flags default false. At least one channel must be replaced. Set `melee` and `airMelee` for melee moves. Set `shot`, `charged`, and `special` for projectile moves. I handles the shot or a charged release. U uses `special` or falls back to `shot`. Empty replaced channels are disabled. `chargeTicks` defaults to 30 and accepts 1–216000 ticks. `muzzleX` and `muzzleY` override the actor offsets in world units in [-512, 512]. `icon` is a single-frame combat artwork ID. Move specs supply damage type, projectile, restriction, cost, cooldown, and recovery. Optional `actions` maps melee, shot, and chargedShot to compatible character ability IDs, overriding the corresponding form binding.

A missing `reserve` gives unlimited weapon ammunition. `legacyCost: true` explicitly uses the actor ammo counter. Combining `legacyCost` and `reserve` spends both. A bound ability also spends its declared cost. Costs settle only when an attack starts. A weapon switch cancels the pending charge and queued follow-up, and preserves current attack and cooldown. Active projectiles retain their original move and ownership. Travel uses the existing projectile cleanup and carries remaining attack recovery to the next combat room.

`reserves` use the ability pool schema. `max` is 1–1000000, `initial` is 0–max, `regen` is 0–max per active fixed tick, `delay` is 0–216000 ticks after a cost. `onSupport`, `onDeath`, and `onCheckpoint` explicitly refill. Multiple weapon IDs can share one reserve ID. A finite reserve remains finite across compatible and unlimited weapons.

`equipment` entries require `name`, `slot`, and `category`. A new acquisition equips automatically and replaces the item in the same slot. Owned items persist and incompatible slots become dormant until compatible. Optional `modifiers` use the schema below. `reserveMax` maps reserve IDs to signed integer capacity deltas in [-1000000, 1000000]. Effective capacity is clamped to [1, 1000000]. Capacity changes clamp current units downward and never add units.

`effects` entries can provide `modifiers`, `invulnerable` damage type IDs, and/or a temporarily granted traversal `ability`. The ability must already be defined and bound by a character form to Dash, Flight, or Grapple. Scene and form capability settings and ability costs still apply. Expiration stops using that grant. Established motion does not gain a fresh traversal budget.

- `lifetime` is `run` by default. `timed` needs a positive `duration` up to 216000 active ticks. `damage` ends on accepted damage including absorption. `death` ends on death. `attacks` requires `uses` of 1–10000 and consumes one use on each successful attack start. Run and timed effects survive death.
- `repeat` defaults to `refresh`. `replace` clears the same effect and any effects in its optional `group` before applying. `ignore` refuses a duplicate. `stack` accepts separate lifetimes up to `cap`, an integer from 1 to 8. Other policies require a cap of 1.
- Modifier fields `speed`, `acceleration`, `jump`, `damage`, and `resistance` are multipliers with default 1. The first three accept 0.125–4. Damage and resistance accept 0–8. Optional `add` and `override` objects use the same field names. Addends accept [-8, 8]. Overrides use the multiplier ranges. Each modifier adds, multiplies, then overrides applicable fields. Results clamp to the multiplier ranges at each step. Slot IDs sort ordinally, then effects sort by `priority` (default 0), effect ID, and acquisition order. Movement applies to authored values before the session's explicit tuning fields. Effective walk/run and jump cap at 2400, acceleration at 24000. Damage is sampled when the attack starts. Resistance is sampled on hit.
- Invulnerability filters the listed types for ordinary damage. Explicit lethal hazards and pit loss retain existing death behavior. A form with `damage: "revert"` takes the hit before stepping down. `"absorb"` protects against nonfatal hits. A loadout run treats numeric lethal damage, lethal hazards and one-hit damage as fatal for absorption. Forms can supply `downgrade` as the next eligible, unlocked form and otherwise return to base. The ordinary live clearance check can defer the downgrade and suppress advanced actions until clearance.
- Completely disabled loadout rooms pause effects, reserve regeneration and pickup renewal. Blocking an individual effect suppresses its behavior while its duration advances. Pause, focus loss, hit-stop, inactive rooms, and the character selector stop active clocks.

`pickups` entries combine `weapon`, `equipment`, `effect`, `reserve`, `abilityPool`, `health`, `lives`, `score`, `form`, and `ability` fields. At least one payload is required. A pool grant needs positive integer `amount` (1–1000000), shared if both pool fields are authored. `health` is 0–100000. `lives` is an integer from 0 to 9999 and requires finite lives. `score` is a nonnegative integer. Health, lives, and score require a live combat controller. Default grants are all-or-nothing. `consumeOnFailure` defaults false. `refillDuplicate` explicitly refills a finite reserve when a weapon is already owned and the reserve has space. `renewTicks` defaults to zero for a one-shot claim or accepts up to 216000 active ticks before reactivation. With zero ticks, optional `renew` accepts `once`, `reentry` after a return through scene travel, or `checkpoint` when reaching a different local checkpoint.

A form payload unlocks the form. `activateForm: true` also performs the checked transition, including authored restrictions, clearance, and activation cost. A pickup-activated form requires zero startup and uses its authored duration. Weapon and equipment grants can be dormant in the current form when another form is compatible. `dropPickup` on an enemy and `rewardPickup` on a reward or breakable block refer to one-shot pickup IDs. Block rewards use their authored Drop area. Defeat drops try the defeat location, then the actor's spawn point. A blocked drop can be omitted. Both use run provenance. Typed block rewards cannot combine with legacy reward counters, and form activation is supported on map markers.

See the files in `content/loadout-*.json` for complete examples and [TILED_REFERENCE.md](TILED_REFERENCE.md) for marker authoring.

## Controlled vehicles

A manifest optionally specifies `vehicles`, a catalog path relative to the manifest. The game `vehicles.available` flag defaults to false and enables scene opt-in. `enabled` defaults to false. Scene `enabled` overrides the game activation and requires an active combat course. The independent `showHud` flag defaults to true and is subordinate to the global HUD. A native `vehicleCourse` is relative to its scene patch. Placements have `id`, `catalog`, world feet `x`/`y`, and an optional `patch`. Tiled content emits the same placements. Catalog data is validated even when activation is off.

Catalog entries require `name`, `art` (three-frame combat sheet), and movement collider `width` and `height` from 8 to 512 world units. Optional fields are `health` (normal actor policy), `movement` (ordinary movement patch), `traversal` (ordinary traversal patch), `behavior` (`stationary` by default, `patrol` or bounded `airborne`), and `roam` (130 world units, 0–4096). `melee` references a volume move, `shot` references a projectile move, and `ammo` is an optional finite reserve from 0–9999. `abilities` uses the NPC ability-loadout shape and can bind `flight` to a pool drain. `dropPickup` is an optional typed loadout pickup. Vehicles without attacks or resources are valid.

Policy precedence is game `defaults` → scene `defaults` → catalog `policy` → placement `patch` → explicitly authored Tiled `transferable`. Omitted values inherit. False and zero override. Vehicle sprites and parked actors always have one lifetime per live placement. Movement is configured separately from policy.

| Field | Value and default |
| --- | --- |
| `enabled`, `priority` | Boolean true. Signed integer 0. Board candidates rank by priority, facing or overlap, gap and ordinal ID. |
| `range` | Collider gap in world units. 24 by default, 0–512. |
| `airBoard`, `airExit`, `automatic` | Booleans false. Automatic boarding requires overlap and latches until leaving the candidate. |
| `characters`, `forms` | Optional nonempty arrays of compatible character and form IDs. Omit for unrestricted. |
| `visibleRider`, `seatY` | Boolean false. Seat offset up from feet, half the vehicle height by default, explicitly 0–collider height. |
| `allowFormChange` | Boolean false. A permitted manual target must fit inside the seated composite and meet aligned clearance. Pending forced reversion requests safe dismount. |
| `exitGap`, `exitLift`, `exitImpulse` | Additional lateral gap (4 units), upward exit offset (0 units), upward launch speed (0 units/sec). Gap and lift 0–96, impulse 0–1200. |
| `inheritVelocity`, `cooldown` | Release velocity fraction 0–1 (0), cooldown 0–3600 active ticks (12). |
| `jump`, `reverse`, `brake` | Jump and backing input allowed by default. Brake false. With brake enabled, Down cancels grounded horizontal motion. Down + Jump still drops through one-way support. |
| `attacks` | `none` default, `pilot`, `vehicle`, or `split`. Split assigns Secondary to the vehicle and Primary/Special to the pilot. Seated pilot attacks use the pilot form's muzzle relative to the seat. |
| `damage` | `vehicle` default, `pilot`, or `both`. One vehicle target participates while seated. Normal HP mode, resistance, invulnerability and hit-stop apply to each routed target. |
| `plate`, `plateMass` | Boolean true. Optional mass 0–10000 for plate thresholds. Omission uses regular actor occupancy. The pilot supplies no independent body while seated. |
| `renewal`, `death` | `never` default, `checkpoint` with an active local checkpoint, or `timed` after 120 active ticks with clearance. Pilot death uses `park` by default or queues a safe `reset`. |
| `transferable` | Boolean false. Requires a matching catalog in a vehicle-enabled destination and an exit with `mounted="transfer"`. |

Exits support `mounted` of `reject` (default), `leave` (safe source dismount) and `transfer`. This is independent of `held`. Normal arrival state, carrier and key probes still apply. Transferred vehicles retain their lifetime, current HP, ammunition, resources and recovery. Destroyed transferred vehicles with renewal return to their origin when that room becomes active. F2 clears the vehicle run ledger. Vehicle data has no disk serialization.

## Milestone 5C.2 parties

A manifest may reference a `party` catalog relative to the manifest. It requires a character catalog and game `party.available: true`. Game `party.enabled: false` launches the original solo path and still validates authored party data. A scene can set `party.enabled: false` to disable switching and live companion arrivals. `allowSwitch` defaults to true and can be false for a fixed protagonist. `showHud` defaults to true and operates independently of global `showHud`. `blockedMembers` is a list of member IDs combined across game and scene. Availability belongs to the game. Other policy fields resolve scene over game.

The catalog has `leader` (a controllable member ID), `members` (ordered array), `maxSize` (integer 1–8, default 4), `defeat` (`checkpoint`, `permanent` or `respawn`, default `checkpoint`), and optional `characters` (companion policies by character ID). Each member has unique stable `id`, `character` reference, `controllable` and `companion` booleans (both default true), and optional `policy`. Reserve-only playable members set `companion: false`. Escorts set `controllable: false`. Party membership is the authored roster. No general recruitment system is required.

Companion policy resolves engine defaults, game policy, scene policy, character patch, member patch, then placement sidecar. Explicit false and zero override inherited values.

| Field | Default | Range or behavior |
| --- | --- | --- |
| `followDistance` | 150 | 0–1,000 world units |
| `leash` | 650 | 0–4,000 units from the controller for enemy engagement |
| `attackRange` | 130 | 0–2,000 units; actual hit/projectile geometry still applies |
| `reaction` | 12 | 0–600 fixed ticks; zero permits consideration every tick |
| `speed` | 240 | 0–2,400 units/s, capped by the member's resolved walk speed |
| `formation` | 0 | Signed distance behind leader facing, −1,000 to 1,000 units |
| `aggressive` | true | Enables combat in Follow and Engage |
| `ranged` | false | Uses Special instead of Primary for AI attack |
| `enemyTarget` | true | Allows hostile AI to select the companion as a pursuit target |
| `plate` | true | Participates in existing plate team filters |
| `plateMass` | 1 | 0–1,000, compared to the plate's existing minimum |

The controlled member receives pickup effects and grants. Weapon, equipment, form, ability, resource and combat state belong to each member. Pickup claims and enemy drops are shared across the party. Timed pickup claim renewals use the shared active tick, while member timers freeze in reserve or when parked. Combat lives, score, deaths, existing environment claims and origin ledgers remain shared. Reserve switches require ordinary grounded stance, no hitstun, no pending form return, no seat or active physical relationship, and full incoming clearance. Active switching hands off the body in place. Other members do not obstruct regular motor movement.

For `checkpoint` or `permanent`, a controlled defeat decrements one finite life and can hand control to an eligible living member. If the life pool is exhausted or no eligible member can take control, the run ends. For `respawn`, the leader uses ordinary combat respawn. Defeated companions stay down for the run under `permanent` and `respawn`. Movement-only rooms use the existing scene restart and death accounting. A checkpoint activation or Interact at the active checkpoint under `checkpoint` restores downed members' HP if safe space exists. Ammo and attack recovery are retained. Escort defeat is indicated in HUD/F1. AI allies do not consume shared lives.

`party.travel` and Exit `party` accept `follow` (default), `park` or `reject`. Exit wins over destination scene and game. Follow respects local terrain checks and reserves nonoverlapping supported placements before commit. Explicit per-entry anchors can author a different formation. Movement-only or companion-disabled destinations keep accompanying allies dormant. Park keeps the body in its origin with frozen clocks, and retained rooms reuse that body when returning. Rebuilt rooms recreate eligible parked members at safe formation slots under Follow. Reject refuses live accompaniment. Live followers cannot travel with an occupied vehicle or carried entity. Held and mounted exit rules still apply to a solo leader. F2 clears the run and scene cache.

## Optional world catalog (6A)

A manifest may reference a relative `world` JSON file. It supplies the following objects. IDs are case-sensitive and use the same stable content ID syntax as other catalogs. The world loader validates disabled data and rejects unknown JSON fields, duplicate keys, explicit null and unresolved references. Optional fields below can be omitted.

| Catalog field | Type and behavior |
| --- | --- |
| `available`, `enabled` | Booleans, both default true. Availability belongs to the catalog. An unavailable catalog must also specify `enabled: false`. Game rules, stage and scene may override the enabled default when available. |
| `start` | Required ID of an initially unlocked node with no condition. Its stage entry room must match the manifest's `entry` scene. |
| `openAtStart` | Boolean, default false. Opens the start node's list, grid or map at boot. Direct start uses the stage's named entry. |
| `regions`, `nodes`, `stages` | Required nonempty dictionaries keyed by stable IDs. |
| `conditions`, `discoveries` | Optional named condition and grant dictionaries. `Progression` markers reference `discoveries`. |
| `flags`, `counters` | Optional lists of declared run IDs. Flags start false and counters start at zero. |

Game and scene rules may contain `world: { "enabled": false, "showHud": false }` with either field omitted. Effective values resolve from catalog/engine defaults through game rules, then stage, then scene. Global `showHud` also controls the in-play world overlay. Selectors and results remain available with the gameplay HUD hidden.

### Regions, nodes and stages

A region requires `name` and `presentation`. Supported presentations are `direct`, `hub`, `list`, `grid` and `map`. Direct and hub regions run through authored room exits and stage portals. The selector presentations open through a `WorldMenu` marker, at boot or as an outcome destination. `background` is an optional path to a PNG, stretched to the 1920×1080 virtual target with nearest sampling. Background and node icon paths are relative to the world catalog and must stay underneath its directory. PNG sides are 1–16384 pixels.

A node requires `name`, `region`, `stage` and integer `x` and `y` in virtual pixels. Centers are constrained to X 120–1800 and Y 165–820. Map positions are authored and list/grid positions are computed. `kind` is `stage` by default or `hub`. A hub uses a stage definition to give its rooms an entry and a lifecycle. Optional `icon` supplies a PNG. `order` is an integer defaulting to 0 for list/grid ordering, with ordinal ID as a tie-break. `links` is an ordered list of unique directed node references, including cross-region links. Keyboard map movement follows visible links in the input direction, preferring angular alignment, then distance along the axis, then ordinal ID. Author a reverse link for travel in both directions. Hidden endpoints conceal their connectors. A mouse can select a visible node in the current panel. Selection and activation always use the same run conditions.

`unlocked` and `hidden` default false. Unlocked nodes start discovered. Visible locked nodes may specify `hint` and `condition` (a named condition ID). Discovery reveals a hidden node. Unlock grants also discover their targets. An unlocked node can still require its condition before entry. Locks, discovery and completion are independent. An authored outcome to an explicit destination is a direct route defined in the catalog.

| Stage field | Type and behavior |
| --- | --- |
| `scene`, `rooms`, `entry` | Required starting scene ID and unique member room IDs, plus optional named entry defaulting to `default`. Every room uses enabled scene travel. Ordinary exits in those rooms must stay within the stage. |
| `outcomes` | Required dictionary, which can be empty for hubs. Keys are IDs scoped to this stage. Each outcome has a marker or is the configured failure outcome. |
| `attempt` | `retain` (default) keeps the room cache under its ordinary lifecycle. `fresh` rebuilds renewable room contents and local clocks. Rooms shared by distinct stage definitions may only use retain. Shared retained rooms use one cache by scene ID. |
| `replay`, `retry` | Booleans default true. `replay: false` denies further selection after the first attempt. `retry: false` disables deliberate current-stage retry. |
| `records` | Boolean default true. Track best clear time, score delta and fewest deaths per stage. First clear and named outcomes are tracked independently. |
| `enabled`, `showHud`, `hint` | Optional rule overrides and stage guidance. |
| `failure` | Optional ID of a `kind: "failure"` outcome emitted on combat game-over. With no failure route, existing death/game-over behavior applies. |
| `held`, `mounted`, `party` | Named arrival policies. Held defaults to `reject` and accepts `drop` and `transfer`. Mounted defaults to `reject` and accepts `leave` and `transfer`. Party inherits the destination policy by default, with explicit `follow`, `park` or `reject`. Live followers with attachments use the existing travel restrictions. Restarting the same room requires releasing transferred attachments. A fresh rebuild of the current room also requires empty hands and an unoccupied seat. |
| `refillHp`, `refillAmmo`, `refillLives`, `refillAbilities` | Optional values applied at stage start, replay or retry. HP is a number above zero up to 100000, clamped by the current controller's maximum. Ammo and lives are integers 0–9999. Ammo is legacy finite ammo. `refillAbilities` defaults false and refills the active member's ability pools and charges. A defeated combat pilot requires applicable explicit HP/life refills. An exhausted party additionally requires positive HP and lives and restores only its controller. |

An outcome requires `name`. `kind` is `normal` (default), `secret`, `bonus` or `failure`. `clear` defaults true. Set it false to record a secret or bonus without clearing the node/stage. Failure requires `clear: false`. `destination` is `stay` (default), `map`, `stage`, `hub`, `retry` or `end`. `map` opens the reporting node's selector region unless `region` names another list, grid or map. `stage` and `hub` require a `node`, with optional named `entry` to override that stage's usual entry. `hub` requires a hub node. `retry` is for failure outcomes and routes back to the reporting stage start. `end` freezes the run at the result. The `results` boolean defaults true. `grant` is optional. `repeatReward` defaults false and permits repeat grants only when explicitly enabled.

### Conditions and grants

A condition has a `kind` and the applicable fields below. A marker or node references a named condition. Evaluation reads live state. An absent optional subsystem fails its positive tests. `not` inverts the result, including a false from an absent subsystem.

| Kind | Other fields |
| --- | --- |
| `all`, `any`, `not` | `terms`: nested conditions. ALL and ANY require 1–32 terms, NOT exactly one. Nesting is limited to 12 levels. |
| `stageCleared`, `nodeCleared`, `discovered`, `unlocked` | `id`: the applicable stage or node. |
| `outcome` | `id`: stage. `outcome`: stage-local outcome ID. |
| `flag`, `counter` | `id`: declared run ID. Counter also takes `minimum`, a nonnegative integer. |
| `goal`, `signal`, `key` | Goal takes no other fields. Signal and key take local `id`. The room must author the referenced local source when used on a room marker. Conditions never spend keys. |
| `form`, `activeForm`, `ability`, `effectiveAbility`, `weapon`, `equipment`, `member` | `id`: corresponding catalog ID. Optional `scope`: `controlled` (default) or `any` eligible member, including eligible reserves. Ownership survives scene suppression. `activeForm` requires the active, usable form. `effectiveAbility` requires an enabled active form action binding with ownership or an active loadout grant. It checks availability independently of momentary costs and cooldowns. |

A grant may include `discover` and `unlock` lists of node IDs, a `flags` object of boolean assignments, and an `add` object of signed integer counter deltas. Counter totals clamp to the nonnegative 32-bit range. Optional `form`, `ability` and `weapon` grant owned IDs to the eligible controlled character. If the controlled character cannot receive the entire grant, activation is denied before travel. One-shot stage grants are scoped to stage/outcome. One-shot marker grants are scoped to scene/placement. Both claim scopes are shared across the run and the party.

For example, a secret can reveal a route without marking the stage cleared:

```json
{
  "name": "Secret lookout",
  "kind": "secret",
  "destination": "map",
  "clear": false,
  "grant": { "unlock": ["reef"], "flags": { "lookout": true } }
}
```

Structural validation follows authored links, portals, outcome destinations and reachable selectors. It rejects unreachable nodes, missing unlock sources and some impossible flag/counter conditions. It does not solve movement challenges or prove all conditional branches playable.

### Time and reset scope

Attempts begin only after acceptance, with tick, score and death baselines. The first active room counts as a visit. Named room travel preserves the attempt. Time uses active 60 Hz fixed ticks across the stage's active rooms. Pause, focus suspension, menus, hit stop, blocked respawn and inactive rooms do not advance it. Stage score is the nonnegative delta from entry and stage deaths use the same baseline scheme. Original combat death/checkpoint rules continue within each attempt. No repeat life charge is introduced by waiting on a blocked route or recovery.

Fresh attempts reset renewable local state and rebuild inactive member rooms when next entered. They preserve global unlocks, named outcomes, shared claims, one-shot pickups, permanent defeats, persistent key/gate state and travelled prop/vehicle provenance. Retain uses the scene's ordinary `retain` or `resetOnReentry` lifecycle. Returning through a portal is a stage entry. Declaring refill fields can intentionally refill specified resources at any successful entry, replay or retry. F2 replaces the complete run and all room caches. There is no disk persistence in 6A.

## Optional RPG progression

Set the game manifest's `rpg` string to a JSON file, relative to the manifest. A character catalog is required. The game and scene rules can set `rpg` to a bool. A world stage can also set `rpg` to a bool. Effective activation uses the first specified value in scene, stage, game order, with true as the fallback. Catalog `available: false` disables the RPG layer and forbids true overrides. The absent catalog creates no RPG state. Validation includes disabled catalogs and rules. Fields use the existing strict JSON reader with case-sensitive keys and no duplicate, unknown or null fields.

### Catalog fields

| Field | Type and default | Meaning |
| --- | --- | --- |
| `thresholds` | Required array of 1–1000 Int32 values | Cumulative XP for levels 1 through the cap. First value is 0. Subsequent values strictly increase. Excess XP is capped at the final threshold. |
| `available`, `experience`, `attributes`, `inventory`, `recruitment` | Bool, each true | Game-wide availability and independent subsystem switches. Rank prerequisites require attributes. Level changes and XP rewards require experience. Recruitment requires a party. Inventory controls items, currency and RPG equipment. |
| `showHud` | Bool, true | RPG HUD also requires the gameplay HUD and effective RPG activation. The sheet has its own binding. |
| `sharedInventory` | Bool, true | One shared pouch, or a separate pouch for each member when false. Currency remains shared. |
| `slots` | Int32 0–9999, omitted for unlimited | Capacity by distinct item ID with positive count. Stack merging uses the existing slot. A signed mixed transaction checks the final counts and slot total before changing anything. |
| `currencyName`, `currencyCap` | Nonblank string `Currency`, Int32 0–1,000,000,000 (999999) | Run-wide balance starts at 0. A transaction exceeding the cap or available balance is denied. |
| `attributePoints`, `skillPoints`, `abilityPoints` | Int32 0–1000, each 0 | Grants on each threshold crossed. Attribute and skill points require attributes. Ability points can fund learning independently of attribute allocation. |
| `levelHeal`, `levelRefills` | Int32 0–100000 (0); map of pool IDs to Int32 0–1,000,000 (empty) | Optional grants per level. HP waits for a living combat body and clamps to effective max. Pool grants wait until the member's resources advance with abilities enabled and skip incompatible pools. |
| `ranks`, `items`, `learn`, `starts`, `defeats` | Maps, omitted for empty | Definition records below. IDs use the engine's existing ID rules, except defeats use `scene/placement`. |
| `mappings` | Array, omitted for empty | Ordered derived-stat rules. |

Each rank has a nonblank `name`, optional `description` (empty), `kind` (`attribute`, default, or `skill`), `min` (0), `max` (10) and `initial` (0), with 0 ≤ min ≤ initial ≤ max ≤ 1000. `automatic` adds 0–1000 ranks per level (0), up to the cap. Automatic gains are independent of purchase prerequisites. `cost` defaults to 1 and accepts 0–1000. Optional `costs` supplies one cost per source rank from min through max−1 and overrides the flat cost. `requires` maps other rank IDs to valid minimum ranks. `order` is an Int32 for display (0), with ordinal ID breaking ties. An allocation changes one rank and spends that rank's point family after every check succeeds.

`starts` keys are character definition IDs. Each record may set `level` (1 through cap, default 1) and a `ranks` map within the definition's ranges. Starting at a higher level seeds its cumulative XP. Starting ranks and current point balances come from initialization, so starting levels do not replay earlier level grants.

A learn record has a nonblank `name`, `kind` (`form`, `ability`, `weapon`), a compatible existing `target` ID, `level` (1 through cap, default 1), `cost` (0–1000 ability points, default 0), optional `requires` rank minima and optional `prior` learn ID. Prior chains must be acyclic. A purchase grants existing character/loadout ownership and records the learn ID once for the member. Already-owned, blocked or incompatible grants leave points untouched. Use the existing form or weapon selection and bound actions to use the grant.

### Effective stats

A mapping requires `rank` and `target`. Optional `threshold` (0, through that rank's maximum) gates the mapping. `coefficient` (1) and `offset` (0) are finite floats within ±100000. The term is offset + rank × coefficient. `operation` is `add` (default), `multiply` or `override`. Each mapping clamps after application in written order. Untouched targets retain their existing values.

| Target | Effective range and resolution |
| --- | --- |
| `walk`, `run`, `jump` | 0–2400 world units/sec. Resolve form and existing gear/effects first, then RPG. F1 session overrides take precedence. Walk is capped at run. Existing carry, traversal and companion movement limits apply in their normal paths. |
| `hp` | 1–100000 HP. Starts at the resolved form's HP. One-hit mode always uses 1 HP. Increasing max never heals by itself. Decreases clamp current HP. |
| `damage` | 0–10000. Starts at the move including gear and effects. Melee and projectile attacks snapshot their move when started. Stomp/slam use the same damage mapping after their authored base. |
| `resistance` | Incoming damage factor 0–100 after resolved combat-type resistance and loadout effects. Existing immunity, invulnerability, lethal and one-hit handling retain priority. |
| `lift` | 0–10000, after the existing physical strength policy. Existing lift permission, weight classes and shape checks still apply. |
| `pool/<id>` | 1–1,000,000 units, truncated toward zero. Starts at authored max. Lower capacity clamps stored units. Raising capacity leaves current units unchanged. |

### Items, equipment and rewards

An item requires a nonblank `name`; optional `description` defaults to empty. `category` is `material` (default), `key`, `consumable` or `equipment`. `stack` is 1–1,000,000 (99), and `icon` is an optional PNG path relative to the RPG catalog. `level` defaults to 1; optional `requires` uses rank minima. The category controls which payload is allowed.

- Consumables need at least one payload. Use `heal` (0–100000 HP, 0), `experience` (nonnegative Int32, 0), one `pool` or `ammo` ID with `refill` (1–1,000,000), an `effect` loadout ID, or a compatible `form`, `ability` or `weapon` unlock. All authored payloads must pass their eligibility checks. Full resources, unavailable effects and duplicate ownership deny the whole use. No item is taken when a use fails. HP targets require a live combat body. Scene/form rules still apply.
- Equipment uses `stack: 1` and an `equipment` ID from the existing loadout catalog. Use a distinct gear ID reserved for that inventory item. Starting gear and ordinary equipment pickups cannot grant the same ID. RPG gear uses the existing slots, gear modifiers and reserve-capacity rules. A shared item can occupy one member's slot. A transfer checks target compatibility before releasing the source slot. Replaced gear remains owned, and a restricted item is suppressed until compatible again. Character-owned gear stays individual. Existing weapon selection and automatic loadout pickup equip remain intact.
- Key and material items store counts, with no implicit conversion into environment keys, ammunition, world flags or brass. Authored costs can remove item counts. Equipment counts cannot be removed with a reward transaction.

The `rpg` field on a loadout pickup or world progression grant contains `experience` (nonnegative Int32, default 0), `currency` (signed Int32 within the game cap, default 0), `items` (optional item-ID to nonzero signed count map within the stack limit) and `recipient` (`controlled` by default, `credited`, `active` or `recruited`). Available currency and final stacks/slots are checked together. `recruit` is an optional candidate member ID on world grants. A pickup uses its existing renewal and claim rules, including block and enemy-drop provenance. A world marker or outcome uses its existing stable claim, and a transporting outcome validates the reward before attempting arrival.

Use `defeats["scene/placement"]` to attach `experience`, `currency`, `items` and `recipient` to a particular enemy or boss placement. The defeat default recipient is `credited`. A lethally hit enemy grants the configured payload once per run, or once per actual enemy lifetime with `renewable: true` (default false). A defeat payload that does not fit is denied. Use a separate typed enemy drop to leave items available on the floor independently of XP. Falls without a lethal hit do not award this payload. Melee, projectile, slam/stomp and throw credits follow their source member, including a projectile that survives a party switch. A defeat with no member credit falls back to the controller. `active` shares XP across the controller and eligible live allies in ordinal member ID order. `recruited` shares across all recruited members, including reserves and downed members. Division uses integer quotients with one remainder point per earliest recipient. The total is independent of score. Item and currency delivery use the controlled member for party-wide awards, or the credited member for credited defeats.

### Recruitment and world conditions

A party member's optional `candidate` bool defaults to false. The fixed leader starts recruited. Candidates start unrecruited and do not count toward `maxSize` until they join. A candidate with `companion: false` joins in reserve and must be controllable. With `companion: true`, an active join requires a grounded, clear position in the current combat room. The runtime first uses an authored `Companion` marker if present; otherwise it tries six positions at alternating 96-unit offsets from the controller. `reserveFallback: true` (false by default) permits a controllable companion candidate to join in reserve when no live position is safe. That fallback stays in reserve until used as a controller. A party restriction, repeat recruitment, full roster or unavailable safe position rejects the grant before any item or currency cost. Transporting stage outcomes cannot recruit. Use a `Progression` marker or a `stay` outcome. Optional cost is expressed as negative `items` and/or `currency` on the same reward.

World conditions add `level`, `experience`, `currency` (no `id`, use `minimum`), `rank` and `item` (ID plus `minimum`), and `learned` (learn ID). Scope defaults to `controlled`, with `any` checking eligible recruited members. Absent or suppressed systems return false for their positive checks. Existing `not` negates that result. The existing `member` condition requires actual recruited, eligible membership.

XP, ranks, points, learned IDs, inventories, equipment, currency and recruitment live for one run, including retries, travel and ordinary death. Room/stage restrictions suppress use while preserving ownership. F2 creates fresh state. Save-enabled descriptors persist this RPG state at authored posts and events. Shops can trade eligible inventory items. Discard, crafting, respec, dismissal and revive items are outside the supported RPG schema.

## Authored save points (7A.2)

Use the descriptor policy to activate scene markers. The native scene patch supports optional `saveEntries` and `savePoints` when the scene uses a code-built layout. `saveEntries` maps stable names to feet in world units. `savePoints` is an array of source-neutral records with required `id`, `area`, and `entry` and optional `trigger`, `event`, `condition` and `label`. The Tiled adapter produces the same records. All coordinates are world units. Repeatable pickups use their existing renewal policy. Keyed gates, once/latched objects and non-resetting destroyed blocks derive disk persistence from their existing authored policy. See [SAVE_REFERENCE.md](SAVE_REFERENCE.md#authoring) for exact trigger types, defaults, validation and anchor constraints.


## Optional NPCs and dialogue (7B)

The optional dialogue catalog owns NPC definitions, expression artwork and conversation graphs. Game and scene `dialogue` rules resolve activation and prompts independently of world, RPG and combat. Native scene `dialogue` arrays and Tiled `Npc` and `DialogueTrigger` objects share the same marker shape. Dialogue uses existing typed progression conditions and grants plus `talked`, `talkedNpc`, `seen` and `chosen` history conditions. See [DIALOGUE_REFERENCE.md](DIALOGUE_REFERENCE.md) for field limits, defaults and examples, and [SAVE_REFERENCE.md](SAVE_REFERENCE.md#narrative-state) for save behavior.

## Quests and shops (7C.1)

Set `quests` and/or `shops` on the manifest. Stable quest, objective, shop and offer IDs follow the dialogue ID syntax and 64-character limit. These catalogs use case-sensitive camel-case keys. Omit absent fields. Disabled catalogs go through the same definition and reference validation. Quest state has no RPG, combat or world graph dependency. An authored offer or turn-in uses the existing dialogue markers and [typed dialogue actions](DIALOGUE_REFERENCE.md#quest-and-shop-actions).

### Quest catalog

| Field | Type and behavior |
| --- | --- |
| `quests` | Required map of 1–128 quest IDs to definitions. |
| `available` | Boolean, defaults true. False prevents runtime quest state and actions. |
| `journal` | Boolean, defaults false. True enables the remappable `Journal` action and requires availability. |
| `flags`, `counters` | Optional lists of up to 128 distinct IDs each. These declarations are allowed only when both world and dialogue catalogs are absent. Otherwise declare shared IDs in the world catalog, or in dialogue for a standalone narrative. |

A quest definition requires `name` (1–80 characters), `description` (1–300 characters), and an ordered `objectives` array of 1–16 records. Each objective has a unique `id`, `text` (1–120 characters), a typed `condition` and optional `latch` (false). All objectives must pass together for readiness. `prerequisite` is an optional typed condition for offering and accepting the quest. `scenes` optionally lists one or more distinct scene IDs. With a restriction, availability, live checks, latched sampling and turn-in are limited to those rooms. Completed status and already latched objectives remain readable elsewhere. Local key/signal/goal references must exist in every room in which the quest can evaluate them. `reward` is an optional existing progression grant. Signed RPG item and currency deltas combine costs and rewards, with XP, unlocks and flags committed only after the whole grant passes.

```json
{
  "journal": true,
  "quests": {
    "wind-survey": {
      "name": "Wind survey",
      "description": "Take an annex reading and bring copper ore.",
      "objectives": [
        { "id": "wind", "text": "Confirm a wind reading.", "condition": { "kind": "counter", "id": "wind-readings", "minimum": 1 }, "latch": true },
        { "id": "ore", "text": "Bring one ore.", "condition": { "kind": "item", "id": "ore", "minimum": 1 } }
      ],
      "reward": { "rpg": { "items": { "ore": -1 }, "currency": 8, "experience": 25 } }
    }
  }
}
```

Existing conditions support inventory, rank, ability, recruited member, choice history, stages/outcomes, flags/counters and ordinary local state. The following conditions also work in shared conditions, including dialogue, shop offers and named exit gates. Positive quest conditions fail when the catalog is unavailable.

| Kind | Fields and meaning |
| --- | --- |
| `questStatus` | `id` is a quest ID and `status` is `locked`, `available`, `active`, `ready` or `completed`. Each tests the exact status. An accepted quest with unmet objectives or outside its eligible rooms is active. |
| `questObjective` | `id` is a quest ID and `objective` is its objective ID. Tests the current or latched objective of an accepted quest. All objectives of a completed quest count as achieved. |
| `visit` | `id` is a scene ID. Tests whether that scene is current at the committed check. Use a latched objective for credit that survives leaving. |
| `defeated` | `id` is `scene/placement` for a never-respawn combat spawn. Tests the permanent defeat in that room. Use a latched objective to record it for turn-in elsewhere. |

Objectives cannot reference quest status or other quest objectives. Prerequisites can test another quest's `completed` status. Exit conditions can reference a named world condition or a named dialogue condition. An authored exit with a world condition follows existing world activation rules.

Live conditions reflect current state, such as carrying ore now. Latches start sampling on acceptance, then on committed gameplay ticks, arrivals and progression actions. State or durable history that already satisfies a condition at acceptance counts. A visit from before acceptance counts only if still in that room or represented by existing durable flags, counters or world/dialogue history. Use `chosen` for an interact objective tied to a confirmed dialogue choice, or existing authored flag/counter grants with their stable provenance. For count targets use a declared counter and `minimum`. Only deliberately repeatable source grants can advance a counter more than once. Reopening the journal, shop or a saved run does not execute those grants. Completion and reward are one-time. Failed quests, abandonment, quest timers and repeatable turn-ins are outside this schema.

### Shop catalog

| Field | Type and behavior |
| --- | --- |
| `shops` | Required map of 1–64 shops. Each shop needs a nonblank `name` (1–80 characters) and an `offers` map of 1–64 stable offer IDs. |
| `available` | Boolean, defaults true. False prevents opening or creating stock state. A shop catalog requires RPG inventory definitions, and an available shop catalog requires available RPG. |

Each offer requires `item` (an existing RPG item ID) and at least one of `buy` or `sell`. These are integer unit prices from zero to the RPG currency cap. A missing price disables that direction. `stock` optionally limits purchases to 0–1,000,000 units and requires a buy price. Omission means unlimited. A sale never restocks an offer. An optional typed `condition` applies to both directions. See `content/shops/station.json` for an example.

Ordinary materials and consumables can be bought or sold. Key items cannot be offered. Equipment can be bought only with finite stock, by an eligible member who can equip it in the current form and room. The same unique gear cannot be bought again while owned by the active character or party. Equipment sales are unavailable. Acquisition puts gear in inventory for the existing RPG sheet to equip. Trade quantity is an integer from one to the item stack cap. On confirm the engine rechecks stock, the active member's storage, ownership, item counts, final occupied slots, wallet and currency cap. Insufficient funds, full inventory, unavailable stock or exceeding the wallet cap leaves both stock and RPG state unchanged. Quantity, unit price, total, wallet, stock, owned count and trade feedback appear in the shop. Prices and purchase counts apply to the stable offer ID across visits and stage retries. [Durable state](SAVE_REFERENCE.md#quest-and-shop-state)

## Scripted events

The optional manifest `events` path identifies an external event catalog. Game and scene rules accept `events.enabled` and `events.showFeedback`. A native scene patch can carry an `events` array of triggers. Tiled gameplay layers use `EventTrigger` rectangles. The shared condition `eventCompleted` tests a sequence ID. The [event reference](EVENT_REFERENCE.md) specifies the action vocabulary, defaults, ranges, scene bindings and examples.

## Workbench inspection

The workbench uses the existing authoring schemas. Its content records show loaded fields, normalized map/placement data, relevant catalog references and source paths. The tuning pane edits the existing movement and camera session overrides. The optional movement clipboard patch uses the same movement field names and ranges documented above. See [WORKBENCH_REFERENCE.md](WORKBENCH_REFERENCE.md) for startup, fresh runs and reload.
