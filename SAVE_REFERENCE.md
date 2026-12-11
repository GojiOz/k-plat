# Local saves

Movement Save Lab, RPG Adventure Lab, Dialogue Lab and Copperline Errand support authored saves through the game selector. One-Hit Arcade Lab and Dialogue Walk use in-memory runs. Legacy direct launch flags such as `--rpg` still launch straight into play. Use `--game rpg` for slots.

## Playing and managing slots

- At a blue save post, stand on the ground and press Interact (E or the controller's right face button). Choose a numbered slot. Confirm before replacing an occupied slot. The slot menu freezes play. Esc or right face goes back. Esc during play opens the launcher menu.
- The RPG Adventure Lab writes the separate **Autosave** slot when a configured event succeeds. Each successful autosave replaces that slot and keeps its previous valid primary as a backup. The three manual slots are independent. New Game starts a fresh run in memory. The first eligible autosave may replace the existing autosave. F2 starts fresh and leaves files alone. Closing the window or returning to the selector discards unsaved progress.
- Continue selects the newest compatible, restorable primary, including the dedicated autosave. Load displays valid primaries and available backups. Choose a backup explicitly to use it. Loading leaves the files alone. The game refuses to overwrite an unreadable or incompatible primary. Use confirmed Delete to remove a primary and its backup.
- The HUD reports success or failure and shows the last successful save location. A failed autosave leaves completed gameplay and prior disk saves in place. Unavailable or read-only storage still allows a new in-memory run.

The default root is `%LOCALAPPDATA%\KPlat\saves` on Windows and the .NET LocalApplicationData directory plus `KPlat/saves` on Linux, typically `~/.local/share/KPlat/saves`. Supply `--save-root PATH` for portable storage. Relative paths resolve from the working directory. The root must be outside authored content. Symlink and reparse-point components are rejected. Each descriptor ID has its own folder containing `slot-1.json` through `slot-3.json` and, where enabled, `slot-4.json` for autosave.

## Authoring

Set descriptor `savePolicy` to `none` (default), `savePoints`, `autosaves` or `both`. `manual` is a legacy schema-1 reader policy for the original static movement fixture. New schema-2 writes require the authored policies. A manual policy requires an Interact marker. An autosave policy requires an automatic trigger.

Use a source-neutral `SavePoint` rectangle and a named entry in the same scene. In Tiled, place an `Entry` point with its `entry` string, then place a `SavePoint` object with these properties. In a native scene patch, `saveEntries` maps identifiers to `{ "x": 510, "y": 1536 }` feet and `savePoints` is an array of records with a required `area` object containing `x`, `y`, `width` and `height`. Coordinates and dimensions are in world units. Native `default` remains reserved for the original scene entry.

| Property | Contract |
| --- | --- |
| `id` | Stable gameplay ID, unique within the scene. |
| `entry` | Named resume entry. May use the existing default entry. |
| `trigger` | `interact` (default), `overlap`, `checkpoint`, `entry`, or `outcome`. |
| `event` | Omit for `interact` and `overlap`. Use the checkpoint ID for `checkpoint`, the arrived entry ID for `entry`, or `stage-id/outcome-id` for `outcome`. Put the marker in the scene that is active after the event. |
| `condition` | Optional world condition ID. It must pass when the interaction or event commits. |
| `label` | Optional display name of 1–80 characters. Defaults to the marker ID. |

Interact uses the region at input time and after the completed tick. When Interact targets a save post it takes precedence over other interactions, so leave space between a post and a door, button or pickup requiring Interact. The rectangle on event-only markers is editor metadata. An overlap marker fires once per entry into its rectangle. Leave and re-enter to retry when the condition is blocked or writing fails. A checkpoint event uses actual activation of a different checkpoint from the currently active one. An entry event requires successful authored travel or stage arrival. An outcome event runs after the outcome reward and any destination arrival. If arrival and outcome both match, the outcome takes precedence. F2, initial game construction, failed travel, death and load emit no save events.

Choose grounded anchors with normal gravity, clearance for all allowed bodies, and accessible space where companions can safely regroup. Exact authored companion markers on the entry take precedence over the nearby formation search. A save is refused if the restored formation is blocked. Put persistent gates on a durable condition or give the party a reachable way around them. Leave access to origin rooms for props or vehicles needed after a reload. Author independent checkpoint refill actions where wanted. A save at a post does not grant the refill.

## What survives

| System | During play | Across schema-2 reload |
| --- | --- | --- |
| Resume context | Movement, camera and current room state remain live. | Selected character or profile, scene, named restart entry, accumulated active ticks, world attempt, and authored selector region when applicable. Standing pose and camera are rebuilt. |
| Characters and combat | Standard form, item, hit and recovery behavior. | Current form, selected form, unlocked forms and abilities, finite duration/cooldown, HP, current or dormant ammo, lives, deaths, score, invulnerability and saved attack recovery. Active hitboxes, charge, projectiles and hit stun reset. |
| Resources and equipment | Per-member active and dormant values follow existing rules. | Pool balances and regen delay, ability charge/recharge/cooldown, weapon ownership and selection, reserve balances, equipment slots and remaining effect ticks/uses. Derived capacities follow authored rules and may clamp a dormant balance when a newly active scene suppresses a modifier. |
| Party | Live companions can wait, follow, hold, park or go dormant. | Recruited roster, active leader, downed/reserve status, per-member state and shared claims. Live and parked companions regroup where the active room supports them. Parked position, orders and AI timers reset. |
| RPG and world | Standard grants, attempt tracking and replay behavior. | XP, ranks, points, learned IDs, shared or individual items, currency, unique gear allocation and pending level grants. World nodes, stages, outcomes, flags, counters, attempts, records, visits and reward provenance persist. Resuming an attempt does not start another. A completed result is retained in the world ledger. |
| Enemies and pickups | Scene lifecycle determines whether actors and pickups renew. | Never-respawn enemy defeats, score/reward provenance, combat pickups and permanent loadout claims persist. Renewable enemies and timed/reentry/checkpoint pickups start from their authored state. Unclaimed drops reappear at the authored source; spent one-shot drops stay spent. |
| Environment | Moving machinery and local timers follow existing scene policy. | Key balances, spent keys, keyed gates, one-shot rewards, pending authored rewards, non-resettable once switches, latched plates and destroyed nonregenerating non-resettable blocks persist. Toggle switches, ordinary pressure state, platform phase, temporary obstacles, traps and renewal clocks rebuild. |
| Props and vehicles | Transfers keep the live origin identity and state under existing travel rules. | Ordinary props and vehicles return to authored origins. Their position, condition, resources and relationships reset. Away and host ledgers are rebuilt empty. Vehicle one-shot drop provenance uses the origin ID. Reload is on foot and empty-handed. |
| Checkpoints | Death and checkpoint activation use the existing policy. | The retained checkpoint ID is restored for each saved room. Loading does not activate the checkpoint. Entering play from the anchor follows normal future activation rules. |

Manual and overlap writes require a grounded, standing controller. Unsafe mounted, held, gripped, grappled, inverted, forced-return, pending-death and debug-tuned states are refused. Committed arrival/checkpoint/outcome events may normalize movement at the anchor. A pure end screen has no resume context. Exact enemy AI, moving platform phase, freely placed puzzle pieces, procedural layouts and live modal cursors are outside this format. Design persistent puzzles around logical changes and accessible authored reset locations.

## Narrative state

Schema 2 uses an optional `adventure.narrative` section. A game with a dialogue catalog requires that section, including when dialogue is disabled by room rules. An enabled quest or shop catalog also creates a narrative owner when a dialogue catalog is absent. It contains `visits` (conversation counts), `npcVisits` (NPC counts), `seen` (qualified node IDs), `choices` (qualified choice IDs), and standalone `flags`, `counters` and `claims`. In a run with a world owner, standalone flags, counters and claims are empty. The existing world section stores these states, and the RPG section records its own transaction provenance. The candidate restore verifies declared IDs, valid history paths, nonnegative bounded values and known grants before replacing the current session.

Dialogue resumes at the save point's named entry with committed history and rewards. The dialogue cursor, text page, selection and trigger latch are transient. Restore primes overlapping automatic dialogue triggers until the player leaves. The launcher closes ordinary dialogue. While a sequence owns the dialogue, the launcher suspends it until play resumes. Manual saves remain tied to authored posts. An active conversation cannot be saved, and opening or restoring a session runs no dialogue actions.

The optional section keeps the schema-2 shape compatible with saves from games without a dialogue catalog when their content revision matches. The whole-content-root revision policy still applies. Installing this milestone's new content changes that revision, so slots from earlier packages require the original matching content.

## Quest and shop state

Schema 2 adds two optional properties under `adventure`. A property is required when its catalog is available and otherwise omitted.

- `quests.history` maps accepted quest IDs to `active` or `completed`. `quests.achieved` is an array of unique `quest/objective` IDs for latched objectives. The runtime derives availability and readiness from current conditions. All completed quests require their `quest:<id>` claim in the world or standalone narrative ledger, plus the same claim in the RPG ledger if the quest carried an RPG reward. Restore verifies the claims and required latches against the quest history.
- `shopStock` maps `shop/offer` to the quantity purchased from that finite offer, with positive values bounded by its authored stock. An omitted offer has had zero purchases. Wallet and items remain under RPG ownership. Selling leaves the purchased quantity unchanged.

Save at an authored post or event after closing the modal. Loading rebuilds the run at the authored anchor and reinstates state without executing dialogue, quest rewards or shop trades. The journal selection and shop cart, mode, feedback and selection are transient. F2 resets in-memory history, latches, wallet, inventory and stock and leaves saved slots intact. Narrative-only and non-quest schema-2 payloads keep their prior shape and load under the existing exact-content revision rule. Installing this milestone's changed content root changes its fingerprint.

## Format and filesystem behavior

Schema 2 is a typed JSON envelope. SHA-256 covers the compact UTF-8 payload and detects accidental corruption. The envelope carries the descriptor ID, UTC timestamp, title, schema and exact content-root revision. The revision currently hashes every ordinary file under installed `content`, including shared content and art. A change anywhere in that root invalidates existing slots. Descriptor `version` is display metadata.

The reader limits schema-2 files to 512 KiB, JSON nesting to 20 and arrays to 8,192 items. It rejects duplicate fields at any nesting level, unknown fields, invalid values and unresolved authored references. Required constructor fields must be present. Subsystem sections may be null when their owner is absent. Candidate reconstruction runs headlessly against authored definitions, applies durable owners and room deltas, places the bodies and republishes occupancy. It does not advance a tick or run starting, level-up, checkpoint or arrival grants.

The schema-1 static movement reader still requires the original game and matching content revision. There is no migration and no reinterpretation as a named-anchor save. Earlier packaged Movement Save Lab slots will typically fail revision compatibility because their authored content differs. A failed load or overwrite leaves existing files alone.

An exclusive per-slot lock covers overwrite validation and the write. A unique same-directory temporary file is flushed before rename or atomic replacement, which keeps the previous primary as `.bak`. Leftover temp files are ignored. Lock files may remain as placeholders. Durability depends on the OS and filesystem.

## Manual walkthrough

1. Launch `--game movement --save-root <test-directory>`. Walk right to Runway Post, save slightly left of its center, exit, then Continue. Verify the restart feet are at the center anchor. Jump and try Interact as you land. Try a second slot, explicit overwrite, and F2.
2. Launch `--game rpg` with the same test root. Follow the Copperline route in README. Collect supplies, equip treads, use a tonic, calibrate in Survey Path, allocate Drive and Ion Handling and learn Ion Training. Recruit Beacon for an active formation or Rivet to check reserve and gear transfer. Save at Survey Post while combat is dormant, then load and travel back into combat.
3. Enter Training Field and cross Training Checkpoint. Observe the entry and checkpoint autosaves. Defeat the sentry, leave the ore uncollected and save at Training Post. Relaunch and load. Verify the sentry stays defeated and the ore appears at its authored spawn. Collect it, save again and check it stays spent. Carry the training crate through the west door to Survey Path and drop it before saving. Load and return to the Field to see the crate at its origin. After learning Ion Training, board the Field cart and take the east shortcut to Station. Dismount, save and reload. Return to the Field to see the cart restored at its origin.
4. Enter the Vault and cross Vault Approach. Verify the autosave fires once until you leave and return. Defeat the Warden and collect the archive key. Pass the normal seal marker and use Interact beside the archive gate to open it. Continue to the hidden archive and Interact. Its autosave resumes at the Station lift with the secret outcome, reward and attempt records. Re-enter the Vault and verify the gate is open and the Warden stays defeated. Complete the normal seal route in another run.
5. Fill all inventory slots before the normal seal to test a denied reward with no autosave. Compare two numbered slots and the separate autosave. Try an incompatible or damaged primary with a valid backup and load the backup explicitly. Try a read-only test root and verify the autosave failure message. Try One-Hit Arcade Lab and verify its no-save status.

### Scripted event history

Adventure schema 2 optionally stores an `events` object with sorted `completed` sequence IDs, `placements` as `scene/trigger`, and `claims` as `event:sequence/step`. Available event catalogs expect this section. Data is validated against the exact content revision and against the matching shared and RPG claims. Legacy games omit the object. The existing named save anchor reconstructs the scene and leaves the event runner idle. Save requests during an active sequence are refused. Terminal travel can use the existing entry autosave after event completion. See [EVENT_REFERENCE.md](EVENT_REFERENCE.md).

## Workbench test runs

`--workbench` starts an isolated test run with saving disabled. Ordinary slots and revisions are never opened in this mode. The inspector shows authored save markers. Choosing **Exit to normal launcher** ends the test and opens the regular launcher at its usual storage location. See [WORKBENCH_REFERENCE.md](WORKBENCH_REFERENCE.md).
