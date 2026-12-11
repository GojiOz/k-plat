# Scripted events

An optional manifest field `events` names a JSON catalog relative to that manifest. Omitting it keeps legacy behavior. The catalog owns immutable sequences. Each session owns its events, completion history and temporary presentation.

## Catalog and triggers

| Field | Type and default |
| --- | --- |
| `sequences` | Required object mapping 1–64 stable IDs to sequences |
| `available`, `enabled` | Booleans, both true by default. An unavailable catalog must set `enabled: false` and cannot be enabled by overrides |
| `flags`, `counters` | Optional lists of up to 128 unique IDs for standalone event games. When a world, dialogue or quest catalog owns declarations, declare shared flags and counters there |

Game and scene rules support an `events` object with optional booleans `enabled` and `showFeedback`. Scene values override game values. The enabled default comes from the catalog. Feedback defaults to true and controls prompts and denial messages. Captions and F1 diagnostics remain available with feedback or the general HUD disabled.

A native scene patch has an optional `events` array. For Tiled maps, add `EventTrigger` rectangles to a gameplay object layer. Each room accepts up to 128 triggers.

| Field | Type and meaning |
| --- | --- |
| `id` | Required stable ID unique in the scene. Tiled uses an explicit string property |
| `area` | Native `{ "x": 630, "y": 616, "width": 100, "height": 152 }` in world units. Tiled uses the object's positive-size, unrotated rectangle. Bounds must stay inside the room |
| `sequence` | Required sequence ID |
| `activation` | String. `interact` (default), `overlap`, `arrival` or `checkpoint` |
| `priority` | Integer from −1000 to 1000, default 0. Higher wins, then ordinal trigger ID |
| `condition` | Optional named condition from the dialogue or world catalog, evaluated before starting |
| `repeat` | `placement` (default), `sequence` or `always` |
| `event` | Required for `arrival` and `checkpoint`. A local named entry or enabled combat checkpoint ID, respectively. Omit for spatial triggers |

Arrival and checkpoint triggers listen to the committed named notification anywhere in the room. Their rectangles identify them in the editor and diagnostics. Startup/restore while standing inside an overlap arms it only after leaving. Successful travel latches arrival overlaps the same way and separately publishes the actual entry ID. The checkpoint notification comes from activation, so continued contact does not replay it. Debug room switches and save restoration publish no arrival notification.

Manual save interaction wins first, then eligible ordinary dialogue or inspection. Existing physical/context actions, switches, interact pickups, exits and world markers retain their existing arbitration. Events receive the remaining Interact edge after that gameplay tick. A competing move to another room discards the source interaction. At most one event wins each request check. Spatial and named requests in the same check share priority ordering, and a denied winner consumes its request. An overlapping player must leave before any overlap candidate in that group can request again. A manual save takes precedence for that tick. Entry/checkpoint autosaves already committed at the gameplay boundary run before the corresponding event request.

## Sequences and steps

A sequence has a required ordered `steps` array of 1–64 steps and optional `cancel` (default false). IDs use the game's stable ID syntax, up to 64 characters. Each step requires `id` and `action`. The first step runs at entry. A successful action follows optional `next` or the next listed step. A denied action follows optional `failure` or aborts with its reason. All targets name later steps, all steps must be reachable, and every success path ends in `end` or `travel`. An optional inline `condition` is evaluated before execution and can select `failure`. For `branch` a false test is an expected alternate path. Other actions report the failed requirement. `end` is unconditional. Invalid fields and definitions are rejected even when disabled.

| Action | Additional fields and effects |
| --- | --- |
| `end` | Terminal success. Records completion and restores regular control |
| `wait` | Required `ticks`. Retains the current camera and fade |
| `caption` | Required `ticks` and `text` (1–100 characters, single line). Displays until the next step begins |
| `fade` | Required `ticks` and `text` equal to `out` or `in`. Interpolates overlay alpha from its current value |
| `focus` | Required `ticks` and exactly one of `point` or `target`. Pans from the current presentation center to a world point, local dialogue placement, named entry or combat placement, in that target lookup order. Captures current NPC or actor position once, with an authored spawn fallback for a missing combat actor |
| `track` | Releases the camera override |
| `dialogue` | Required `target`, the ID of a local dialogue or NPC placement with an available graph. Waits through pages and choices. A committed terminal confirmation succeeds. Cancellation, absent speaker/graph entry or termination without a committed choice can branch or fail |
| `branch` | Required inline `condition` and `failure`. Uses the shared progression evaluator. A true result takes the success route |
| `grant` | Required `grant`, the existing [progression grant](CONTENT_REFERENCE.md) shape. Uses checked shared flags/counters, world routes, form/ability/weapon unlocks or RPG rewards and costs, according to the supplied fields |
| `quest` | Required `quest` of shape `{ "kind": "acceptQuest", "id": "wind-survey" }`; also supports `turnInQuest`. Requires an eligible quest at runtime and uses its existing transaction |
| `npc` | Required local NPC placement `target` and at least one of `point`, `facing` (−1 or 1) or `visible` (boolean). Changes the current sequence's drawing state, within the placement's persistent visibility condition |
| `face` | Required `facing` (−1 left or 1 right). Faces the controller without advancing the motor |
| `reposition` | Required `point` at feet height. Moves up to 128 world units horizontally on the same flat static support after checking the swept body and destination. Denial leaves the motor unchanged. No pathfinding, active motor ticks or attachment transfers during reposition |
| `travel` | Required `target`, a local exit ID. Uses the same destination, conditions, keys, party and clearance transaction as the ordinary exit, from the current controller. Successful travel is terminal and may emit named arrival and existing authored autosave notifications. Denial can follow `failure` |

`point` is `{ "x": 925, "y": 768 }` in world units, inside the room. `ticks` is an integer from 1 to 1800 at 60 Hz. A timed step enters at a tick boundary, then advances for its authored number of ticks. Its final presentation frame is held until the next sequence tick. A focus holds its destination until another focus, track or cleanup. Scene/zone bounds, zoom and the game's 1920×1080 letterboxed presentation apply. Camera moves affect rendering and parallax. Gameplay camera state, forced-scroll progress and the viewport used by enemy renewal stay frozen.

Start an event from a terminal dialogue line or choice through `"action": { "kind": "startEvent", "id": "signal-test" }`. That row cannot have a grant or a next target. Confirmation checks event availability and safety before recording the choice. Dialogue opened by a sequence may use ordinary quest actions and grants. It cannot launch a shop or another event. Each node needs a route to a terminal confirmation unless both owners allow cancellation. Consequences of choices can be tested by a later branch with existing `chosen`, flag or counter conditions.

`{ "kind": "eventCompleted", "id": "signal-test" }` tests successful completion anywhere in the current game session. It takes a sequence ID and has no other leaf fields. It evaluates false without matching history. It works in steps, shared named conditions, dialogue routes and quest objectives. To create a persistent route, grant a declared flag and bind an ordinary exit condition to it. Exit checks and environmental gate occupancy remain under their usual owners.

## Ownership, controls and persistence

The cinematic owns input until completion or cleanup. The normal simulation, combat, environment, resource costs, clocks and gameplay camera freeze. Conversation and focus loss suspend sequence ticks without catch-up. Interact or Jump confirms dialogue. Tab/Start and Back (L or the right face button) cancel only when the sequence opts in. During conversation the graph must also allow cancellation. Escape or the launcher button chord suspends play at the launcher. Returning to the selector discards the session. F2 starts a fresh run with cleared event state and caches. F1 shows the active sequence, trigger, step, ticks remaining, last condition, camera/input owner, reason and claim count. There is no skip. Timed steps and dialogue choices are part of the authored route.

Sequence completion is durable only after a successful end or travel. Placement scope records `scene/trigger` for that marker, sequence scope consults the sequence's shared completion history, and always permits replay. Each successful `grant` has a stable `event:<sequence>/<step>` claim shared across every trigger of the sequence. Earlier successful transactions remain committed on denial or cancel. Retrying an interrupted sequence may replay its presentation and dialogue. Claimed steps cannot grant or consume their cost twice.

Use an ordinary authored save point after the event. Active sequences refuse saves. A terminal travel may autosave at an already-authored arrival anchor after cleanup. Starting or completing an event alone does not save. The optional schema-2 `events` section contains `completed`, `placements` and `claims`; the existing shared narrative/world and RPG sections retain their own state and transaction claims. Save validation checks those references and corresponding grant claims. Loading reconstructs from logical state and the named save anchor. A load never resumes a cursor or replays an arrival. Captions, NPC offsets, camera and fades are transient.

## Minimal example

A movement-only catalog can use just waits and captions, or add standalone flags. Point the manifest's `events` field at this file.

```json
{
  "flags": ["dock-lit"],
  "sequences": {
    "light-dock": {
      "steps": [
        { "id": "line", "action": "caption", "text": "The dock light comes on.", "ticks": 72 },
        { "id": "light", "action": "grant", "grant": { "flags": { "dock-lit": true } } },
        { "id": "done", "action": "end" }
      ]
    }
  }
}
```

Inside the native patch's `events` array, use a rectangle like this. For Tiled, set the equivalent object properties and draw the rectangle in the gameplay layer.

```json
{
  "id": "dock-panel",
  "sequence": "light-dock",
  "activation": "interact",
  "area": { "x": 630, "y": 616, "width": 100, "height": 152 }
}
```

The Copperline Errand demonstration uses `content/events/copperline.json` and the editable `errand-station.tmj` and `errand-vault.tmj`. Start at the signal board or the nearby signal test panel. The free calibration follows a denied Brass payment when the wallet is empty. Successful completion unlocks a separate dispatch route, changes the board and latches the Signal Report objective. The vault preview pans to the existing Warden and opens the intercom dialogue. It keeps the existing enemy placement, encounter and permanent defeat rules. See the [README playtest route](README.md#scripted-events-and-cutscenes).
