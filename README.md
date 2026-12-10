# K-Plat

K-Plat is a native, single-player 2D platformer framework. Milestone 1 ships a playable movement and physics sandbox with a labeled course and a practice variant. Milestone 2 adds a shared combat course with numeric-HP and one-hit arcade rules. All courses use original placeholder art and code-built geometry.

## Build and run

Install a stable .NET 10 SDK, version 10.0.404 or later within .NET 10. The desktop app uses Raylib-cs 7.0.2. Windows 11 x64 is the primary playtest target. The same project runs on Linux x64 with X11, OpenGL and the usual raylib desktop libraries.

From the repository root:

```sh
dotnet restore KPlat.slnx
dotnet build KPlat.slnx --no-restore
dotnet run --project src/Sandbox/Sandbox.csproj --no-build
dotnet run --project tests/Simulation/Simulation.csproj --no-build
dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --validate-content
dotnet publish src/Sandbox/Sandbox.csproj -c Release -r win-x64 --self-contained false
```

The publish output is `src/Sandbox/bin/Release/net10.0/win-x64/publish/`. Run `Sandbox.exe` from the published files with the .NET 10 runtime installed. The app loads `content/game.json` beside the executable and resolves its references from that file. Keep the executable and its content directory together when copying a build.

The executable test harness is dependency-free beyond .NET and returns a nonzero code on failure. It covers fixed ticks, input edges and suppression, jump timing and air control, thin solids at high speeds, slopes and seams including overhead clearance, one-way surfaces, camera and typed rules, plus combat timing, charge and input cancellation, projectile collision order, stomp priority, damage, boss phases, checkpoints, lives and renewal. `--validate-content` checks the manifest, all scene/profile combinations, bindings, combat catalog and combat PNG headers without opening a window. The desktop decodes textures at startup.

## Controls

| Action | Keyboard | Controller 1 |
| --- | --- | --- |
| Move | A/D or Left/Right | Left stick or D-pad |
| Up / down | W/S or Up/Down | Left stick or D-pad |
| Jump | K or Space | Bottom face button |
| Run | Either Shift | Right trigger |
| Drop through a one-way platform | Down + Jump | Down + bottom face button |
| Primary melee | J | Left face button |
| Secondary fire / charge and release | I | Top face button |
| Special quick shot | U | Left trigger |
| Pause / resume | Tab | Start |
| Debug / live tuning | F1 | Unbound |
| Fresh sandbox run / reset to current entry | F2 | Unbound |
| Cycle course / practice / combat HP / combat arcade | F3 | Unbound |
| Cycle Precise / Momentum / Hybrid in combat | F4 | Unbound |
| Borderless fullscreen | F11 | Unbound |

In combat, Precise can melee and stomp, Momentum can shoot with unlimited ammo, and Hybrid can melee, stomp and shoot with finite ammo. Press Primary on the ground or in the air for different strikes. Press Primary during recovery to queue the follow-up on moves with a chain. Tap Secondary for a normal shot or hold it until full charge and release. Special fires a normal shot immediately. Hold Up or Down to shoot vertically and add Left or Right for diagonal aim. The movement and practice courses still use Down + Jump for intentional platform drop-through. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) for rebinding.

With debug open, use Page Up / Page Down to select a setting, Minus / Equals to adjust it, and Backspace to restore authored values and zoom. Edits are session-only. F2 and pit respawns retain live settings. A scene change clears live movement and zoom edits. A profile change clears live movement edits and retains zoom. In the movement scenes, switching scenes or profiles spawns the player at the selected entry. Combat scenes are cached independently for the current run, including player location, checkpoint, score, lives, pickups and defeated placements. F4 switches combat profiles at the current position when the new collider fits. F2 clears both combat scenes and starts the selected scene at its entry. Pause and focus changes suppress held gameplay inputs until released and cancel charging.

To edit content installed next to an executable, restart that executable afterward. When editing repository content, rebuild before using `--no-build` so the changed JSON is copied. See [ASSET_MANIFEST.md](ASSET_MANIFEST.md) for art replacement.

## Manual playtests

1. Start in the runway. Compare walking, running, stopping and air steering with F4. Change a value in F1 and confirm the source changes to session, then restore it.
2. Tap and hold Jump in open space. Jump under the low ceiling. At the first gap, compare a jump shortly after leaving the lip with one after the coyote window. Press Jump just before a landing to check buffering. Miss the gap to exercise pit reset.
3. Walk and run over both ramps repeatedly in either direction. Watch the grounded state and support normal at ramp joins. Jump up through the marked one-way deck, land on it, then hold Down and press Jump.
4. Climb the staggered shaft ledges to the narrow landing and summit. Check camera tracking and clamping. Use F3 to start on the practice deck. Its HUD is hidden and its zoom, gravity and buffer overrides are visible in F1.
5. Resize to wide and tall windows, toggle F11 twice, and inspect letterboxing and crisp edges. Pause while holding movement or jump, resume while still holding, and release/repress to resume movement. Repeat with a physical controller and verify stick deadzone, triggers, buttons and Start.
6. Use F3 twice from the starting course to enter HP combat. Try Primary facing both ways and while airborne. Approach the first walker from above with Precise or Hybrid, then approach from the side. The turret cannot be stomped. Watch enemy startup indicators and hit flashes.
7. Switch to Momentum or Hybrid. Tap and hold Secondary, release at full charge, then shoot vertically and diagonally. Shoot from the left of the thin wall and verify the turret is protected. With Hybrid, check that a normal shot costs one round and a charged shot costs two.
8. Touch the first checkpoint and fall in the pit. In arcade combat, verify each death removes one life and F2 resets after game over. Defeat the timed walker, then pause and check its F1 countdown. Defeat the camera walker, scroll its authored spawn beyond the viewport margin and return. Defeat the permanent pursuer, die, and cycle scenes with F3. It should stay defeated until F2.
9. Reach the arena and attack while the core glows. Check that the boss changes attack and movement below half HP, then defeat it and walk into the open goal.

## Milestone limits

The sandbox has static geometry and center-foot, walkable 45° slope surfaces. Slopes have no blocking sides or undersides. Butt them against matching floor edges for continuous support. General triangle collision, moving platforms, scene-re-entry and conditional renewal, Tiled, disk saves and broader progression are future work. Combat runs in the active scene regardless of camera visibility. Projectile terrain collision uses solids only. Projectiles pass through one-way ledges and slope surfaces. The combat goal is a local course-clear indicator. Controller input uses raylib's first mapped controller. There is no in-game device picker or rebinding menu. Input sampled by the device backend can miss a controller tap that occurs entirely between polls.

Design documents include [GAME_BRIEF.md](GAME_BRIEF.md), [ARCHITECTURE.md](ARCHITECTURE.md), [RULES_DESIGN.md](RULES_DESIGN.md), [ROADMAP.md](ROADMAP.md), [MILESTONE_01.md](MILESTONE_01.md) and [MILESTONE_02.md](MILESTONE_02.md).
