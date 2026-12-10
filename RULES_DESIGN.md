# Game rules and overrides (planned contract)

This is a design specification, not a claim that the listed JSON fields are already implemented. CONTENT_REFERENCE.md will document the supported subset at each milestone.

## Ownership and precedence
Every game has a general rules document referenced by its manifest. It provides game-wide defaults for feature enablement, HUD/menu visibility, damage/death, checkpoints/lives, spawn renewal, progression and camera defaults as relevant. A scene contains only its differences. Actor/object archetypes can supply relevant policy patches, and a particular authored placement can override them. Per-game defaults for enemies must not require edits to shared genre definitions.

For an entity-applicable field, lowest to highest precedence: engine defaults -> game rules -> scene patch -> archetype policy patch -> placement patch. For scene-wide or game-wide fields, only the applicable scopes participate (e.g. enemy archetypes cannot change the HUD). Runtime effects/explicit scripted changes are a separate typed layer where supported, with lifetime and save semantics defined. A transition re-resolves destination rules; no leaking a prior room's overrides. Explicit false, zero and empty collection are not missing. Absent fields inherit; null is rejected unless explicitly meaningful. Merge typed object fields recursively, replace lists as a whole unless a particular schema explicitly defines keyed merging. Validate the resolved values and incompatible options; do not silently enable an excluded subsystem. A game-wide feature availability gate is distinct from default behavior and cannot be bypassed by a scene/actor patch; permitted scene activation/visibility can vary independently. Diagnostics should show effective values and their source.

## Illustrative future game rules (not current schema)
```json
{
  "features": { "combat": true, "inventory": false, "xp": false, "dialogue": false },
  "hud": { "health": false, "lives": false, "ammo": true, "score": true },
  "player": { "damageMode": "oneHit", "deathAction": "checkpoint", "livesMode": "unlimited" },
  "enemies": { "damageMode": "oneHit", "respawn": { "mode": "timed", "delaySeconds": 8 } },
  "checkpoints": { "enabled": true }
}
```
An elite enemy archetype may explicitly opt into numeric HP. An individual placement can specify only:
```json
{ "rules": { "respawn": { "mode": "never" } } }
```
Here respawn is the entity-applicable mapping of enemies.respawn. The final schema must document the mapping rather than relying on string guessing. Validate mode-specific fields; inherited timer settings are inactive when mode is never, not a timer that can accidentally fire. Game-level health defaults should permit independent player and enemy modes and actor-level exceptions; one-hit behavior and maximum HP are different concepts.

## Renewal and resets
Respawn modes: never/permanent, timed, camera exit/re-entry (with hysteresis), scene re-entry, checkpoint reset and conditional/event-driven. Explicit eligibility, safe spawn rules, clock basis and reset behavior. Default timer clock is active simulation time, not paused or inactive scenes/wall time unless a future supported policy opts in. Track authored spawn identity separate from current actor lifetime. A scene reset cannot resurrect a permanently defeated placement unless an explicitly authorized story reset says so. Persist permanent flags and outstanding timed renewal state across scene travel and save/resume. Separate player checkpoint snapshot/reset policy from enemy renewal; apply rules to pickups and objects where appropriate. Validate combinations and provide regression tests for game defaults, scene exceptions, archetype exceptions, placement exceptions, disabled features, explicit false/zero, and persistent defeat through checkpoints and scene travel.

## Milestone 1 subset
Implement loading and validation of a game manifest and general rules, at least HUD debug-independent visibility and scene overrides for supported fields, plus testable typed resolution of applicable actor policy fields used for actual movement/test actors (e.g. movement tuning). Do not pretend combat, death or renewal are operational yet. Keep example run-and-gun policy as future design until the mechanics land; later extend the typed model without duplicating defaults across scenes.

## Milestone 2 subset

The shipped schema adds a typed `combat` patch under game and scene rules, and typed actor patches at archetype and placement scope. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) for exact keys, defaults, precedence, clock and reset semantics. The arcade scene uses one-hit defaults with numeric boss and permanent placement exceptions. The HP scene uses the same catalog and placements with numeric defaults. Camera, timed, checkpoint and permanent renewal are implemented. Scene-re-entry renewal and conditional renewal remain deferred.

## Milestone 3A subset

The optional environment rules distinguish game-only availability from scene activation. Enabled, damage and reset object policies resolve through game, scene, archetype and placement. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) for the supported fields and clock.

## Milestone 3C.1 subset

Traversal availability is game-only. Default activation and traversal HUD visibility can vary by scene. Typed role and capability patches apply in game, scene, archetype, profile and placement order. A profile can override its actor archetype, and the controlled actor's scene placement can override the profile. The resolved settings remain independent of live motor budgets. [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) defines the supported fields.

## Milestone 3C.2 subset

Grapple, gravity inversion and surface crawl extend the existing typed traversal role patches and availability gate. Scene placements supply immutable grapple points and gravity zones. Actor-scoped cooldowns and budgets live on the motor. Active gravity, surface orientation and local offsets are independent of world placement coordinates. The [content reference](CONTENT_REFERENCE.md) lists applicability, recharge rules and precedence.
