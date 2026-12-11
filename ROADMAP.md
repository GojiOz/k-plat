# Milestones

Each commission has acceptance tests and a standalone specification. Implement in order, one new branch from main per commission; owner tests, merges and tags. Scope may be split when appropriate. No speculative implementations beyond enabling contracts.

1. **Movement and physics sandbox**: native project, fixed step, 1920x1080, original 128 px player, 64 px tiles, movement feel, robust solids/one-way platforms and initial slopes, camera, multiple test character profiles, general game rules/scene patches, live tuning, test course/debug. Code-built definitions.
2. **Combat and enemies**: contact, melee/ranged/charge/stomp, AI, death/health/lives/checkpoint baseline, damage/respawn defaults and explicit exceptions, permanent defeat, boss baseline.
3. **Environment and advanced traversal** (separately commissioned and tested parts):
   - **3A Dynamic environments**: moving platforms/elevators, conveyors/ice/wind, springs, crumble/reward/destructible blocks, switches/plates/keys/gates, hazards and crushers.
   - **3B Physical interactions**: push/pull, carry/lift/throw objects and enemies, riding eligible creatures, thrown attacks, object collision and reset policies.
   - **3C.1 Advanced conventional locomotion**: ladders/ropes/vines, swimming/currents, wall slide/jump, dash/slide/crouch, ledge grab/mantle, multiple jumps, charge jump/slam, glide/hover/flight.
   - **3C.2 Exotic traversal**: grappling/swinging, gravity reversal, wall/ceiling crawling and interactions with existing support/collision.
4. **Tiled and scene management** (two separately commissioned parts):
   - **4A Tiled import and level authoring**: source-neutral finite orthogonal JSON maps, tile/image layers, parallax, collision and gameplay object placements for existing systems, named marker metadata, editable test maps and authoring guide.
   - **4B Named scene travel and management**: entry/exit transitions, camera zones, connected scenes, player/held-entity transfer policy, cache and reset semantics, scene-re-entry renewal, transition validation.
5. **Characters, abilities and power-ups** (separately commissioned parts):
   - **5A Characters and forms**: playable identity, selection, transformations, ability resources/costs/cooldowns/charges and unlocks.
   - **5B Power-ups and weapons**: temporary/permanent/damage-lost power-ups, switchable weapons, equipment and reusable modifiers.
   - **5C.1 Mounts and vehicles**: independent controllable entities, boarding/dismount, pilot/vehicle resources and combat, transfer and recovery.
   - **5C.2 Companions and party**: AI allies, party identity/state, playable character switching and companion/party travel.
6. **World structure and progression** (separately commissioned parts):
   - **6A World structure**: stage selection, branching node/world maps, secret outcomes, completion records, ability gates, stage lifecycle and in-memory progression.
   - **6B Optional RPG progression**: inventory, stats, XP/levels, learnable abilities, equipment management and character recruitment.
7. **Narrative and persistence** (separately commissioned parts):
   - **7A.1 Game discovery and slots**: independent game selection, versioned save-slot infrastructure and static movement proof of concept (original 7A).
   - **7A.2 Save-point persistence**: authored save points and autosaves, durable adventure state and safe named-anchor reconstruction; supersedes arbitrary-position persistence.
   - **7B NPCs and dialogue**: portraits, conditional conversations, choices and persistent dialogue state.
   - **7C.1 Quests and shops**: quest state, objectives, journal, checked economic transactions and persistence.
   - **7C.2 Scripted events**: typed event sequences, cutscenes, coordinated narrative/world changes and persistence.
8. **Procedural adventures (deferred by owner)**: authored segment assembly, compatible entrances/exits, capability-aware reachability, seeded generation and resolved-layout persistence. Not required for the initial framework; prioritize hand-crafted levels. May be recommissioned later.
9. **Development workbench (final initial milestone)**: isolated playtest, sprite/animation preview, browser, validation, reload, spawning, step/freeze, tuning and inspect effective rules/source.

All later specifications must retain optional subsystem design and actual content reference updates. See the individual milestones and content references for implemented scope.
