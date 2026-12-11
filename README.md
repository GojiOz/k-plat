# K-Plat

K-Plat is a native, single-player 2D platformer framework. Milestone 1 ships a playable movement and physics sandbox with a labeled course and a practice variant. Milestone 2 adds a shared combat course with numeric-HP and one-hit arcade rules. Milestone 3A adds a dynamic environment course with external object placements. Milestone 3B adds a physical interaction course with props, carrying, throws, pressure plates and creature riding. Milestone 3C.1 adds a conventional locomotion course with profile-specific traversal. Milestone 3C.2 adds an exotic traversal lab for grappling, swinging, gravity reversal and surface crawling. Milestone 4A adds an editable Tiled introduction and feature gallery, with the same runtime as the eight legacy courses. Milestone 4B connects the Tiled courses and a new Pump Annex through named arrivals, run state and camera zones. Milestone 5A adds a separate character lab with a run-start roster, transformations and resource-limited abilities across two connected Tiled rooms. Milestone 5B adds a separate power-up and loadout lab with typed pickups, equipment, and the Switchback triple changer. Milestone 5C.1 adds the Vehicle Yard and Range Bay with independent possessable mounts and vehicles. Milestone 5C.2 adds the Expedition and Reserve Labs with AI companions, independent character state and playable party switching. Milestone 6A adds the World Lab with stage selections, branching routes and in-memory progression. Milestone 6B adds the optional Copperline RPG Lab with per-member levels and ranks, inventory, manual equipment, learning and recruitment. Milestone 7B adds optional NPCs and branching dialogue with persistent history. Milestone 7C.1 adds optional quests, a journal and checked RPG shops. Copperline Errand reuses the station and annex to demonstrate both systems. All courses use original placeholder art.

## Build and run

Install a stable .NET 10 SDK, version 10.0.404 or later within .NET 10. The desktop app uses Raylib-cs 7.0.2. Windows 11 x64 is the primary playtest target. The same project runs on Linux x64 with X11, OpenGL and the usual raylib desktop libraries.

From the repository root:

```sh
dotnet restore KPlat.slnx
dotnet build KPlat.slnx --no-restore
dotnet run --project src/Sandbox/Sandbox.csproj --no-build
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --sandbox
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game movement --save-root ./scratch-saves
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game dialogue --save-root ./scratch-saves
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game dialogue-walk
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game copperline-errand --save-root ./scratch-saves
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game movement --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --validate-all
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --characters
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --loadout
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --vehicles
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --party
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --party-reserve
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --world
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --rpg
dotnet run --project tests/Simulation/Simulation.csproj --no-build
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --characters --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --loadout --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --vehicles --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --party --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --party-reserve --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --world --validate-content
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --rpg --validate-content
dotnet publish src/Sandbox/Sandbox.csproj -c Release -r win-x64 --self-contained false
```

The publish output is `src/Sandbox/bin/Release/net10.0/win-x64/publish/`. Run `Sandbox.exe` from the published files with the .NET 10 runtime installed. The app discovers descriptors in `content/games` beside the executable. Use `--sandbox` for the original direct launch, or `--game ID` to open a discovered game’s menu. Run `Sandbox.exe --characters` for the character lab or `Sandbox.exe --world` for the World Lab. Keep the executable and its content directory together when copying a build.

The executable test harness returns a nonzero code on failure and runs headlessly without loading native raylib. It covers fixed ticks, input edges and suppression, jump timing and air control, thin solids at high speeds, slopes and seams including overhead clearance, one-way surfaces, camera and typed rules, plus combat timing, charge and input cancellation, projectile collision order, stomp priority, damage, boss phases, checkpoints, lives and renewal. Environment checks cover transport, blocked motion, one-way crossing, surfaces, signals, gates, keys, rewards, regeneration, hazards and active-tick clocks. `--validate-content` checks the manifest, all scene/profile combinations, bindings, combat and environment catalogs, physical definitions and placements, and artwork headers without opening a window. Physical checks cover input arbitration, carry clearance, stack and platform transport, prop occupancy, thrown impacts, riding, and lifetime recovery. Traversal checks cover capability resolution, stance clearance, region transitions, movement budgets, slam, moving support, combat and carry. Exotic checks cover grapple selection, tension, reeling, moving anchors, obstruction, inverted support and jumps, zones, surface corners, carry refusal and shared combat. Importer checks cover atlas and layer normalization, all orthogonal transforms, malformed data, manifest selection, and imported placements in the simulation. Content validation checks referenced map, atlas and image headers. The desktop decodes Tiled textures on first draw. Travel checks cover native and imported routing, interaction and key arbitration, live destination clearance, resource retention, scene renewal, transfer and origin recovery, camera zones and reset.

## Development workbench

Run `dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --workbench`, or use `Sandbox.exe --workbench` from a Windows publish. Add `--game ID` to preselect a game and `--content-root ./content` to work directly with source content. Start a fresh test from a named entry, run or single-step the actual simulation, inspect entities and rules, tune movement and zoom, spawn checked test entities, preview artwork, and reload edited content. Workbench saves are disabled. See [WORKBENCH_REFERENCE.md](WORKBENCH_REFERENCE.md) for controls, reload behavior and smoke tests.

## Game selection and local saves

Use Up/Down or D-pad to move, Enter or bottom face to accept, and Esc or right face to go back. You can also click menu rows. During a run launched from the selector, Esc or controller Back + Start opens the launcher menu and suspends simulation. Re-entering play suppresses held inputs.

The One-Hit Arcade Lab starts with three lives and uses no saves. In Movement Save Lab, use Interact at Runway Post to choose a manual slot. In RPG Adventure Lab, use the blue save posts and the separate autosave slot. Launch either from the selector or with `--game movement` or `--game rpg`. Continue resumes at a named anchor with durable progression. See [SAVE_REFERENCE.md](SAVE_REFERENCE.md) for controls, compatibility, test routes and the room reset policy.

To smoke-test the launcher, save from the left side of Runway Post, return to the selector and Continue. Confirm you resume at the center anchor with the same profile. Repeat with Slot 2, then try interacting in mid-jump. Overwrite Slot 1 once and explicitly load the prior backup from the Load menu. Try F2, New Game, and deletion cancellation while checking that the other slot remains intact.

## Dialogue Lab and Dialogue Walk

Choose **Dialogue Lab** for the connected station, annex and training adventure. Choose **Dialogue Walk** for a small movement-only dock with in-memory history and a hidden gameplay HUD. Use E or the controller right face button to talk or inspect. Use W/S, Up/Down, stick or D-pad to select a choice. Confirm with K/Space or the bottom face button, or press E. Cancel with L, Tab or the controller right face button. Esc closes the conversation and opens the launcher. F1 displays interaction and narrative diagnostics.

1. In Dialogue Lab, talk to Mara just right of spawn. Read her directions, inspect the visible Ion Training lock and ask for survey clearance. The survey door at the right end of the platform opens. Check Mara's repeat greeting and read the nearby signal board.
2. Ask Rivet to join before taking the supply allotment to see the Brass denial. Take Mara's allotment and verify it grants one ore, 25 XP and 5 Brass once. Recruit Rivet for 3 Brass, then use M/N to switch party members. For the full-inventory denial, start a separate run and collect the four distinct supplies on the platform before asking for the allotment.
3. Stand at Station Post between Mara and the signal board. Save, return to selection and Continue. Check the greeting, one-time claim and survey gate. In the annex, enter and leave the wind sensor's area and confirm a reading on each visit. Use P to allocate one Drive rank and learn Ion Training at level three. Return to Mara to see the trained response, or complete the vault and return for the stage outcome response.
4. In Dialogue Walk, light the lamp via Mara, read the dock notice and continue right to her lookout. Return to toggle the lamp off. Press F2 to reset the dock. On either demo, check held confirm, focus changes, cancel, fullscreen letterboxing and gamepad navigation.

Dialogue uses instant text and stationary NPCs. Dialogue progression saves at authored anchors after conversation. Edit the included TMJs and catalog JSON using [DIALOGUE_REFERENCE.md](DIALOGUE_REFERENCE.md) and [TILED_REFERENCE.md](TILED_REFERENCE.md#npc-and-inspectable-placements-7b).

## Controls

| Action | Keyboard | Controller 1 |
| --- | --- | --- |
| Move | A/D or Left/Right | Left stick or D-pad |
| Up / down | W/S or Up/Down | Left stick or D-pad |
| Jump | K or Space | Bottom face button |
| Run | Either Shift | Right trigger |
| Dash or Down + Dash to slide | O | Right bumper |
| Traversal modifier and action, including surface attach and release | Q | Left bumper |
| Aim and toggle Grapple | R | Left stick click |
| Reverse gravity | T | Right stick click |
| Drop through a one-way platform | Down + Jump | Down + bottom face button |
| Primary melee | J | Left face button |
| Secondary fire / charge and release | I | Top face button |
| Special quick shot | U | Left trigger |
| Interact with a switch, keyed gate, or door | E | Right face button when no grab action is available |
| Grab, lift, grip, or throw | L | Right face button |
| Throw straight down | Down + Shift + L | Down + right trigger + right face button |
| Drop held entity | Down + L | Down + right face button |
| Pull a gripped object | Hold L and move away | Hold right face button and move away |
| Next form / next roster entry (character lab) | B | Back + D-pad Right |
| Transform / confirm roster entry (character lab) | V | Back + D-pad Left |
| Pause / resume | Tab | Start |
| Debug / live tuning | F1 | Unbound |
| Fresh sandbox run / reset to current entry | F2 | Unbound |
| Cycle scenes in manifest order | F3 | Unbound |
| Cycle eligible profiles | F4 | Unbound |
| Borderless fullscreen | F11 | Unbound |

In combat, Precise can melee and stomp, Momentum can shoot with unlimited ammo, and Hybrid can melee, stomp and shoot with finite ammo. Press Primary on the ground or in the air for different strikes. Press Primary during recovery to queue the follow-up on moves with a chain. Tap Secondary for a normal shot or hold it until full charge and release. Special fires a normal shot immediately. Hold Up or Down to shoot vertically and add Left or Right for diagonal aim. The movement and practice courses still use Down + Jump for intentional platform drop-through. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) for rebinding.

With debug open, use Page Up / Page Down to select a setting, Minus / Equals to adjust it, and Backspace to restore authored values and zoom. Edits are session-only. F2 and pit respawns retain live settings. A scene change clears live movement and zoom edits. A profile change clears live movement edits and retains zoom. In the movement scenes, switching scenes or profiles spawns the player at the selected entry. Combat and environment scenes are cached independently for the current run, including player location, checkpoint, score, lives, pickups and defeated placements. F4 switches combat profiles at the current position when the new collider fits. F2 clears every cached scene and starts the selected scene at its entry. Pause and focus changes suppress held gameplay inputs until released and cancel charging. Hit-stop discards interaction edges.

To edit content installed next to an executable, restart that executable afterward. When editing repository content, rebuild before using `--no-build` so the changed JSON is copied. See [ASSET_MANIFEST.md](ASSET_MANIFEST.md) for art replacement.

## Traversal course

Press F3 six times from the starting course. F4 cycles the original profiles and four traversal profiles. Agile has air jumps, dash, slide, wall jump, mantle, charged jump and slam. River climbs and swims, including while armed or carrying. Aerial has an air jump, glide, hover and directional flight. Traversal Lab combines those capabilities. Signs and checkpoints mark each practice area. Lower decks, stepping platforms and the ladder corridor provide return routes for profiles with fewer capabilities.

- Press Jump again after the ground or coyote jump for an air jump. Down + Jump on one-way support takes precedence and drops.
- Press Dash to burst. Down + Dash on the ground starts a slide where enabled. Hold Down on the ground to crouch and steer to crawl. Release Down to stand when there is room.
- Hold toward a solid wall while falling to slide. Jump while touching the wall to launch away. Reach an exposed ledge while falling, then press Up to mantle, Jump to release outward, or Down to drop.
- Press Up or Down to climb. Enter a ladder, rope or vine from below, the side, or a one-way top. Jump dismounts. In water, use movement directions to swim, then press Jump near the surface to breach. Non-swimmers can wade and jump from support.
- Hold Down and press and hold Traversal on ground to charge. Release Traversal to jump. In the air, Down + a fresh Traversal press slams. Hold Traversal without Down and steer to fly, hold still to hover, or descend to glide when the active profile and remaining budgets allow.
- Grab and throw resolve before traversal. The existing throw aims and button combinations still apply. Carry or grip prevents new aerial specials and low stances. F1 shows the resolved mode, contact, active volume, counters and blocked stand or mantle.

## Exotic traversal lab

Press F3 seven times from the starting course. Press F4 for **Grappler** (swing), **Puller** (pull), **Gravity** (flip and zones), **Crawler** (walls and ceilings), or **Exotic Lab** (all four). The original profiles and conventional traversal profiles can use the lower routes. Signs and checkpoints mark each station.

- Aim with the direction controls and press Grapple. Neutral aim points up on the lab profiles. With Exotic Lab, hold Run when pressing Grapple to pull. Otherwise Grapple selects swing. The outlined anchor is the best visible eligible point. Pull releases at its authored stop distance. Press Grapple or Jump to release either mode. Releasing preserves velocity subject to collisions.
- While swinging, steer left or right to pump. Hold Up to shorten the rope or Down to lengthen it. Time release near the end of the arc to cross the pit. A closed gate blocks the rope. Try Interact at the switch, and try a shot while attached. Grapple has three uses per support cycle in the lab.
- Press Gravity Flip beneath a roof. Jump pushes away from the underside. Walk off the end to see inverted free fall. Moving solid ceilings carry you while supported. The marked zone reverses eligible profiles automatically and restores their previous orientation on exit. One-way and slope tops remain world-oriented.
- Jump toward a solid crawl face, then press Traversal within reach. Hold Up or Down on a wall and Left or Right on the ceiling. Move into a connected inside corner to turn onto the next face, then use its tangent controls. Jump pushes away from the face. Press Traversal again to release without a jump.
- Use F1 to inspect normals, the current anchor and blocked candidate, rope slack and correction, zone and surface contact, and timers. F3 retains live ability state. F2 starts a fresh run. F4 checks standing clearance and resets ability state on success.

## Tiled courses

Press F3 eight times from the starting course for **Tideworks Introduction** and nine times for **Tideworks Gallery**. The introduction supports movement and drop-through practice. The gallery has combat, props, mechanisms, an elevated route and traversal profiles. Use F4 for River to climb and swim, or choose Grappler, Gravity or Exotic Lab to try the anchor and inversion stations. The rightmost goal in the gallery uses the usual course-clear status. F1 shows the map source, effective layer visibility and parallax, geometry and marker IDs, and the tile under the mouse.

From the Tideworks Introduction, run right through the automatic gallery exit. Press E near the Gallery's west edge to return to the introduction's east arrival. The Gallery's far-right route also returns after you touch the local goal. At the dock checkpoint, the pump door is just right of the ammo pickup. Press E to reach the Pump Annex. The recognizable floor and parallax conduits lead past a forced camera zone, a higher-priority fixed lock and a pit. Use the door you came through to transfer a carried travel crate back. The rightmost door drops it before departure. An upper gallery door enters the annex from its inspection landing. F3 also reaches the annex after the Gallery and remains a debug shortcut.

The Gallery keeps its machinery and renews its training target on an authored return after defeat. The Annex rebuilds ordinary local props and clocks but its guard stays defeated. Use Hybrid to compare ammo between the Gallery, the Introduction and the Annex. F1 shows arrival, local checkpoint, exit rejection, the held placement's origin, visit count, active zone and world viewport. F2 starts a fresh run in the selected scene.

Open `content/tiled/k-plat.tiled-project` in Tiled to edit the supplied maps. Tiled is optional for build, play and validation. See [TILED_REFERENCE.md](TILED_REFERENCE.md) for the supported JSON subset, authoring examples and the edit/save/restart workflow.

## Character and form lab

Launch with `--characters`. Press B to cycle the roster and V to confirm. On controller hold Back first and press the corresponding D-pad direction. Simulation is paused at the roster. During play B cycles the target and V attempts the change. Press V again during startup to cancel. Selecting the active form and pressing V requests the base form. F2 discards the run and returns to the roster. F3 and F4 are reserved for the original sandbox launch. F1 shows forms, unlocks, resolved rules, resources, cooldowns and rejected changes.

| Character | Capabilities |
| --- | --- |
| Dockhand | Fixed-form melee and crate carrying. |
| Swift | Fast movement, wall jump, an air jump and a charged dash budget. |
| Relay | Burst dash, melee, finite ammunition and a flux-costed charged shot. |
| Relay → Bulwark | Larger armored body, high strength, heavier melee and a slam. The form absorbs one eligible hit and reverts. |
| Relay → Kite | Flight, pull grapple and charged fire. Unlock Kite and its winch at separate markers in the Concourse. Kite expires and can revert on flight depletion. |
| Relay → Newt | Compact body, swimming and wall/ceiling crawl. Newt expires after five seconds of active simulation. |

The Concourse floor door links to the Foundry for every character. Jump over the Newt test roof to continue on the floor route. Kite can reach the upper gantry door with flight and grapple. The Foundry return door is near its arrival. The Foundry rebuilds its local layout on reentry. Identity, unlock provenance, flux and combat resources follow the run. Costs are charged at activation. Apart from an explicitly authored refill, a change clears transient inputs and keeps absolute HP and the dormant finite ammo pool.

### Character lab playtests

1. Select each character and check portrait, collider and movement. Hold the controller modifier before pressing either direction, then check that releasing the chord does not move the character or trigger combat. Rebind the shortcuts in `character-input.json` if needed.
2. As Relay, attempt Bulwark under the marked armor roof and compare flux and body in F1. Try again in open ground, midair, while holding the relay crate and immediately after throwing. After throw separation, verify there is still exactly one crate and the form change can proceed when clear.
3. Switch to Newt outside the narrow return tunnel, move under the roof, and wait for timeout. Walk out to complete the safe return. Swim in the coolant and try attaching to a static wall with Traversal. Compare ordinary jumping over the roof with the compact route below it.
4. Try Kite before collecting the two overlapping license markers. Collect them, transform in the open, aim Up and tap Grapple near the canopy anchor. Hold Traversal plus a direction to fly. Exhaust flux in open air and check ordinary gravity resumes. Test both Foundry entrances and return with an active form.
5. In the Foundry, fire a charged shot, try another before cooldown ends, absorb a hit as Bulwark and walk off the pit after activating the checkpoint. Compare HP, ammo and flux before and after changes and a room round trip. Ride the shuttle, walk both directions across the slopes, and drop through the deck at a tile seam.
6. Pause or change focus during a charged shot, transformation startup and timed form. Check that released controls do not purchase an action when play resumes. Confirm F2 resets the roster, unlocks, resources and placements.

## Manual playtests

### Connected Tiled route

1. Walk from the Introduction to the Gallery. Return via the west door using E and verify the east arrival without an immediate bounce. Repeat using the far-right course-clear door. Try leaving the Gallery while carrying the jar and check F1 for the refusal.
2. Select Hybrid, spend ammunition and take damage. Walk back to the Introduction, then return to the Gallery. Check remaining ammo, health and score. Defeat the training target twice with a travel round trip between kills. Check that its score is awarded once.
3. Lift the travel crate near the pump door with L. Use E at the door, then use L to throw it while moving after arrival. Recover it, try the transfer return and then the inspection door that leaves the crate behind. Try the jar at the transfer door and check that it stays held when the door rejects it.
4. Walk through the Pump Annex's forced scroll and higher-priority fixed zone. Pause mid-scroll, compare the viewport on F1, then resume and continue until the base zoom returns. Defeat the guard, return to the Gallery and come back to check permanence. Push the inspection crate away from its start and check that it resets on reentry.
5. Repeat the doors with a physical controller, including right-face Context while carrying at the transfer door. Try F3 away and back, and F2 from a named arrival. Verify connected scenes and legacy labs continue to work.

### Tiled collision and authoring

1. Cycle through the eight legacy courses and both maps with F3. In the introduction, run both directions over the ramps, land on the one-way deck, and drop through with Down + Jump. Toggle F1 and verify the hidden collision layer still supplies support.
2. Enter the gallery, compare the eight asymmetric tiles, and walk behind the near gantry. Follow the staircase upward with the camera tracking and the skyline scrolling at a different rate. Inspect a sample tile with the mouse and F1. Change zoom in debug and resize the window or toggle F11 to exercise letterboxing.
3. Press L near the jar, carry it toward the target, and press L again to throw. Touch the checkpoint and confirm its ID in F1. Put the crate on the plate and watch the first gate open. After the plate gate, press E inside the toggle to open the next gate. Jump into the underside of the reward cache and collect the drop.
4. Ride the diagonal shuttle, then use River to climb the ladder and swim through the pool. Aim at the moving anchor from the side or above using Grappler. Walk into and out of the inversion volume with Gravity, and reach the far-right goal. Try the lower route with Precise.
5. In a working copy, edit and save a visual tile in Tiled, rebuild or update the deployed content, and restart. Offset a visual layer and confirm collision stays in place. Move the hidden collision layer as a separate edit and confirm F1 shows the new geometry. Replace an atlas with a same-size PNG and verify the new art after restart. Restore the fixture afterward.

### Legacy courses

1. Start in the runway. Compare walking, running, stopping and air steering with F4. Change a value in F1 and confirm the source changes to session, then restore it.
2. Tap and hold Jump in open space. Jump under the low ceiling. At the first gap, compare a jump shortly after leaving the lip with one after the coyote window. Press Jump just before a landing to check buffering. Miss the gap to exercise pit reset.
3. Walk and run over both ramps repeatedly in either direction. Watch the grounded state and support normal at ramp joins. Jump up through the marked one-way deck, land on it, then hold Down and press Jump.
4. Climb the staggered shaft ledges to the narrow landing and summit. Check camera tracking and clamping. Use F3 to start on the practice deck. Its HUD is hidden and its zoom, gravity and buffer overrides are visible in F1.
5. Resize to wide and tall windows, toggle F11 twice, and inspect letterboxing and crisp edges. Pause while holding movement or jump, resume while still holding, and release/repress to resume movement. Repeat with a physical controller and verify stick deadzone, triggers, buttons and Start.
6. Use F3 twice from the starting course to enter HP combat. Try Primary facing both ways and while airborne. Approach the first walker from above with Precise or Hybrid, then approach from the side. The turret cannot be stomped. Watch enemy startup indicators and hit flashes.
7. Switch to Momentum or Hybrid. Tap and hold Secondary, release at full charge, then shoot vertically and diagonally. Shoot from the left of the thin wall and verify the turret is protected. With Hybrid, check that a normal shot costs one round and a charged shot costs two.
8. Touch the first checkpoint and fall in the pit. In arcade combat, verify each death removes one life and F2 resets after game over. Defeat the timed walker, then pause and check its F1 countdown. Defeat the camera walker, scroll its authored spawn beyond the viewport margin and return. Defeat the permanent pursuer, die, and cycle scenes with F3. It should stay defeated until F2.
9. Reach the arena and attack while the core glows. Check that the boss changes attack and movement below half HP, then defeat it and walk into the open goal.

10. Use F3 four times from the starting course to open the environment course. Ride the shuttle across the pit with no input. Compare the enemy rider and your support ID in F1. Interact at the lift switch, board the moving one-way deck and use Down + Jump. Jump through the diagonal deck from below.
11. Walk against the conveyor, then run and release movement on the ice. Jump into the wind strip. Ride the spring to the crumble ledges, wait for the warning and drop, and retry after regeneration. Move out from under a ledge if it is waiting for clearance.
12. Jump into the underside of the reward block and collect its drop. Use J with Precise or I with Momentum, or use Hybrid for both, on the breakable wall. Stay clear during regeneration and compare shots when the moving shutter is raised and lowered. Pick up the amber key and interact at the door. Walk over the latch plate to open the next gate. Step off the trap plate and check that its signal releases while the trap cycles.
13. Pause during a trap warning, then cycle F3 and return. Check that clocks, switches, keys and platform position persist. Dodge the periodic trap, run-jump over spikes and lava, and cross while the crusher is raised. Die after a checkpoint and confirm the permanent guard and collected reward stay gone. F2 should restore the authored course. Reach the marked finish for the clear indicator.

14. Press F3 five times from the starting course. Jump onto the sprout and press L. Walk it to the low ceiling and confirm the overhead collider stops. Press Down + L to drop it. Hold Up + L while carrying to throw upward. Add Left or Right to aim diagonally, including Down + Left/Right for a downward throw.
15. Push the heavy crate, then face it and press and hold L while backing away. F4 to Momentum and check that grabbing and pushing are disabled. Try again with Precise or Hybrid. At the ledge, jump with the light crate and drop it above the base crate, then jump up the stack.
16. Push or drop a crate onto the marked plate. Walk through the gate, then move the crate off the plate while someone or something is in the doorway. Check that the gate waits for clearance. Ride the shuttle while holding a crate and compare displacement on the conveyor with and without a crate. Use F1 to inspect supports and signals.
17. Throw the jar at the walker and the stone at the thin wall. Try bare horizontal and downward-diagonal aims. Compare the jar breaking, barrel bouncing and stone settling. Repeat horizontal and diagonal throws while walking, running, jumping and falling, and reverse direction on the throw press. Verify that the release clears the carrier in open space and stops against an adjacent wall or ceiling. Lift the live courier and throw it at the guard. Check that only the defeated lifetime disappears and that a living courier gets up again.
18. Land on the crawling creature and airborne ally, then walk, jump or use Down + Jump to leave. Approach the plain walker from the side and stomp it from above with Precise. Push a crate into the last pit and return to its authored position after the recovery delay.
19. Pause while holding an object, then cycle F3 away and back. Check ownership, profile, position and F1 timers. Switch profiles in open space to release safely. Repeat near an obstruction to check rejection when the new collider cannot fit. Rebind Grab and Context in `content/input.json`, and confirm a controller right-face press performs a grab or an interaction once. F2 starts a fresh run and restores props and placements.

20. Try Agile and Traversal Lab at the first two gaps. Compare a held jump with two edges, dash into the thin barrier, and attempt a second dash before cooldown ends. Slide beneath the low roof and release Down midway. Confirm that standing and a profile change wait for clearance.
21. Hold toward each side of the shaft, wall jump and steer against the lock. Mantle the open ledge. Try the covered ledge, then hang again and drop or jump out. At the one-way climb deck, test entry from both ends and Down + Jump.
22. Try River in the pool and compare its current, surface breach, underwater attacks and carry behavior to Agile. Follow the stepping platforms without swim capability. Charge a short and full leap, then pause mid-charge and release before resuming. Slam the orange brick and the nearby target.
23. Compare Aerial's glide with hands-off hover and directional flight. Exhaust both budgets, land, and try again. Cycle out and back during the maneuver. In the carry lab, throw horizontally and diagonally at different points in a jump, ride the moving deck, and take damage mid-dash. Verify checkpoint respawn uses standing stance and F2 restarts the course.

24. In the exotic lab, try each grapple profile from standing, running and falling. Start with the blocked decoy, pull to the ledge and swing across the pit. Reel both ways and release over the gap. Shoot while attached. Use the switch to compare an open and closed rope path, then follow the moving anchor while watching its displacement in F1.
25. Flip from rest beneath the static roof and from a jump. Tap and hold Jump from inverted support. Jump down onto a world-facing one-way top and fly up through a slope underside. Ride beneath the moving ceiling and walk out of the return zone. Try flipping while carrying a crate and confirm it stays held.
26. Crawl up the lab shaft, turn left across the ceiling and down the other wall. Jump outward, test a premature reattach, and try releasing at an exposed edge. Take damage during an exotic move. Verify the checkpoint clears the attachment and restores default orientation.
27. Pause and resume while holding Grapple, then cycle out and back with F3 while attached. Verify neither action creates another edge. Run the older physical and conventional traversal stations, including a moving/airborne throw. Repeat the lab with a physical controller, including using the D-pad while clicking a stick and testing diagonal aim.

## Power-up and weapon lab

Launch with `--loadout`. Press V or Back + D-pad Left to confirm Switchback on the character selector. Dockhand is a movement-only option for the corridor. The desktop controls come from `content/loadout-input.json`.

| Action | Keyboard | Controller |
| --- | --- | --- |
| Move and aim | WASD or arrows | Left stick or D-pad |
| Jump / run | K or Space / Shift | Bottom face / right trigger |
| Melee / ranged / special | J / I / U | Left face / top face / left trigger |
| Previous / next weapon | Z / X | Back + D-pad Up / Down |
| Select form / transform | B / V | Back + D-pad Right / Left |
| Dash / directional flight / grapple | O / Q / R | Right bumper / left bumper / left-stick click |
| Interact / grab or throw | E / L | Right face, context-sensitive |
| Pause / debug / fresh run | Tab / F1 / F2 | Start for pause |

- Pick up Surge to run faster and temporarily unlock Dash. Use the floor door or reach the gantry with the Flyer. Wheels fit under the low ceiling. Try returning to Walker under it and check that the transition waits for clearance or is refused as appropriate.
- Cycle Arc Driver and Reactor Repeater as Walker. Hold I to charge the repeater and switch before releasing. Check that the charge cancels and neither pool pays. Complete another charge to spend two cells and the authored flux cost.
- Defeat the guard to acquire Ion Lance. Compare its piercing shots against bolt resistance. Try Wheels with its shared cell reserve and Flyer with the fixed Wing Lance. Re-enter the foundry and verify there is one guard claim and that reserves remain spent.
- Head-hit the boots block and compare jumps. Pickup Laminate in the corridor, then compare resistance and cell capacity in Walker and Wheels. Use the Dash license near the checkpoint to unlock Dash for the run.
- Take a hit during and after the timed shield. Enter Armored Tier, collect Powered Tier while standing clear, and take hits to step back through Armored Tier to Walker. Tab, focus loss, and combat hit-stop pause loadout clocks. Use F1 for ownership, compatibility, pool costs, effects, and claims. F2 starts a new run.
- Open the two `power-*.tmj` maps in the Tiled project. Move a typed marker, keep its stable ID, save, and run the loadout validator. Repeat the basic transformation, combat, and prop-interaction smoke checks in the original `--characters` lab.

Equipment auto-equips on acquisition and uses one item per slot. Enemy loot is a fixed pickup. The loadout is scoped to the current run. The automated harness covers simulation and content loading. Windows rendering, physical-controller chords, and interactive Tiled editing require manual playtesting.

## Milestone limits

The sandbox uses static and dynamic axis-aligned colliders plus center-foot, walkable 45° slope surfaces. Slopes have no blocking sides or undersides. Butt them against matching floor edges for continuous support. Physical interactions use one carried entity per player, arcade AABBs, and vertical stacks without side-by-side chain pushes. Barrels use linear rolling and friction. General inventory, general triangle collision, cross-scene checkpoint return, living enemy transfer, conditional enemy renewal and disk saves remain future work. Combat runs in the active scene regardless of camera visibility. Projectile terrain collision uses solids only. Projectiles pass through one-way ledges and slope surfaces. The combat and environment goals are local course-clear indicators. Crushers stop and retry when blocked. See the content reference for drop-through clearance, reset rules and hazard timing. Wall, ledge and crawl maneuvers use eligible static solid rectangles. Crawl turns at connected inside corners. Grapple uses authored points and one straight rope. Inverted gravity supports ordinary motion and jumping, with conventional specials and physical attachment disabled until normal gravity returns. Water regions are rectangular and use rectangular overlap. Legacy traversal uses its original local tick budgets. The character lab can add run-owned pool costs, cooldowns, charges and unlocks on selected actions. Controller input uses raylib's first mapped controller. There is no in-game device picker or rebinding menu. Input sampled by the device backend can miss a controller tap that occurs entirely between polls.

Design documents include [GAME_BRIEF.md](GAME_BRIEF.md), [ARCHITECTURE.md](ARCHITECTURE.md), [RULES_DESIGN.md](RULES_DESIGN.md), [ROADMAP.md](ROADMAP.md), [MILESTONE_01.md](MILESTONE_01.md) [MILESTONE_02.md](MILESTONE_02.md), and [MILESTONE_03A.md](MILESTONE_03A.md), [MILESTONE_03B.md](MILESTONE_03B.md), [MILESTONE_03C1.md](MILESTONE_03C1.md), and [MILESTONE_03C2.md](MILESTONE_03C2.md).

## Vehicle Yard and Range Bay

Launch with `--vehicles` and confirm a pilot with B or Back + D-pad Left. C or Back + Right Face boards and dismounts. Hold Back first to consume the Right Face Context binding. E or a fresh Right Face press interacts with doors while seated. A/D or the left stick steer, Shift or Right Trigger accelerates, and Down brakes the Copper Cart. Space/K or Bottom Face jumps on the Hopper. In the Gull Skiff, jump first, then hold Q or Left Bumper and aim with movement to fly. Landing replenishes its lab fuel. I or Top Face fires the Violet Range Rig. F1 shows the controller, obstacle refusals, seat and support. Tab/Start pauses. F2 starts a fresh run. F3 keeps its existing debug-scene behavior and is unavailable in the roster-driven lab.

Suggested smoke route:

1. Board the patrolling Hopper. Jump and dismount, walk beside it, and reboard. Try boarding while carrying the crate, then put it down and retry. Try switching a form with B while seated.
2. Drive the cart through the low canopy and over the ramp. Try C under the roof, then try again in open space. Test coasting, braking and reversing. Try E at the walk-only exit while seated. Take the transfer door and use the left exit in the Range Bay to return with the same cart.
3. Fly until the Skiff consumes its fuel. Land and take off again. Use C in clear air and reboard after both land. Cross the one-way deck from below.
4. Drive the Rig onto the plate. Traverse the shuttle and use Down + Jump on its one-way top. Walk or jump around obstacles when on foot. Fire at the sentry and drive into the spikes to test armor, ejection and eventual renewal. Activate the checkpoint. Leave through the east door while mounted and return for the parked vehicle.
5. Repeat boarding with a controller, test right face alone immediately after releasing the chord, pause and refocus while holding it, and check the camera and rider at both zoom extremes.
6. Smoke-test the earlier launch paths. Cycle the original courses with F3 and test the physical lab's grab/throw and passive ride, the original Tiled exits with a carried crate, the character lab's unlock and travel route, and the loadout lab's pickups, weapon selection, and triple-changer forms.

Vehicle rooms currently use the combat tick even for movement-only vehicles. Behavior and armor are arcade abstractions. The rider is drawn within the composite vehicle silhouette. Vehicle and pilot contact geometry follows the ordinary actor overlap rules. Airborne dismount uses a lateral clearance sweep. Vehicle state is in memory for the run. No party control, multiple seats, suspension simulation or disk saves.


## Expedition and Reserve Labs

`--party` starts Switchback with Rivet, a heavy melee specialist, and Beacon, a fixed escort. Switchback and Rivet can exchange control at their current locations. Beacon follows orders and can hold a plate. `--party-reserve` starts Switchback with Rivet in reserve. A reserve switch takes place at the current feet position and requires room for the incoming collider.

| Action | Keyboard | Controller |
| --- | --- | --- |
| Next member | M | Back + right shoulder |
| Previous member | N | Back + left shoulder |
| Cycle orders | H | Back + top face |
| Exit or retry checkpoint recovery | E | Right face (Context) |
| Board or dismount | C | Back + right face |
| Diagnostics / fresh run | F1 / F2 | Keyboard |

Orders cycle through Follow, Hold, Engage and Passive. Follow closes the gap and attacks within the authored range when aggressive. Engage can pursue a nearby target inside the leader leash before attacking. Passive follows with attacks suppressed. Hold stays put until an explicit order or a follow exit moves the party. Beacon's build disables aggression. Controls are remappable in `content/party-input.json`.

- In the Reserve Lab, take damage or spend ammo as Switchback, switch to Rivet and back, then try Rivet's larger collider under the low canopy. Jump across the top or use Switchback to walk underneath. Rivet can jump the low step in the Range and take the floor route. Switchback's Flyer can lift to the upper deck.
- In the Expedition Lab, switch to Rivet and watch the camera move to his existing body. Hold companions on the Range plate and cross the gate, or jump over the gate. Try Passive by the targets. Follow and Engage let Rivet use his melee move against enemies in range. Walk the group past the low step and one-way decks and check the F1 navigation status if a companion waits.
- Try all three doors in the Hub. The solo-only door rejects live allies. The park door leaves them in the Hub, where they regroup on return if their position clears the entry. The follow door moves the whole group to safe formation spots. The Corridor is movement-only and keeps accompanying combat members dormant until a follow exit reaches a combat room.
- Bring the party to the Range damage strip, then activate the checkpoint at the near end. Use Interact at an already active checkpoint to retry recovery. Losing the controller spends one shared life. If an eligible member can take over, play continues with their HP and gear. An escort defeat does not spend a life.
- Board the Hub cart or lift the crate and try a member switch. Put the crate down or dismount to resume switching. Party exits with live followers require the pilot to leave vehicles and attachments behind before attempting travel.
- Repeat the legacy, character, power-up and vehicle walkthroughs when checking keyboard/controller mappings, HUD overlap, and old content. Open `content/tiled/k-plat.tiled-project` in Tiled to edit the Companion points or Exit policies and re-run content validation.

Companions use bounded ground probes and simple jumps. They can wait at a barrier, a wide gap, or a platform outside their jump envelope. There is no autonomous teleport or companion use of vehicles, ropes, gravity flips, player pickups, or arbitrary world interactions. Party state is run-local. Recruitment quests, shops and disk saves are outside this milestone.

## World Lab

Run with `--world` to start at Lantern Station with Switchback, Rivet and Beacon. The lab uses the Expedition party roster and loadouts. Rivet can take control, Beacon follows orders, and accompanying combat bodies go dormant in movement-only rooms. This lab uses ordinary controlled respawn with a shared finite life pool so the Boiler game-over route can be exercised. The Expedition and Reserve Labs keep their own defeat policies.

Lantern Station has three boards. The Coast map uses directional links between authored nodes and regions. The Order Board uses an ordered list. The Arena Grid gives direct access to available trials and bosses. In play, the station also has ordinary room doors, an alternate walk to the vault, and a portal that opens after discovering the Hidden Reef.

| Action | Keyboard and mouse | Controller |
| --- | --- | --- |
| Use door, board, hatch or portal | E | Right face (Context) |
| Navigate selector | WASD or arrows | D-pad or left stick |
| Confirm / continue | Space, K or E. Click to select, click the selected node to confirm | Bottom face |
| Back | J or Tab | Left face or Start |
| Retry current stage | F5 | Back + bottom face |
| Diagnostics / fresh game | F1 / F2 | Keyboard |

The selector and results screens freeze play, including party timers. Back closes the selector or returns to the previous map after a region crossing. F1 shows the world, node, stage, room and entry, attempts and visits, progression claims, score baseline and active ticks. F3 and F4 remain lab controls outside active world progression.

### World Lab playtests

1. Open the Coast map beside the starting position. Move right to Breakwater. The Boiler branch is visible but locked, and the Hidden Reef branch is concealed. Start Breakwater.
2. Run right, jump the gap and use the door at the far end to reach the tower. For the secret exit, climb the three one-way deck levels from left to right starting at the first low deck near the centre. Stand on the highest deck under the **Lookout hatch** sign and press Interact. Continue from the secret result. Move down from Breakwater to enter the Outer Shoal map, then confirm **Hidden Reef**. Cross the decks and activate the eastern signal. Retry the Reef to compare its new attempt with the retained rooms in Breakwater.
3. Return to Breakwater and take the ground route through the tower to the far-right **Coast relay**. Interact and continue from results. Move right or up toward Boiler Arena. Defeat the warden during its open phase, cross the floor goal and activate the reward terminal as Switchback. On returning to the station, walk right to the powered shortcut and return from the vault. Before acquiring Ion, use the service walk to reach the same vault and collect a survey flag along the way.
4. Use the **Order Board** east of the crate. The second stage remains locked until you cross the Runway Trial goal and activate its terminal. Replay the trial and check the result time and score delta. The separate **Arena Grid** east of the practice target lets you pick the trial or a previously unlocked boiler fight.
5. Take the party from the station through a movement stage and back into combat. Check that member ownership and gear survive. Board the cart or lift the crate and try F5 before dismounting or putting it down. Compare the unchanged attempt count with a successful retry. In Boiler Arena, fall beyond the right edge to spend the shared lives, then use the failure results to return to the selector or F5 to apply the arena's explicit refill.
6. Open `content/tiled/k-plat.tiled-project` in Tiled, inspect the tower's normal and secret markers, and check the station's `condition` property. Validate edited content with `--world --validate-content`. Check that held confirm does not launch the next stage while leaving results, and test the controls with a physical gamepad.

World progress lasts for the current process and resets with F2. The world model supports finite authored rooms, stage records, small boolean/counter conditions and explicit grants. Disk saves, RPG inventory and XP, recruitment, narrative scripting and procedural generation are outside 6A.

## Copperline RPG Lab

Launch with `--rpg`. Copperline Station connects to the movement-only Survey Path, Training Field and Copperline Vault. The sheet and HUD are specific to games that enable RPG progression. The default sandbox and all six previous lab launches keep their original controls and gameplay.

| Action | Keyboard | Controller 1 |
| --- | --- | --- |
| Open or close the character sheet | P | Back + left face button |
| Change the sheet's target member | A/D or Left/Right | Left stick or D-pad left/right |
| Navigate sheet rows | W/S or Up/Down | Left stick or D-pad up/down |
| Allocate, learn, use, equip or transfer selected row | K or Space | Bottom face button |
| Close the sheet | P or Tab | Back + left face button or Start |
| Interact with markers and doors | E | Right face button, when available |
| Switch the controlled member in play | M/N | Back + right/left bumper |
| Retry the current stage | F5 | Back + bottom face button |
| Diagnostics / fresh run | F1 / F2 | Unbound |

1. Walk east through Station. Collect the salves, Copper Treads, surge tonic and flux vial. The fifth distinct stack, ore, stays on the ground while the four-slot pouch is full. Open the sheet, equip the treads and compare movement with them unequipped. Consume the tonic and repeat while the surge is active and after transforming. The tonic frees one slot for the seal.
2. Interact at the Survey Path door and then at the calibration beacon. It awards 25 XP and 5 brass in a movement-only room. Both level thresholds are crossed, Grit rises automatically and the sheet shows the new points. Spend an attribute point on Drive and a skill point on Ion Handling, then spend an ability point on Ion Training. Cycle your weapons with Z/X or Back + D-pad up/down. Check that the HP maximum rose without filling the new HP. Use a salve in combat and try it again at full health.
3. Take the east door to the Training Field. A Drive rank lets an ordinary grounded slash defeat the sentry in one hit. The sentry awards XP and brass and drops copper ore. Compare the station shortcut before and after Ion Training. The west door through Survey Path remains open.
4. Spend 3 brass at Rivet's station to recruit a playable reserve, or spend it at Beacon's station to recruit an active companion. Station supports two recruited members total, including Switchback. Try the other marker with enough brass after filling the party. With Rivet recruited, change the sheet target, transfer the treads and switch control in play. Compare individual levels and equipment with the shared inventory and brass.
5. Enter the Vault using the station lift or the Training Field bypass. Attack the Warden during its open phase. Its defeat divides XP among recruited members. At the seal marker, check that there is room for the completion token, leave and re-enter the marker if it previously refused the reward, then interact to receive XP, brass and the seal and return to Station. Retry the Vault and revisit the Warden's placement and outcome. Check the one-shot rewards and F2's fresh run.
6. Open and close the sheet while holding Jump or an attack. Check world clocks with F1 and test focus loss, native keyboard navigation and controller chords. Open `content/tiled/k-plat.tiled-project`, move a supply marker in `rpg-hub.tmj`, rebuild and validate the RPG manifest. See [TILED_REFERENCE.md](TILED_REFERENCE.md).

The sheet uses keyboard/controller navigation. HP consumables require a living combat body. Reserve members can spend points and use compatible non-HP payloads. Active join needs a safe grounded position. Dismissal, respec, discard, revival items, shops and quests are outside the playable lab. For disk persistence, start the same adventure through `--game rpg` and follow the [save walkthrough](SAVE_REFERENCE.md#manual-walkthrough).

## Copperline Errand (7C.1)

Launch with `--game copperline-errand` and choose New Game. The errand uses the existing Copperline station, survey annex, portraits and supplies. The original Dialogue and RPG labs remain available.

| Action | Keyboard | Controller |
| --- | --- | --- |
| Talk, use a door or save post | E | Right face |
| Open or close the journal | O | Back + left stick click |
| Select in dialogue, journal or shop | Up/Down or W/S | D-pad or left stick |
| Confirm | K, Space or E | Bottom face or right face in dialogue |
| Change shop quantity | Left/Right or A/D | D-pad or left stick |
| Toggle Buy/Sell | I | Top face |
| Leave dialogue, shop or journal | L or Tab | Right face or Start |
| Open the launcher | Esc | Back + Start |
| Start fresh in memory | F2 | Keyboard only |

1. At the starting platform walk a few steps right to Mara. Try buying a Green Salve with an empty wallet. Check the denial and the unchanged stock. Close the shop, take the one-time field allotment for copper ore and 5 Brass, and accept the Wind survey. Confirm through the final dialogue page.
2. Open the journal and check both objectives. The ore counts immediately. In the shop, select Green Salve and try quantity two, which costs 6 Brass. Buy one for 3 Brass. To test selling, sell ore for 2 Brass, check that the live ore objective clears, then collect another ore near the east end of the station supply line. After buying the second salve, verify it stays sold out.
3. Walk east to the survey door, just before the lift, and interact. In the annex walk right into the wind sensor and confirm the reading. Open the journal to check the latched objective. Return through the west door, bring at least one ore to Mara, and submit the reading. Check that one ore is spent, 8 Brass and 25 XP are awarded once, and the follow-up option appears.
4. Close the modal and save at the blue Station Post just east of Mara. Relaunch and load that slot. Check the completed journal, follow-up dialogue, wallet, inventory and remaining shop stock. To test gear purchase, avoid the station's free Copper Treads pickup before buying the counter's single pair after completion. Try F2 and reload the original slot.
5. On a physical controller, test the journal chord and hold confirm or movement while closing each modal. For a capacity denial, collect four different items before attempting to buy a fifth distinct item. Try a fresh stage retry in the vault, then return to the counter and confirm stock persists.

The journal is optional and shows the selected entry and checked objectives. Quests are one-time, with simultaneous objectives. Trading uses the controlled member's pouch or the shared pouch as authored. Equipment and key item sales are unavailable. Shops open through dialogue and close to play. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md#quests-and-shops-7c1), [DIALOGUE_REFERENCE.md](DIALOGUE_REFERENCE.md#quest-and-shop-actions) and [SAVE_REFERENCE.md](SAVE_REFERENCE.md#quest-and-shop-state).

## Scripted events and cutscenes

Launch Copperline Errand with a scratch save directory.

```text
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --game copperline-errand --save-root ./scratch-saves
```

1. Start a fresh run with an empty wallet. Walk east past the Station Post to the signal board and press **E** or the gamepad's right face button. Confirm **Run the signal test** with **Space/K**, **E** or the bottom face button. You can also start directly at the signal test panel past Rivet.
2. Watch the pan and confirm Mara's briefing. The empty wallet takes the free-calibration branch, then awards 2 Brass and clears the signal. Test **Tab/Start** or Back during a cancellable event. Hold Jump or attack before a handoff, and switch window focus during the pan. Confirm that the event waits and held actions do not fire on return.
3. Save at the Station Post and load the slot. Read the signal board again and replay at the test panel. The board shows the clearance and lets you file the Signal Report. The wallet stays at 2 Brass. Open **F1** to inspect the sequence, camera and claim state. **F2** clears the run, including event state.
4. Walk east toward the annex dispatch panel. Interact before and after clearing the signal to see checked travel fail and succeed. The original survey door still follows its quest conditions.
5. Take the Warden lift at the east end of the station. In the vault, walk east past the Vault Post and interact at the preview panel. Confirm the intercom message, defeat the existing Warden and use the seal exit. Signal clearance adds a short arrival caption on the return to the station. Loading the return autosave does not replay that caption.

The event clock pauses for conversation, focus loss and the launcher. Finite sequences cannot be skipped. The vault preview reveals the existing encounter without spawning a second boss. See the [event authoring reference](EVENT_REFERENCE.md) for trigger arbitration, authored limits and durable history.

Milestone 7C.2 verification on .NET SDK 10.0.404 passed the solution build with zero warnings, all 191 headless simulation checks, `--validate-all` for 13 discovered games and all eight legacy manifest validators. The Windows desktop, physical controller and Tiled editor playtests remain manual checks.
