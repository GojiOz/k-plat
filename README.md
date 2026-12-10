# K-Plat

K-Plat is a native, single-player 2D platformer framework. Milestone 1 ships a playable movement and physics sandbox with a labeled course and a practice variant. Both use original placeholder art and code-built geometry.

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

The executable test harness is dependency-free beyond .NET and returns a nonzero code on failure. It covers fixed ticks, input edges and suppression, jump timing and air control, thin solids at high speeds, slopes and seams including overhead clearance, one-way surfaces, camera and typed rules. `--validate-content` checks the manifest, movement/rules JSON and bindings without opening a window. Startup checks the PNG dimensions when creating textures.

## Controls

| Action | Keyboard | Controller 1 |
| --- | --- | --- |
| Move | A/D or Left/Right | Left stick or D-pad |
| Up / down | W/S or Up/Down | Left stick or D-pad |
| Jump | K or Space | Bottom face button |
| Run | Either Shift | Right trigger |
| Drop through a one-way platform | Down + Jump | Down + bottom face button |
| Pause / resume | Tab | Start |
| Debug / live tuning | F1 | Unbound |
| Reset to the current entry | F2 | Unbound |
| Cycle course / practice | F3 | Unbound |
| Cycle Precise / Momentum | F4 | Unbound |
| Borderless fullscreen | F11 | Unbound |

Up is available as a directional action. The current course uses Down for intentional platform drop-through. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) for rebinding.

With debug open, use Page Up / Page Down to select a setting, Minus / Equals to adjust it, and Backspace to restore authored values and zoom. Edits are session-only. F2 and pit respawns retain live settings. A scene change clears live movement and zoom edits. A profile change clears live movement edits and retains zoom. Scene/profile switches respawn at the selected scene entry with zero velocity. Pause and focus changes suppress held gameplay inputs until released.

To edit content installed next to an executable, restart that executable afterward. When editing repository content, rebuild before using `--no-build` so the changed JSON is copied. See [ASSET_MANIFEST.md](ASSET_MANIFEST.md) for art replacement.

## Manual playtests

1. Start in the runway. Compare walking, running, stopping and air steering with F4. Change a value in F1 and confirm the source changes to session, then restore it.
2. Tap and hold Jump in open space. Jump under the low ceiling. At the first gap, compare a jump shortly after leaving the lip with one after the coyote window. Press Jump just before a landing to check buffering. Miss the gap to exercise pit reset.
3. Walk and run over both ramps repeatedly in either direction. Watch the grounded state and support normal at ramp joins. Jump up through the marked one-way deck, land on it, then hold Down and press Jump.
4. Climb the staggered shaft ledges to the narrow landing and summit. Check camera tracking and clamping. Use F3 to start on the practice deck. Its HUD is hidden and its zoom, gravity and buffer overrides are visible in F1.
5. Resize to wide and tall windows, toggle F11 twice, and inspect letterboxing and crisp edges. Pause while holding movement or jump, resume while still holding, and release/repress to resume movement. Repeat with a physical controller and verify stick deadzone, triggers, buttons and Start.

## Milestone limits

The sandbox has static geometry and center-foot, walkable 45° slope surfaces. Slopes have no blocking sides or undersides. Butt them against matching floor edges for continuous support. General triangle collision, moving platforms, combat, game death rules, Tiled, saving and progression are future work. Controller input uses raylib's first mapped controller. There is no in-game device picker or rebinding menu. Input sampled by the device backend can miss a controller tap that occurs entirely between polls.

Design documents include [GAME_BRIEF.md](GAME_BRIEF.md), [ARCHITECTURE.md](ARCHITECTURE.md), [RULES_DESIGN.md](RULES_DESIGN.md), [ROADMAP.md](ROADMAP.md) and [MILESTONE_01.md](MILESTONE_01.md).
