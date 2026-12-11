# Development workbench

Launch from an existing build with:

```sh
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --workbench
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --workbench --game copperline-errand --content-root ./content
```

For the Windows publish, run `Sandbox.exe --workbench`, optionally with `--game ID` and `--content-root PATH`. Without a root override, discovery uses the executable's adjacent `content` directory. The override is resolved from the working directory and must name the complete root containing `games` and its shared references. It is workbench-only. Legacy direct-launch flags, `--save-root`, and headless validation flags cannot accompany `--workbench`.

## Start and isolation

1. In **Start**, choose a game, scene, and named entry. A room without named entries exposes `default`. Choose **Controller** to select a profile, character or controllable party member. Choose **Forms** for the selected character's compatible forms. The list accepts a typed filter. Use the mouse, or Up/Down and Enter, and scroll or Page Up/Page Down for long lists.
2. **Start fresh test** probes clearance and follower formation with the real simulation and opens a paused room. An obstructed entry, restricted controller or blocked formation is rejected before replacing the current run.
3. Direct starts bypass the normal arrival route, node discovery/unlock and any prerequisite payment or activation for the selected initial form or recruited lead member. The normal starting gear and resources come from the selected identity. For a world room, the workbench starts a scratch attempt on the first owning node in ordinal ID order. It does not replay preceding quests, refill the stage as if a normal portal were used, or unlock other routes. After startup, exits, dialogue, events, rewards and conditions use the normal runtime.
4. **Fresh restart / clear spawns** uses the original start selection. It discards the world, party, dialogue, timer and reward state, runtime spawns, and tuning. **Esc** returns to Start from play. **Exit to normal launcher** disposes the workbench and opens a new ordinary launcher using installed content and its normal save location.

The workbench does not create a save store, resolve save revisions, read or list slots, or attach an autosave writer. Save posts remain available as inspector markers. The workbench bypasses their input and autosave semantics and displays **Test run / saving disabled**. Closing the workbench or exiting to the ordinary launcher drops all scratch state. The ordinary launcher uses its existing storage and validation rules after the mode switch.

## Playtest controls

| Control | Behavior |
| --- | --- |
| Run/Pause, **F5** | Start or freeze play. Gameplay keyboard and gamepad bindings come from the selected game. |
| Step, **F6** | When paused, dispatch one 1/60-second gameplay update through the existing input and collision path. Hold movement/run for the next step. |
| Queue jump / Queue attack | Toggle a one-tick Jump or Primary edge, consumed by Step. Ordinary action taps made while paused are discarded. |
| Speed | Cycle 0.25×, 0.5×, 1× and 2×. Scales elapsed time feeding the existing capped accumulator. Physics dt remains 1/60 second. |
| Fresh restart, **F7** | Rebuild at the original scene, entry and controller, resetting scratch state. |
| Reload, **F8** | Revalidate sources and build a replacement candidate. See the reload contract below. |
| Hide toolbar, **F10** | Collapse the workbench toolbar and inspector. Esc still opens Start. Playtest reopens with the toolbar visible. |
| **F11** | Borderless fullscreen from the browser. During play, use the game's configured fullscreen action. |

Function-key shortcuts in play are enabled only if the corresponding key is free in the active game. The buttons remain available. Pause, speed changes, tab switches and focus loss clear frame backlog and suppress held input. Focus regain stays paused. Active time counts active gameplay ticks across the run. The tick count includes gameplay updates spent in hit-stop or respawn. Dialogue, event, RPG, world-map, journal and shop modals block Step. Resume and use ordinary game controls to move through those modals. A narrative trigger can take ownership of a requested tick before movement runs. Workbench clicks do not issue game action edges. For the world map, a click outside the toolbar and inspection panel uses the existing map selector.

## Inspecting a test scene

Open **Inspect / spawn**. Hover the game viewport for read-only results. Click a point to pin it, then use **Cycle overlap** to traverse candidates in stable inspection order. The inverse letterbox and live render camera transform calculate the world location. Parallax tiles use their corresponding layer transform. Disable the inspector to reclaim the full viewport.

Toggle geometry, bodies/hurtboxes, attacks/projectiles, feet/support, traversal, camera and markers independently. The inspector shows runtime IDs, support normal and ignored decks, health and renewal, signals, exit destinations and local gates, and available dialogue/event/save data. **Full debug** also enables the existing detailed game diagnostics. Content shows the related scene, map, layer and catalog source paths. Placement provenance uses the stable reported ID in that source. Visual tile and collision identifiers can differ on maps with separate layers.

To spawn, pause the test, choose **Enemies** or **Props**, click a world point for the feet, select a catalog row and click **Spawn at point**. Enemy and prop spawning require the corresponding live subsystem. The engine checks scene bounds, geometry, other bodies and the selected definition before allocation. Bosses, player actors, arbitrary objects and runtime relocation are outside this tool. Debug IDs are unique within the test and do not replace authored placement IDs. Debug enemies use normal rewards inside the scratch run. Props are nontransferable. Fresh restart is the removal operation, including held objects, active attacks and attachment references.

## Content, art and tuning

- **Content** shows loaded manifests, rules, scene/placement records, Tiled roles, tilesets, profiles, combat actors/moves/projectiles, characters/forms/abilities, loadout/equipment, environment/props/vehicles, party, world, RPG, dialogue, quests, shops and events when defined. Search by the displayed category or stable ID. Scroll the detail pane for loaded fields and references. Paths are relative to the selected content root and the selected record offers **Copy path**.
- **Art** opens referenced PNGs from the validated snapshot. Movement supports authored idle/rise/fall frames and the same two-frame walk/run cycles at 9 FPS. Combat, traversal and environment/prop strips expose their fixed state or pose frames. Preview single images such as NPCs, portraits and icons. Use previous/next, facing, Fit/1×/2×/4×, pixel grid and foot anchor controls. An archetype sprite can show its body, hurtbox and muzzle; a scene-specific collider or transformed runtime body is visible in playtest. An atlas can show the whole sheet or individual tiles with GIDs, source rectangles, margin, spacing, offset and flipped examples used on a map. All previews use nearest sampling.
- **Tuning** shows authored values, effective movement and camera, session values, source and legal range for editable fields. The policy pane includes live traversal, character and ability status, combat, physical, vehicle, loadout, RPG, party, quest and event information as available. Changes use the existing session layer. The `−` and `+` buttons adjust acceleration/deceleration, walk/run speed, gravity, jump speed, air control and zoom. No collider replacement or resource refill occurs. **Reset tuning** restores authored resolution. **Copy movement patch** copies a typed movement patch with the current changed fields, preserving zero values. Review it before pasting into a supported movement scope. Zoom is session-only in the clipboard workflow. Room travel, restart and reload clear overrides.

## Validation and reload

**Validation** shows the descriptor scan, legacy manifest checks when present, and structural errors with authored paths. **Decode all game PNGs** additionally decodes referenced PNGs from each structurally valid descriptor. A broken game is reported independently of the others. The command-line validators remain available independently:

```sh
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --validate-all
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game copperline-errand --validate-content
```

Edit JSON, Tiled TMJ/TSJ or PNG files on disk and choose **Reload**. The content root must remain intact. For source iteration, pass `--content-root ./content` or point at a temporary copy of the whole tree. A normal build or publish copies repository content into the build or publish directory. Editing repository content has no effect on a running installed-root workbench until the updated files are copied there and reloaded.

Reload repeats discovery, typed content/reference checks, image metadata checks and PNG decoding. It prepares fresh content, input definitions, a view, and, if a test is open, a cleared scratch run at its selected starting IDs. It commits only after preparing the candidate. The last working view retains its own PNG bytes, including images that have yet to be drawn. Invalid JSON, map data, PNGs, or removed starting IDs retain the prior usable test and report the error. For an intentionally removed ID, use **Start → Games** to reopen the refreshed game explicitly and select a new start. Save revisions and authored files are untouched. Validators check structure, references and supported arrival clearance. Route solvability is a playtest.

## Suggested desktop playtests

- In **Movement Save Lab**, select `course / runway-rest`. Queue Jump, Step once, and verify a single tick. Run at 0.25× onto the slopes. Pause, change run/jump speed and zoom, then reset tuning. Compare with a normal launch and use the same Runway Post to confirm normal saves are still offered.
- In **Character Lab**, choose a supported form in the Concourse. Compare its traversal policy and named exit behavior with its base form. Preview the form poses, mirror them, switch frames and check anchor placement.
- In **Platforming Sandbox**, choose `tiled-gallery / pump-dock` or `upper`. Turn on geometry, support and markers. Inspect collision cells, a visible tile, and the nearby exit. In a clear area spawn a non-boss enemy and a crate. Try a blocked point, then fresh restart and verify both debug entities are gone.
- In **Copperline Errand**, start `rpg-vault / vault-resume` to inspect events and the locked progression context. Start `rpg-hub / station-resume` to test dialogue and authored gates. Check the quest, event and condition records. Step should refuse during a dialogue or event and ordinary controls should continue it after Run.
- In a temporary content copy, change a profile label, a visual Tiled tile and a dimension-compatible PNG. Reload and compare the differences in Content, Art and Playtest. Corrupt an authored value or image while a test is active. Reload should report a failure and the previous test should still Step. Restore the copy and reload again.

Controller browsing, file export, arbitrary teleport, checkpoint-only restart and live in-place replacement are outside the workbench. The debugger uses the current content schemas and desktop renderer. Procedural adventures remain deferred.
