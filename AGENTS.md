# K-Plat agent instructions

Read GAME_BRIEF.md, ARCHITECTURE.md, RULES_DESIGN.md, ROADMAP.md and the requested milestone before editing. Implement only the commissioned milestone, with minimal enabling interfaces for later work. Preserve existing user changes and functionality.

## Code and runtime
- Native offline C# / raylib-cs desktop, Windows 11 first; .NET 10, SDK 10.0.404 or later within stable .NET 10, pin compatible raylib-cs and SDK baseline. No Unity, browser runtime or heavyweight dependencies.
- Functional directories; one class per file by default. Exactly two spaces indentation, no tabs, same-line opening braces. Fields/properties/constructors first, ordinary methods alphabetical, overloads grouped. Favor composition and explicit ownership.
- Keep engine independent of genre, story, content IDs and rendering handles. Fixed-step simulation testable without graphics. External JSON, stable IDs, clear validation, assets resolved relative to their owning content/root, not process cwd.
- Original generated placeholders for all required artwork; no ripped assets, never overwrite replacement art without permission. Do not require the owner to prepare assets/maps.
- Maintain CONTENT_REFERENCE.md for actually supported fields, types, defaults, ranges, units, examples, overrides and limitations; ASSET_MANIFEST.md for actual artwork paths, dimensions, anchors, animations, replacement instructions. Keep README exact build/run/publish/test commands, SDK/package versions, controls, limitations.
- Each milestone on a new named branch from current main. Commit and push, do not merge or tag; owner playtests, merges and tags. No bin/obj or secrets. Build and run available tests. Report actual commands/results, untested graphical/Windows/controller features, known limitations and manual smoke tests. Never claim an unperformed test.
