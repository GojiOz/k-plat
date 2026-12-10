# Milestone 1 content reference

The desktop executable reads `content/game.json` from its executable directory. Keys are case-sensitive. JSON types must match the tables. Omit optional fields to inherit. Null, duplicate keys and unknown properties are rejected. Paths must be relative to the owning manifest directory and stay inside it. There is one sandbox game and two code-built course layouts.

## Manifest

| Key | Type | Meaning |
| --- | --- | --- |
| `id` | string | Required. `k-plat:sandbox`. |
| `entry` | string | Required. `course` or `practice`. |
| `rules` | string | Required. Game rules file. |
| `input` | string | Required. Input bindings file. |
| `art` | string | Required. Artwork directory. |
| `scenes` | object | Required. Maps both scene IDs to patch files. |
| `profiles` | string array | Required. At least two profile paths. First is selected at startup. |

A game rules document has optional `showHud` (boolean), `camera` (object), and `movement` (object). A scene patch document has optional `rules` (same structure as game rules) and `placement` (movement object for the sandbox's controlled actor). A profile has required `id` (unique nonempty string), `name` (nonempty display string), and `movement` (object, possibly empty).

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

The motor uses swept axis contacts in substeps of at most 4 units per axis at validated speeds. One-way shapes land on their top plane after downward crossing and ignore the dropping actor until it clears that plane or moves outside the ledge. Slopes sample their top surface at the actor's foot center and follow connected, flush seams. Art is independent of the collider. The two bundled profiles use code-defined 44×104 and 52×110 axis-aligned colliders respectively, with feet at bottom center. Falling past the scene bottom resets the sandbox at its entry.

## Input

`keyboard`, `buttons` and `axes` are required objects mapping case-sensitive action names to arrays of string bindings. Empty arrays or omitted actions leave that device action unbound. Actions are `Left`, `Right`, `Up`, `Down`, `Jump`, `Run`, `Pause`, `Debug`, `Reset`, `Fullscreen`, `Scene`, and `Profile`. See the shipped `content/input.json` for a complete example.

Keyboard and button values use Raylib-cs 7.0.2 enum names, such as `Space` and `RightFaceDown`. Axes use a Raylib-cs axis name plus direction sign, such as `LeftX-` or `RightTrigger+`. Thresholds are optional numbers in 0.05–0.95. `stickThreshold` defaults to 0.28 on the signed stick axis. `triggerThreshold` defaults to 0.35 on the 0–1 travel range. Live tuning keys are fixed debug shortcuts. Future gameplay action names are reserved in source.

## Artwork metadata

`art/sprite.json` uses optional integers `width` and `height` (1–1024, defaults 96 and 128), integers `footX` and `footY` (0 through width/height, defaults 48 and 128), and number `scale` (0.1–8, default 1). Anchors are measured from the top-left frame edge in source pixels. All seven frames share dimensions and anchor. See [ASSET_MANIFEST.md](ASSET_MANIFEST.md) for ordering and tile requirements.
