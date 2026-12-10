# Milestones

Each commission has acceptance tests and a standalone specification. Implement in order, one new branch from main per commission; owner tests, merges and tags. Scope may be split when appropriate. No speculative implementations beyond enabling contracts.

1. **Movement and physics sandbox**: native project, fixed step, 1920x1080, original 128 px player, 64 px tiles, movement feel, robust solids/one-way platforms and initial slopes, camera, multiple test character profiles, general game rules/scene patches, live tuning, test course/debug. Code-built definitions.
2. **Combat and enemies**: contact, melee/ranged/charge/stomp, AI, death/health/lives/checkpoint baseline, damage/respawn defaults and explicit exceptions, permanent defeat, boss baseline.
3. **Environment and advanced traversal** (separately commissioned and tested parts):
   - **3A Dynamic environments**: moving platforms/elevators, conveyors/ice/wind, springs, crumble/reward/destructible blocks, switches/plates/keys/gates, hazards and crushers.
   - **3B Physical interactions**: push/pull, carry/lift/throw objects and enemies, riding eligible creatures, thrown attacks, object collision and reset policies.
   - **3C.1 Advanced conventional locomotion**: ladders/ropes/vines, swimming/currents, wall slide/jump, dash/slide/crouch, ledge grab/mantle, multiple jumps, charge jump/slam, glide/hover/flight.
   - **3C.2 Exotic traversal**: grappling/swinging, gravity reversal, wall/ceiling crawling and interactions with existing support/collision.
4. **Tiled and scene management**: tile/image layers, parallax, collision/object layers, named transitions, exits/checkpoints, camera zones, scene cache and reset semantics, authored test maps with no owner art.
5. **Characters, abilities and power-ups**: ability costs/cooldowns/charges, unlocks, configurable characters and switching, forms, mounts/vehicles, weapons/equipment, companions and party capability foundations.
6. **World structure and progression**: stage select, node maps/secret exits, connected world, ability gates, optional RPG inventory/stats/XP/levels, progression rules and character recruitment.
7. **Narrative and persistence**: independent game discovery/selection and slots, versioned save/resume, NPC dialogue/portraits/choices, shops, quests, flags, scripts, persistence of actors and world changes.
8. **Procedural adventures**: authored segment assembly, compatible entrances/exits, capability-aware reachability, seeded generation and resolved-layout persistence.
9. **Development workbench**: isolated playtest, sprite/animation preview, browser, validation, reload, spawning, step/freeze, tuning and inspect effective rules/source.

All later specifications must retain optional subsystem design and actual content reference updates. Roadmap scope is planned, not implemented.
