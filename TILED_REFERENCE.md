# Tiled authoring

Open `content/tiled/k-plat.tiled-project` in Tiled, then open `maps/intro.tmj` or `maps/gallery.tmj`. These fixtures use the Tiled 1.10 JSON format with Tiled 1.11 editor metadata. The project supplies object classes and a few matching default values. Set required gameplay properties explicitly, since Tiled can omit class defaults when saving. Build and runtime read the files directly without a Tiled installation.

```text
content/
  game.json                  Manifest, scene IDs and F3 order
  tiled/
    k-plat.tiled-project     Optional editor project
    intro.json, gallery.json Scene source and rule patches
    maps/                    Editable TMJ files
    tilesets/                Shared editable TSJ atlas definitions
    art/                     Original PNG atlas and layer art
    patches/                 Optional typed placement overrides
```

## Format and coordinates

Maps are finite, orthogonal, and 64×64 per cell. TMJ or equivalent JSON uses native numeric tile arrays. Select **CSV** in Tiled's tile layer format to save JSON arrays. A finite tile layer has the same dimensions as its map. Each axis is 1–16,384 cells with up to 1,000,000 cells total per layer. Map bounds run from `(0,0)` to `(width × 64,height × 64)`. World units are pixels. X increases right and Y down.

The loader supports inline atlas tilesets and external TSJ or equivalent JSON. Atlas PNGs use `columns`, `tilecount`, `tilewidth`, `tileheight`, `margin`, `spacing`, `imagewidth`, `imageheight` and optional pixel `tileoffset`. Positive offsets move art right and down. Cells align to the grid's bottom edge before the offset. PNG headers must match declared dimensions and each axis must be 1–16,384 pixels.

Zero GID is empty. The importer decodes unsigned GIDs, clears all four highest bits, ignores the reserved orthogonal bit 29 (`0x10000000`), and finds the largest `firstgid` at or below the decoded ID. A cell must resolve to a local index inside that atlas. For an orthogonal tile, the diagonal flag swaps axes first, then horizontal and vertical flips apply in that order. The gallery's row of eight corner symbols exercises every combination. See the [Tiled JSON map format](https://doc.mapeditor.org/en/stable/reference/json-map-format/) and [Global Tile IDs](https://doc.mapeditor.org/en/stable/reference/global-tile-ids/).

Map paths resolve from the scene patch, tileset paths from the map, image paths from the map or tileset that declares them, and placement patches from the map. Use relative paths with forward slashes, including `../` for siblings inside the content root. Absolute paths, escaping the root, and symlinks on these references are rejected. Game rules and legacy sidecars retain their existing JSON schema and path rules. Editor metadata and unrelated custom properties are tolerated. Recognized gameplay properties must have a matching Tiled property type and JSON value. Object and tile classes accept `class` or older `type`. Two different nonempty values are an error.

## Layers

Set custom properties on the layer as needed.

| Layer | `role` (string) | Behavior |
| --- | --- | --- |
| Tile | `visual` (default) | Artwork only. |
| Tile | `collision` | Each nonempty cell adds one shape and may also draw its tile. Set a layer `surface` default or set `surface` (string) on each collision tile. Tile value wins. |
| Object | `gameplay` | Reads the placement classes below. |
| Object | `visual` (default) | Non-tile editor annotations are ignored. |
| Image | `visual` (default) | PNG, with optional native `repeatx` and `repeaty`. Standard PNG alpha applies. |
| Group | `visual` (default) | Recurses into child layers. Set roles on the child layers. |

Use `renderBand` (string) `behind` (default) or `front`. Children inherit the group's band and may override it. Within a band, drawing follows Tiled layer order, including nested layers. Tile submission follows the map's `renderorder`. Groups add pixel offsets and multiply opacity and parallax along each axis. An invisible ancestor hides all descendants. Leaf `offsetx` and `offsety` are pixels, and legacy leaf `x` and `y` are tile units. Gameplay positions use those offsets even on hidden layers. Parallax affects presentation only. For factor `p`, the view draws the layer shifted by `(cameraCenter − mapParallaxOrigin) × (1 − p)` in world pixels. Factor 1 scrolls with the world and factor 0 holds its position relative to the viewport center. Combined factors support −128 through 128.

Tile collision accepts `solid`, `oneWay`, `slopeUp` (rises to the right) and `slopeDown`. A tile or collision layer can set `traversable` (bool, true by default). Tile overrides layer. Horizontal collision flip mirrors slopes. Vertical or diagonal collision flips are rejected. Visual flips and atlas offsets affect only art. Collision is anchored to the 64×64 cell after layer offsets. Use an invisible collision layer and a separate visual layer for independent art and geometry. F1 outlines collision even when its layer is hidden.

Adjacent static one-way cells with the same top height form a continuous drop-through deck. Down + Jump ignores that deck until the collider moves completely below its top or horizontally clear of the deck. Separate decks retain their own collision, including lower one-way landings. Adjacent floor tiles keep their IDs. At equal-height seams, support selection gives priority to a slope and otherwise prefers the tile under the center foot. F1 shows the current support ID and any ignored drop-through IDs.

## Gameplay classes

Place unrotated rectangles or points in a `gameplay` object layer. Rectangles use top-left X/Y and positive width/height. An actor or prop may use a point at exact feet or a rectangle whose bottom center gives its feet. A `Path` uses a polyline and each vertex is relative to its origin plus layer offsets.

Every object may supply `id` (string using ASCII letters, digits, periods, underscores, colons and hyphens). Otherwise it uses `object:<Tiled object ID>`. Renaming an object or changing array order preserves identity. Collision cell IDs use `tile:<layer ID>:<column>:<row>` with zero-based local cells. Use explicit IDs when copying objects or layers across maps. IDs, including markers and sidecar placements, must be unique within a scene. The runtime reserves `player`. A reference accepts a Tiled object property with the target's numeric ID or a string with its stable gameplay ID. A Tiled object reference of 0 is unset.

| Class | Shape | Properties |
| --- | --- | --- |
| `Entry` | Point | `entry` string name, `default` bool (false). Exactly one default entry is required. Entry names must be unique. Feet must be safe and initially supported. |
| `Exit` | Rectangle | `scene`, `entry` strings. Destination scene and named entry must exist. A legacy destination exposes `default`. |
| `CameraZone` | Rectangle | Activation rectangle. See Connecting rooms for camera settings. |
| `CameraBounds` | Rectangle | Optional separate constraints referenced by a camera zone. |
| `Solid`, `OneWay`, `SlopeUp`, `SlopeDown` | Rectangle | `traversable` bool (true). Slopes must be 64×64. |
| `Actor` | Feet | `catalog` string actor key, optional `patch` file with `rules`, `movement`, `physical` and `traversal` objects. |
| `Prop` | Feet | `catalog` string prop key, optional `patch` file with physical policy fields. |
| `Checkpoint` | Rectangle | `spawn` reference to a `Spawn` point. Feet must be safe and initially supported. |
| `Spawn` | Point | Exact checkpoint feet. |
| `Pickup` | Rectangle | `hp` float or int (0), `ammo` int (0), with the regular combat ranges. Score is available through existing combat/reward definitions. |
| `Goal` | Rectangle | One goal per map. Uses the regular combat clear trigger. A goal as the sole combat-class placement may also use an enabled noncombat environment. |
| `Environment` | Rectangle | `catalog` string archetype key, optional `signal` and `key` strings, `path` reference to `Path`, `drop` reference to `Drop`, `patch` file with environment policy fields, `enabled` bool overriding that file if present. |
| `Path` | Polyline | Two or more top-left waypoints. The first world waypoint must equal the mover's top left. Moving shapes must fit the bounds at each waypoint and avoid crossing static solid rectangles. |
| `Drop` | Rectangle | Reward area where required by the environment archetype. |
| `Traversal` | Rectangle | `kind` string (`ladder`, `rope`, `vine`, `water`), `priority` int (0), `currentX` and `currentY` float or int (0), `align` and `automatic` bool (false), `topEntry` and `bottomEntry` bool (true). |
| `Grapple` | Point | Optional `platform` reference to a moving `Environment` object, `mode` string (`pull` or `swing`, either when omitted), `enabled` bool (true), `tag` string. For a parented anchor, place its point in world space at the platform's initial pose. Import converts it to a platform-relative offset. |
| `GravityZone` | Rectangle | Required `up` bool, `priority` int (0), `returnOnExit` bool (true). |

Visibility affects rendering only. Hidden gameplay placements stay active under their existing engine rules. Exit and CameraZone markers are validated and available to diagnostics. See Connecting rooms for travel and camera-zone policies.

Map and sidecar authoring can mix across categories. Pick just one source within each of combat (actors, checkpoints, pickups and goals), environment, props, traversal regions, and exotic points/zones. The usual scene patch sets rules for all of them and cannot override game-wide availability. Each optional subsystem can be empty on a Tiled map. Rich placement patches use strict engine JSON and the normal precedence. See [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md) for engine ranges, policies and defaults.

## Add or edit a scene

1. Duplicate `maps/intro.tmj` and its scene patch, keeping their relative layout, or start a finite orthogonal map with 64×64 cells. In the patch set `"map": "maps/my-dock.tmj"` and optionally add `"rules": { "combat": { "enabled": false }, "camera": { "zoom": 0.85 } }`. Add `"my-dock": "tiled/my-dock.json"` to the `scenes` object in `game.json`. Set `entry` in the manifest to boot there or cycle with F3.
2. For an enemy, enable combat in the game and scene, add an `Actor` point and set string `catalog` to `sandbox:walker`. To override inheritance, add a `patch` of type file pointing to a JSON object such as `{"rules":{"hp":2},"movement":{"walkSpeed":0,"runSpeed":0}}`.
3. For a shuttle, enable the environment, add an `Environment` rectangle and set `catalog` to `shuttle`. Create a `Path` polyline from the rectangle's top-left corner and select it in the `path` reference. For a checkpoint, create a `Spawn` point on safe support and reference it from a `Checkpoint` rectangle. To add a switch and gate, use `toggle` and `door` with the same `signal` string.
4. Enable physical interactions for a `Prop` with `catalog` set to `crate`. Enable traversal for a `Grapple` point. Use `platform` to link the point to a moving shuttle if desired. Choose a grapple-capable profile when playing.
5. Save the map and any changed TSJ files. Build to copy repository content, then run `dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --validate-content` and launch normally. When editing deployed content, keep directories together, validate the deployed executable with `--validate-content`, and restart to load the changes.

Unsupported features include infinite/chunked maps, non-orthogonal maps, TMX/TSX, base64/compressed data, image-collection tilesets, atlas animation, grid-stretched tiles, decorative tile objects, templates, rotated gameplay objects, and gameplay polygons and ellipses. Layer tint, non-normal blending and transparent color keys are unsupported. PNG alpha is supported. The sandbox uses its own clear color and ignores editor background colors. F1 shows effective layer state and nearby geometry and gameplay IDs. Source validation errors are printed at startup before a window opens.

## Connecting rooms

1. Create a scene patch under `content/tiled/` and point its `map` at the TMJ relative to the patch. Add the scene ID and patch path to the game's ordered `scenes` object. Set `rules.travel.enabled` in each connected scene and confirm game rules grant `travel.available`.
2. Add a point of class `Entry` at supported feet with a stable `id` and an `entry` name. Mark exactly one `default=true`. An exit using the name `default` resolves to that point when the map has no explicit entry named `default`.
3. Put an `Exit` rectangle in the source room. For example, `scene="tiled-gallery"`, `entry="pump-dock"`, `activation="interact"` and `held="transfer"` link to the gallery's pump dock. The return door is an independent marker with its own activation and carry policy. Use distinct arrival names when several routes enter a scene.
4. Rebuild and run validation. Opening the TMJ in the supplied project exposes the classes for editing. C# changes are unnecessary.

| Class | Property | Type, values and default |
| --- | --- | --- |
| Entry | `facing` | int, -1 left, 0 keep current (default), +1 right |
| Exit | `activation` | string, `overlap` (default) or `interact` |
| Exit | `priority` | int, 0. Highest wins, then ordinal ID. |
| Exit | `facing` | int, -1 require left, 0 either (default), +1 require right |
| Exit | `signal`, `key` | optional strings, local signal ID or key type. If both are set, both must pass. |
| Exit | `consumeKey` | bool, false. Requires `key`. Consume one only after clearance and all policies pass. |
| Exit | `goal` | bool, false. Requires local course clear. |
| Exit | `held` | string, `reject` (default), `drop`, `transfer` |
| Exit | `preserveVelocity` | bool, false. Retain velocity when the destination permits it. |
| Prop | `transferable` | bool, false. Opts a prop placement into transfer doors. |
| CameraZone | `priority` | int, 0. Highest wins, then ordinal ID. |
| CameraZone | `mode` | string, `track` (default), `fixed`, `forced` |
| CameraZone | `bounds` | optional reference to a `CameraBounds` rectangle by Tiled object or stable string ID. Defaults to the zone activation rectangle. |
| CameraZone | `zoom`, `deadX`, `deadY`, `lookAhead` | optional numbers, inherited. Ranges 0.25–4, 0–960, 0–540, and 0–0.75 respectively. |
| CameraZone | `directionX`, `directionY`, `speed` | numbers. Forced mode normalizes the nonzero direction and uses speed in world units/sec, greater than 0 and at most 2400. Other modes use zero. |

Activation uses the controlled actor's center. The zone rectangle and constraint rectangle must fit inside map bounds. Tracking reuses the ordinary dead-zone follower, fixed centers the bounds, and forced advances by one fixed active tick with normal viewport clamping. Every mode centers axes smaller than the viewport. Zone changes and scene arrivals snap. Leaving a zone restores scene values. F1 live zoom has priority over the zone and resets on a scene change. Camera policy affects presentation and camera-based enemy renewal. Parallax uses the active transform.

Interaction range is rectangle overlap. A switch or keyed gate consumes Interact before a door, and physical grab resolution handles Context first. While carrying at a drop or transfer door, controller Context becomes Interact. Automatic doors use a leave-to-rearm latch, including reciprocal arrivals and blocked requests. Interact doors require a fresh edge. The lifecycle and carry ledger are described in [CONTENT_REFERENCE.md](CONTENT_REFERENCE.md).

## Character lab and unlock markers

Open `maps/forms-concourse.tmj` or `maps/forms-foundry.tmj` in the same project. The lab manifest is `content/character-game.json`. Room patches own normal combat, traversal, physical and travel policy. Character and form catalogs are shared across the rooms. The Concourse lower door works with ordinary movement and the upper door can be reached with Kite's flight and grapple. The Foundry has an independent return marker.

| Class | Shape | Properties |
| --- | --- | --- |
| `Unlock` | Rectangle | Required string `kind` (`form` or `ability`) and string `target` (the matching catalog ID). Use a stable string `id`. |

For the Kite license, place an Unlock rectangle where the player can overlap it. Set `id="kite-license"`, `kind="form"`, and `target="kite"`. Place a second rectangle with `kind="ability"` and `target="winch"` to grant the authored grapple cost binding. The marker grants once for a compatible run and remains claimed across reentry and ordinary death. Existing character ownership and scene availability remain separate. A marker with an unknown ID or disabled subsystem fails content validation. Validate the lab with `dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --characters --validate-content`.

## Milestone 5B power-up markers

Open `content/tiled/k-plat.tiled-project` and the editable `maps/power-corridor.tmj` and `maps/power-foundry.tmj` maps. Their scene patches and `content/loadout-game.json` supply the catalog and connected travel configuration.

| Object class | Shape | Properties |
| --- | --- | --- |
| PowerUp or Loadout | Rectangle | `pickup` string, required catalog ID. `activation` string, `overlap` by default or `interact`. Optional stable `id` string follows the ordinary object ID rules. |
| Pickup | Rectangle | With `pickup`, uses the typed marker fields. Existing `hp` and `ammo` still use the legacy pickup. Mixing legacy and typed payloads is invalid. |
| Unlock | Rectangle | Existing `kind` and `target` fields. Use a typed pickup for a combined payload. |

For example, a Loadout object with `pickup = power:dash-license` and `activation = interact` awards the dash license on interaction. A PowerUp object with `pickup = power:surge` applies the catalog's timed effect on overlap. Keep the authored ID stable when moving the marker. The ID and scene qualify the claim. The map does not duplicate duration, ammo or equipment statistics.

On an Actor, use `catalog` to select an actor with a `dropPickup` field in the manifest's combat catalog. On an Environment reward block, use `catalog` to select a definition with `rewardPickup` and reference a Drop rectangle with the existing `drop` object property. Use the owning map or tileset for asset-relative paths and the manifest directory for the loadout catalog path.

Validate with `dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --loadout --validate-content` after building.

## Milestone 5C.1 vehicle placements

Open `maps/vehicle-yard.tmj` and `maps/vehicle-bay.tmj` in the supplied project. The `Vehicle` class takes a feet point or a rectangle whose bottom center is the feet. Set `id` to a stable placement ID, `catalog` to a string key such as `yard:cart`, and optionally `patch` to a JSON file relative to the map. The boolean `transferable`, when explicitly authored, overrides the patch file. These properties also work in an ordinary gameplay object layer whose visibility is off.

For example, add a `Vehicle` point on safe ground with `id="training-cart"`, `catalog="yard:cart"` and `transferable=true`. To restrict it to the Switchback base form, use a patch containing `{"characters":["relay"],"forms":["relay"]}`. Keep named arrival footprints clear. An exit with `mounted="transfer"` accepts a transferable vehicle when the destination enables the feature and the vehicle fits. Use `mounted="leave"` to require a safe source dismount or omit the field for `reject`. The destination entry uses the existing `scene` and `entry` strings.

Native rooms can point their scene patch's `vehicleCourse` at a JSON array of placements. Use a single source for vehicles per room. Run `dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --vehicles --validate-content` after rebuilding.

## Expedition and Reserve Labs

The editable files are `maps/party-{hub,range,corridor}.tmj` and `maps/reserve-{hub,range,corridor}.tmj`. Their JSON wrappers select the combat, movement, environment and travel rules. The Expedition version uses Companion placements. The Reserve version starts with only the controller body in the room.

Use a `Companion` point or a positive rectangle (bottom-center feet) in a gameplay layer. Set string `id` to the stable placement ID and string `member` to a party catalog member ID. The member must have a combat-capable form in this scene and allow companion participation. A scene may define at most one point per member. The optional Tiled file property `patch` references a JSON `CompanionPolicy` relative to the map. For example, `{"plate":true,"plateMass":2,"aggressive":false}` creates a passive ally with a minimum plate contribution of two units. Starting feet must clear terrain, environment bodies, vehicles, props, enemies and other companion points.

An optional string `entry` names an entry marker in this map for this companion's authored formation slot. Omit it for a starting marker and let follow travel probe nearby supported positions. Set `party` on an Exit to `follow`, `park` or `reject`. An unset property inherits the destination and game policy. Run `dotnet run --project src/Sandbox/Sandbox.csproj --no-build -- --party --validate-content` after editing and check the route with F1.

## World progression markers (6A)

Add the optional world catalog to the game manifest before placing these markers. Use an axis-aligned, positive rectangle inside a room's Gameplay object layer. Give each marker a stable string `id`. The importer falls back to `object:<number>` when the property is omitted. Set its Tiled class and custom properties as follows.

| Class | Required string `target` | Activation |
| --- | --- | --- |
| `StageOutcome` | Outcome ID in each stage that owns the room | Records the named outcome and optionally routes out of the stage. |
| `Progression` | Named grant in the catalog's `discoveries` | Claims a flag, discovery or other grant once for that scene/placement in the run. |
| `StagePortal` | Node ID | Starts the eligible stage through its named arrival and stage travel policies. |
| `WorldMenu` | Selector region ID | Opens its list, grid or map while retaining the source room. |

Each class accepts `activation` (string, `overlap` by default or `interact`), `priority` (int, default 0), `condition` (string condition ID), `hint` (string), `goal` (bool, default false) and `boss` (string, local boss placement ID). Supply only applicable optional properties. Goal and boss checks require corresponding authored placements. Existing `Exit` accepts `condition` and `hint` in addition to its signal, key, facing, goal and transfer properties. Existing `Entry`, ordinary room `Exit`, `Goal`, `Unlock` and `Pickup` classes retain their behavior. The world marker consumes its chosen action and rearms when the controller leaves its rectangle. Use separate areas for a switch and a marker when both need the same Interact edge.

To add a route, create or reuse an editable room, register its scene sidecar in the manifest and include the scene ID in the stage's `rooms`. A stage can include multiple rooms connected with ordinary exits. Define the node and its region, then link it from a map node or point a `StagePortal` at it. For a secret path, start the destination hidden and locked and give a `StageOutcome` at the alternate exit a grant to unlock the destination. Configure retry in the stage record. Use fresh attempts only for stages with exclusive room ownership. To author a connected capability gate, define the condition in the world catalog and reference it on the ordinary exit. Use a second door or traversal route for backtracking if appropriate.

The demo files are in `content/tiled/maps/world-*.tmj`. Open `content/tiled/k-plat.tiled-project` to use the class definitions. The region layouts live in `content/world.json`. Tiled's world-file format is unnecessary. Run the world manifest with `--validate-content` after an edit to check types, destinations, references and PNG headers.

## RPG Lab markers

Open `maps/rpg-hub.tmj`, `maps/rpg-path.tmj`, `maps/rpg-field.tmj` and `maps/rpg-vault.tmj` in the included Tiled project. Keep the editable Gameplay rectangles and points separate from the decorative sign image layers.

| Class | Placement and required fields | Optional fields |
| --- | --- | --- |
| `RpgPickup` | Positive axis-aligned rectangle. String `pickup` references a loadout pickup that carries an `rpg` payload. | String `id` (defaults to `object:<number>`), string `activation` (default `overlap`, or `interact`). |
| `Progression` | Positive rectangle. String `target` references a named world discovery/grant. Put XP, item or recruitment payloads in that grant. | Existing activation, priority, condition, hint, goal and boss fields apply. |
| `Companion` | Point at a grounded, clear position. String `member` references the candidate/member. Active recruitment uses its position when authored in the current room. | Existing companion policy fields. |
| `Actor` | Existing actor point. Give it a stable string `id` so the RPG catalog can reference `scene/placement` in `defeats`. | Existing actor placement fields. |
| `StageOutcome` and `Exit` | Existing world outcome and named exit rectangles. Use a world outcome grant or condition referencing the RPG catalog. | Existing world and travel fields. |

For a salve stack, place an `RpgPickup` rectangle on walkable ground and set `pickup = rpg:salve`. Add a `Progression` marker with `target = rivet` and `activation = interact` to send the same recruitment grant used in Copperline Station. Move the actor or marker without changing its stable ID when preserving existing provenance. Rebuild and run the RPG manifest with `--validate-content` after editing.

## SavePoint (7A.2)

Add a gameplay rectangle with class `SavePoint`, a stable `id`, and `entry` referring to an existing named Entry in that room. In Tiled, choose the `SavePoint` class from `k-plat.tiled-project`. Leave `trigger` at `interact` for a visible manual post. Use `overlap` for a visible leave-to-rearm autosave. Use `checkpoint`, `entry` or `outcome` with the matching string `event` for a commit-triggered autosave. Omit `event` for area triggers. Optional `condition` is a world condition ID and `label` is displayed on the post and in feedback. The native patch and Tiled rectangle share the same engine marker. Set the game descriptor's `savePolicy` to activate it. See [SAVE_REFERENCE.md](SAVE_REFERENCE.md#authoring).

## NPC and inspectable placements (7B)

Open `content/tiled/k-plat.tiled-project` and `maps/dialogue-station.tmj`, `maps/dialogue-annex.tmj` or `maps/dialogue-walk.tmj`. Place the class in the Gameplay layer and give the object a stable string `id`. The standard `object:<number>` fallback works, but explicit IDs make map copies and debugging easier.

| Class | Shape and required properties | Optional properties |
| --- | --- | --- |
| `Npc` | A point at the feet or a positive rectangle whose bottom center gives the feet. String `npc` references an NPC catalog ID. A point generates a 48×96 interaction rectangle above its feet. A rectangle supplies its own area. | String `conversation` overrides the NPC default. Float or int `range` defaults to 40. Int `facing` overrides the sprite facing. |
| `DialogueTrigger` | A positive rectangle and string `conversation`. | Float or int `range` defaults to 0. The `interact` variant draws an inspectable post. The `overlap` variant is invisible during ordinary play. |

Both classes accept int `priority` (0), int `requireFacing` (-1, 0 default, 1), string `condition` (optional named dialogue/world condition), string `prompt` (optional label) and string `activation` (`interact` default or `overlap`). Omit inapplicable optional properties. Use `range=0` to require collider overlap with the unexpanded rectangle. Place an automatic trigger far enough from an arrival to give the player a chance to leave its area and rearm it. F1 draws the authored rectangles and shows the selected placement. For a native equivalent and validation limits, see [DIALOGUE_REFERENCE.md](DIALOGUE_REFERENCE.md#placement).

### EventTrigger

Add an unrotated rectangle in a gameplay object layer and set string properties `id` and `sequence`. Optional properties are `activation` (`interact` by default), integer `priority` (0), string `condition` and `repeat` (`placement`). For `arrival` or `checkpoint`, set string `event` to the local entry or checkpoint ID. The same class and defaults are in `k-plat.tiled-project`. Consult [EVENT_REFERENCE.md](EVENT_REFERENCE.md) for scope, priority, bounds and supported notifications.

## Inspecting a map in the workbench

The **Content** tab lists loaded layer roles, visibility, offsets, tiles and referenced atlases. In **Playtest**, enable Geometry and Markers under **Inspect / spawn** to see collision and gameplay objects including hidden layers. Click a world point to inspect the runtime match and its stable ID. Use **Reload** after saving a TMJ or TSJ in the active content root. See [WORKBENCH_REFERENCE.md](WORKBENCH_REFERENCE.md).
