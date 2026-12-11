# Dialogue authoring (7B)

Set the manifest's optional `dialogue` field to a JSON catalog path relative to the manifest. Open the playable station and dock catalogs under `content/dialogue/` for complete examples. Files resolve within the game content root. Edit installed JSON or Tiled exports and relaunch to pick up changes. Repository edits are copied into the executable's content directory during build.

## Catalog and rules

| Field | Contract |
| --- | --- |
| `conversations` | Required map of 1–64 stable conversation IDs to graphs. |
| `npcs` | Optional map of up to 128 NPC IDs to presentation and default conversation records. |
| `portraits` | Optional map of up to 128 expression IDs to PNG paths relative to the catalog. |
| `conditions` | Optional map of up to 128 named typed conditions for placement visibility. Placement lookup also accepts named world conditions. Names must be unique across the two catalogs. |
| `flags`, `counters` | Declare up to 128 IDs per list in dialogue-only games. With a world catalog, declare all flags and counters in that catalog. A flag starts false and a counter starts at zero. |
| `available`, `enabled` | Both default to true. Availability is catalog-wide. For activation, the scene's `rules.dialogue.enabled` overrides game rules, then catalog default. Disabled definitions still undergo validation. |
| `showPrompt` | Optional boolean under game or scene `rules.dialogue`. Scene dialogue override, then game dialogue override, then effective general HUD visibility. The modal remains readable when prompts or the general HUD are off. |

IDs use 1–64 ASCII letters, digits, periods, underscores, colons and hyphens. Keep IDs stable when moving or rewriting content. JSON field names are camel case. Omit absent properties. The strict loader rejects unknown or duplicate fields and unresolved references.

An NPC record needs `name` (1–80 characters) and `sprite` (single PNG). Optional `conversation` references a default graph and optional `portrait` references an expression ID. `facing` is -1 or 1 (default 1). `height` is displayed sprite height in world units, 16–256 (default 128). Sprites use a bottom-center foot anchor and a positive-facing source frame. They are stationary presentation. They have no physics, combat, occupancy or companion behavior. A placement with an NPC and no conversation is decorative.

Art can be transparent. Dialogue PNGs support dimensions of 1–1024 pixels per axis, width at most four times height and file size up to 5 MiB. Validation checks the root-confined path, PNG header, dimensions and chunk integrity. The desktop decodes and point-samples textures.

## Placement

A scene patch can contain a native `dialogue` array. A Tiled room places these markers in its Gameplay layer. Either source produces the same records.

```json
{
  "dialogue": [
    {
      "id": "dock-mara",
      "npc": "mara",
      "feet": { "x": 240, "y": 768 },
      "area": { "x": 216, "y": 672, "width": 48, "height": 96 },
      "range": 40
    },
    {
      "id": "dock-notice",
      "conversation": "notice",
      "area": { "x": 410, "y": 640, "width": 96, "height": 128 },
      "prompt": "Read the dock notice"
    }
  ]
}
```

| Field | Contract |
| --- | --- |
| `id`, `area` | Stable scene-local ID and positive finite rectangle inside the scene. Dimensions and coordinates are world units. |
| `npc`, `feet` | NPC catalog ID and corresponding world-space feet inside scene bounds. Omit both for an inspectable or invisible trigger. |
| `conversation` | Overrides the NPC's default or supplies the graph for an inspectable/trigger. |
| `range` | Expands every side of the region by 0–512 world units before collider overlap is tested. Native default 0. Tiled NPC default 40, trigger default 0. |
| `priority` | Integer, default 0. Highest first, then shortest distance from controller center to region center, then ordinal placement ID. |
| `facing`, `requireFacing` | Optional sprite direction (-1 left, 0 right, 1 right), independent from required player facing (-1 left, 0 either, 1 right; default 0). Sprite direction inherits the NPC definition when omitted. |
| `condition` | Optional named dialogue/world condition. False hides the placement and removes it from candidacy. |
| `prompt` | Optional 1–80 character label. Defaults to Talk to the NPC's name or Inspect. |
| `activation` | `interact` by default. `overlap` starts once per entry into the region and rearms on leaving. Areas occupied on room arrival, restore or initial placement are latched until exit. |

## Graphs and transactions

Each graph has `entry` (ordered routes), `nodes` (map of 1–256 nodes) and `cancel` (boolean, default true). Entry and optional `next` lists contain 1–32 objects with a required `target` node ID and an optional inline `condition`. The first passing route wins. An unconditional route must be last. If entry has no passing route, the interaction shows feedback. If no next route passes, the line finishes the conversation. A line without `next` also ends on confirm. All nodes must be structurally reachable. Each transition requires input, so cycles are allowed. The catalog supports at most 2,048 nodes and choices combined.

```json
{
  "entry": [
    { "target": "return", "condition": { "kind": "talked", "id": "dispatch" } },
    { "target": "welcome" }
  ],
  "nodes": {
    "welcome": { "text": "Welcome, traveler.", "speaker": "npc", "next": [{ "target": "desk" }] },
    "return": { "text": "Welcome back.", "speaker": "npc", "portrait": "smile", "next": [{ "target": "desk" }] },
    "desk": {
      "text": "Ready to go?",
      "speaker": "npc",
      "choices": [
        { "id": "approve", "label": "Open the survey gate", "grant": { "flags": { "dispatch-approved": true } } },
        { "id": "train", "label": "Discuss training", "target": "training",
          "condition": { "kind": "learned", "id": "ion" }, "locked": "Learn Ion Training first." },
        { "id": "later", "label": "Leave" }
      ]
    },
    "training": { "text": "The training field is open.", "speaker": "narrator" }
  }
}
```

- A line needs nonblank `text` of up to 4,096 characters. Use newline for paragraph breaks. The overlay uses instant text with five wrapped lines per page.
- `speaker` is `narrator` by default. Use `npc` for the placement's NPC, `protagonist` for the currently controlled member, or `named` with a required `name`. Any line can override `name` (1–80 characters) and `portrait` (expression ID or `none`). Optional `side` is `left` or `right`, default right for protagonist and left otherwise. As applicable, omitted portraits inherit the NPC portrait or the character's existing portrait.
- A choice line contains 1–24 `choices` with unique IDs at that node and `label` of 1–100 characters. Each choice can specify a `target`. Omit it to end on success. A false condition hides the choice unless `locked` supplies a reason (1–160 characters) and keeps it visible. If all choices are denied, confirm ends the conversation. The overlay scrolls the list as selection moves.
- Put a `grant` on a choice or a line without choices. A choice node cannot also carry a node-level grant or next routes. The line applies its grant on confirm after its final page. A choice rechecks its condition when confirmed, validates the whole transaction and then commits the existing typed grant. A successful choice is recorded before the next node is visited. A denied transaction leaves the selection in place and preserves inventory, history, flags, counters and claims.
- Use `flags` with true or false, `add` with signed integer counter deltas (saturates at 0 and 2,147,483,647), existing `discover`, `unlock`, `form`, `ability`, `weapon` or `rpg` fields. RPG payloads accept checked item and currency debits, XP and recruitment. A missing or unavailable recipient, full inventory or blocked formation can deny the transaction. Use conditions to provide authored explanations or alternative routes. See [the typed conditions and grants](CONTENT_REFERENCE.md#conditions-and-grants).
- Entry routes read state before recording the new visit. Next routes read state after the line grant. Choices are read for visibility and rechecked at commit. `talked` takes a conversation ID, `talkedNpc` takes an NPC ID, `seen` takes `conversation/node`, and `chosen` takes `conversation/node/choice`. Local key/signal/goal conditions must resolve in every room using the graph.
- Grant provenance is `dialogue:conversation/node` or `dialogue:conversation/node/choice`. One-shot is the default, shared across all placements and members. Later confirmation can still advance a previously claimed line or choice. Mark an actual grant with `repeat: true` to apply it on each successful confirmation. Cancelling discards the active cursor and pending input. Prior committed actions and already seen lines remain recorded.

## Input and persistence

Use Interact or Context near a candidate. A manual save post wins if both are in range. Dialogue then handles its candidate before existing Interact/Context interactions such as exits, switches, progression markers or grab. Existing dedicated actions still apply when dialogue does not open. An unsafe attempted interaction consumes the dialogue edge and explains the refusal. Hit-stop, downed and respawning states, mounted or held attachments, pending form return, inverted gravity and active traversal can prevent opening. A successful opening consumes the tick before gameplay can advance.

Within dialogue, use Up/Down to select, Jump or Interact to confirm, and Grab, Context or Pause to cancel when permitted. Launcher requests explicitly close dialogue before opening the menu. Modal time freezes gameplay, including physics, combat, party AI, environment and world clocks. Opening, closing and focus transitions suppress held inputs until released. F1 shows scene/placement, graph, entry branch, active node, selected choice, history summary and feedback.

Conversation visits and NPC visits count successful openings, capped at a signed 32-bit maximum. Seen nodes and chosen choices are stable sets. The same NPC can share identity history across different conversations and rooms. The overlap latch is local to the room and is primed at arrival. History and claims survive death, stage retry, fresh room builds and member changes. F2 starts a fresh run. Save-enabled games persist run history at authored posts and events. See [the save contract](SAVE_REFERENCE.md#narrative-state).

## Quest and shop actions

Use an optional `action` object with required `kind` and `id` on an individual choice or a line without choices. The kinds are `acceptQuest` and `turnInQuest` with a quest ID, and `openShop` with a shop ID. Actions run on explicit confirm, after the final text page. A choice or line has either an action or a grant. A shop action ends its conversation and cannot have a choice `target` or line `next`.

```json
{
  "id": "submit",
  "label": "Submit the survey",
  "condition": { "kind": "questStatus", "id": "wind-survey", "status": "ready" },
  "action": { "kind": "turnInQuest", "id": "wind-survey" },
  "target": "finished"
}
```

Choices also check inherent action eligibility. An ineligible action hides the choice unless an authored `locked` explanation is present. Confirm rechecks eligibility and all reward costs. A refused action leaves the line or choice open with feedback and writes no choice history or reward claim. A successful choice is recorded before entering its target. Use `questStatus` or `questObjective` conditions in routing, visibility or placement gates. A shop opens only with usable RPG inventory, and closing returns to play with held inputs suppressed. Quest and shop entry reuse existing dialogue markers and safety checks. [Quest and shop fields and conditions](CONTENT_REFERENCE.md#quests-and-shops-7c1)

### Scripted event handoff

A terminal node or choice can use `"action": { "kind": "startEvent", "id": "signal-test" }` and omit its grant and next route. The event starts after successful confirmation and modal cleanup. A sequence can in turn open an existing conversation by local placement ID, with its authored speaker, choices and grants. Dialogue within an event cannot start an event or open a shop. It returns success on committed terminal confirmation. Use shared `eventCompleted` to select a line from durable sequence history, or a usual `chosen` condition to branch an event after a conversation. See [EVENT_REFERENCE.md](EVENT_REFERENCE.md).
