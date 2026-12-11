# Local saves

The Movement Save Lab is the shipped manual-save fixture. The eight legacy labs and the One-Hit Arcade Lab use in-memory runs. This branch implements a subset of the Milestone 7A persistence contract.

## Using slots

Launch the selector with no arguments, or open the fixture's game menu with `--game movement`. New Game starts a fresh in-memory run. During play, stop on terrain and open the launcher menu with Esc or by holding controller Back and pressing Start. Choose Save and a numbered slot. Overwrite requires confirmation. F2 starts fresh in memory and leaves files alone.

Continue chooses the newest valid primary slot. Load lists primary slots and any available backups. Choose a backup explicitly to restore it. That choice leaves both files intact. An unreadable or incompatible primary cannot be overwritten through the save menu. Explicitly deleting a slot removes its primary and backup. Backing out to the selector asks for confirmation. Closing the window discards unsaved progress. There is no implicit write on exit or reset.

The default root is `%LOCALAPPDATA%\KPlat\saves` on Windows and the .NET LocalApplicationData directory plus `KPlat/saves` on Linux, typically `~/.local/share/KPlat/saves`. Supply `--save-root PATH` to use a different root. Relative paths resolve from the working directory. The root must be outside authored content, and symlink/reparse-point components are rejected. Each game has a directory named after its descriptor ID and slots 1–3.

## Format and file behavior

Schema 1 uses a JSON envelope with a SHA-256 checksum over the compact UTF-8 JSON payload. The checksum detects accidental corruption. Game ID, title, UTC save timestamp, content revision and schema are stored in the payload. The movement section holds the scene and entry IDs, profile, feet, facing, terrain support ID, coyote time, camera center and elapsed active ticks at 60 Hz. Version 1 rejects unknown versions and requires the matching game and revision. Revision hashes every ordinary file in the installed content root, including shared dependencies and artwork. Edits anywhere in that root invalidate earlier saves. Authored descriptor version text is display metadata.

The reader limits files to 64 KiB and JSON nesting to 12 levels. The movement payload has a fixed shape and accepts no collections. Readers validate the checksum, field shape, IDs, bounds and terrain clearance before the launcher replaces the current session. The candidate recreates only the authored static terrain and profile before applying state. Future versions need explicit migrations with validation and tests for each supported source version.

The writer creates an exclusive per-slot lock, writes a unique temporary file beside the slot and flushes it before rename or replacement. Overwrite keeps the former primary as `slot-N.json.bak`. Temporary files left by an interrupted process are ignored. Lock files may remain as harmless placeholders. Durability depends on the filesystem and OS.

## Coverage

| Mutable system | Policy in schema 1 |
| --- | --- |
| Active game, scene, entry, profile, feet, facing, terrain support, coyote time, local active ticks | Preserved in the supported static movement scene. |
| Velocity, motor orientation and stance | Stable zero-velocity, standing and baseline gravity required. |
| Input buffers, window state, debug visuals | Reset on load. Pending buffered jumps and drop-through prevent capture. Debug tuning edits prevent saving. |
| Camera | Tracking center and authored settings restored. Camera zones and forced scroll are outside fixture coverage. |
| Character runs, forms, abilities, loadouts, equipment, shared claims and resources | Save policy unavailable for games using these systems. |
| Combat actors, enemies, HP, ammo, invulnerability, recovery, lives, score, deaths, projectiles and attack registries | Save policy unavailable for combat games. |
| Party bodies and roster, recruitment, dormant or parked members and RPG state | Unsupported. |
| World map, stage and outcome records, flags, progression provenance and fresh-attempt rebuilds | Unsupported. |
| Room lifecycle, linked travel, retained or inactive rooms, arrivals and transfer ledgers | Unsupported. The eligible scene has a static default entry. |
| Environment state, movement and renewal clocks, keys, switches, doors, blocks, traps and drops | Unsupported. |
| Props, vehicles, moving supports, occupancy and attachments | Unsupported. |
| Checkpoint and entry autosaves | Unsupported. The fixture uses explicit manual writes. |
| Narrative and procedural layouts | No save sections in schema 1. |

Capture occurs after the last completed fixed step with the launcher menu freezing further ticks. Resume continues from the saved position. The supported baseline is a resting player on static terrain in a single scene with no travel, dynamic environment, traversal, combat, character, party, vehicle, world or RPG state. An attempted airborne save returns an error while the run remains suspended at that point. Resume and land before trying again.
