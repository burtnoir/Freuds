# Freuds

A 2D side-view rescue game in the style of Oids and Thrust, written in C# on MonoGame.
Current state: **milestone 8, the game shell** (menus, campaigns, options, music, saved progress), on top of the flight, rescue, enemy and mother ship milestones. Fly a ship under gravity over a level made in TileMap, with its art drawn and its spawn points shown as coloured markers.

## Requirements

- .NET 8 SDK
- Windows, macOS or Linux (the game uses MonoGame DesktopGL)

## Run

```
dotnet run --project src/Freuds.Game
```

Controls while flying: Left / Right (or A / D) rotate, Up (or W) fires the engine, Space fires the cannon, B or Left Ctrl drops a bomb, S / Down / Left Shift holds the shield, R retries the level, Esc pauses.
In menus: arrows (or W / S) move, Left / Right change a setting, Enter (or Space) selects, Esc goes back.

## Game shell

Screens: main menu (Continue, Campaigns, Options, Quit), campaign list, level list (levels unlock in order), options, level briefing, playing, paused, level complete, and ship destroyed. A destroyed ship restarts the same level, with unlimited retries.

**Campaigns** are folders in `Campaigns/` beside the executable. Each holds a `campaign.json` (comments and trailing commas are allowed):

```json
{
  "name": "Training",
  "description": "Shown on the campaign list.",
  "levels": [
    { "title": "First rescue", "file": "level1.json", "briefing": "Text shown before the level." }
  ]
}
```

Level files are relative to the campaign folder (`../../Levels/x.json` reaches the shared Levels folder). A campaign that cannot be read is skipped and the reason is shown on the main menu and printed. With no campaigns at all, `Levels/rescue_example.json` is offered as a one-level campaign. Naming a map on the command line plays it at once and keeps no progress.

**Music**: put `.ogg`, `.wav` or `.mp3` files in `Music/` (or in a `Music/` folder inside a campaign folder, which is used instead while that campaign is being played). Tracks play in name order, or shuffled (Options).

**Saved files**: `options.json` (fullscreen, music on/off, volume, shuffle) and `progress.json` (levels completed, best time and most hostages per level, and the last campaign played) are kept in your user application data folder under `Freuds`. They are read at start-up and written when something changes and on exit. A missing or damaged file just gives the defaults.

For the build to copy the campaign and music folders, add this to `src/Freuds.Game/Freuds.Game.csproj` next to the Levels item:

```xml
<ItemGroup>
  <Content Include="Campaigns\**" CopyToOutputDirectory="PreserveNewest" />
  <Content Include="Music\**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

What to try:

- Thrust uses fuel (bar at top left). Out of fuel means no engine.
- Touch the terrain and the ship is destroyed, unless you touch down upright, slowly, on flat ground. A landed ship is green; thrust to take off again.
- Holding Space fires at most 20 bolts in flight (the pips under the fuel bar show what is left). Bolts launch in the direction the ship faces, add the ship's own velocity to their launch speed, and ignore gravity after launch.
- Fly off the left or right edge: the world loops horizontally.
- Fly to the top of the level: the ship cannot leave it. It sticks there with only a small upward speed for about a second, then drops back (unless you keep the engine on).
- Fly above the highest terrain (the floating island) and a magenta bar appears at the top. That is the placeholder for the mother ship, and vertical scrolling stops.

## Levels

The game loads `Levels/rescue_example.json` (next to the executable) or the file named as the first command line argument:

```
dotnet run --project src/Freuds.Game -- path/to/level.json
```

If the file is missing or unusable, the error is printed and the old demo level is used. The tileset image named in the map must sit beside the JSON file. For the build to copy them, add this to `src/Freuds.Game/Freuds.Game.csproj`:

```xml
<ItemGroup>
  <Content Include="Levels\**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

How a TileMap export is read (`TileMapImporter`):

- Tile layer `Collision`: any non-zero cell is solid.
- Object layer `Spawn Points`: point objects named `<Unit> Spawn`. `Player Spawn` is the ship start. Units: Graviton, Repulsor, Gun Turret, Launcher, Volcano, Prison, Fuel, Flying Turret, Flying Launcher, Mother Ship, Tree, Building. Typed properties (Strength, TriggerRange, Agression/Aggression, Captives, Fuel) are kept. The old name `Flyer Spawn` still works but gives a warning.
- Every other object layer: tile objects are the background art (flip flags are honoured).
- Optional map properties `Gravity` and `ThrustAccel` set the level's physics. Without them, level 1's tuned values apply.

Prisons, fuel dumps, gun turrets, missile launchers, gravitons and repulsors are real objects. A spawn point marks the base of the unit, so its centre is one radius above the point. The other units are still drawn only as markers (orange volcano, red anything else).

## Rescue

- One bolt destroys a prison and frees its hostages (`Captives` on the spawn point, default 3).
- Freed hostages run along the ground towards the ship when it is within 500 px, climb steps up to 20 px, and drop off ledges. They board when the ship is **landed** and they reach it. Green pips under the bolt pips show hostages on board, dim ones show those still loose.
- A fuel dump (`Fuel` on the spawn point, default 200) refuels a landed ship within 64 px sideways, at 40 per second, until the tank is full or the dump is empty. A pipe is drawn while fuel flows.
- R restores every structure and empties the ship.
- Hostages stay on board for now. The mother ship (milestone 6) will take them.

## Enemies

A map value of 0 for a range, strength or aggression means "use the default" (all in `GameConfig.cs`).

- **Solid:** prisons, fuel dumps, turrets, launchers, gravitons and repulsors all destroy the ship on contact.
- **Destroyable:** player bolts stop at any structure. Hit points: prison 1, fuel dump 2, turret 3, launcher 3, graviton 3, repulsor 3.
- **Gun turret** (`TriggerRange` in px, default 300; `Aggression`, default 1; `Angle`, default 0): `Angle` is the mounting direction in degrees clockwise from up, and the turret stands on its spawn point facing that way. It can only turn through 180 degrees centred on it, so a turret on a drop-off cannot shoot back through its own ground (set `Angle` 180 to hang one under an island). When the ship is in range, in line of sight and inside that arc it turns to face it (2 rad/s) and fires bolts that destroy the ship. It waits half an interval before the first shot. Shot interval is 2 s divided by aggression.
- **Missile launcher** (`TriggerRange`, default 400; `Aggression`): fires one homing missile at a time when the ship is in range, every 4 s divided by aggression. A missile flies at 150 px/s, turns at up to 1.5 rad/s so it can be out-flown, lives 6 s, dies on terrain, and can be shot down.
- **Graviton and repulsor** (`Strength` in px/s squared, default 100; `TriggerRange`, default 200): switch on while the ship is in range, drawn as a ring. They pull or push the ship and missiles with a constant acceleration. A landed ship only lifts off if the push beats gravity. They never act on hostages.

## Test

```
dotnet run --project tests/Freuds.Tests
```

A plain console runner with no NuGet packages. The exit code is the number of failed checks.

## Layout

| Project | Contents |
| --- | --- |
| `src/Freuds.Core` | Model, events, physics, terrain, demo level. No graphics dependency. |
| `src/Freuds.Game` | MonoGame front end: view, sprite pool, input controller, game class. |
| `tests/Freuds.Tests` | Checks for the event manager, terrain, flight, landing and crashing, the cannon, and the TileMap importer (including the real example map). |

How it follows the design doc:

- The controller (`InputController`), model (`World`, `Ship`, `PlasmaBolt`) and view (`GameView`) talk only through `EventManager`.
- The model never sends messages to the view. On each `TickEvent` the view reads the model's collections of moving objects and rebuilds its sprites from a reuse pool (`SpritePool`).
- Physics runs at a fixed 60 updates per second.

## Tuning

Controls ramp rather than switch: the engine builds to full thrust over `ThrustRampUp` (0.25 s) and fades over `ThrustRampDown` (0.15 s), and fuel burn follows the thrust level. Turning builds at `RotationAccel` up to `RotationSpeed` and dies away at `RotationBrake`. Setting a ramp to 0 gives the old instant response, and `RotationBrake` 0 lets the ship keep spinning. The flame length follows the thrust level.

All physics numbers (gravity, thrust, fuel burn, landing limits, bolt speed and so on) are in `src/Freuds.Core/Model/GameConfig.cs`. They are first guesses. Gravity and engine thrust are also per-level: see `LevelSettings` and `DemoLevel.Settings` (level 1 uses half the default gravity and 20 percent more thrust). The landing area rule (`Terrain.IsFlatLandingSpot`) is also a placeholder until levels mark pads.

## Not done yet

Hostages, prisons and the other units, bombs, shield, the mother ship itself, menus and campaigns. See the design doc milestones.

## Background image layers

Image layers in the Tiled map (a sky, say) are drawn behind everything else. The importer reads the image file
(placed beside the map JSON), its offset, `parallaxx`/`parallaxy`, `repeatx`/`repeaty` and opacity. A parallax of
0.5 makes the image scroll at half the speed of the world. Repeating images tile endlessly, and the scroll never
wraps at the world seam, so a sky does not jump when the ship loops round. Invisible layers are ignored.
Image-collection tilesets (empty `image`) are accepted and skipped. Remember to keep the image in `Levels/`.

## Mother ship, bombs and shield (milestone 6)

Controls: B or Left Ctrl drops a bomb (one per press), S, Down or Left Shift holds the shield, Enter or R restarts.

- **Mother ship.** Flying above the highest terrain brings it in above the ship. If the ship carries hostages, or
  nothing is left to rescue, it grabs the ship, takes the hostages, refuels the ship, and adds one bomb (up to 5)
  and 25 shield energy per hostage delivered. If hostages are still locked in prisons or running loose it puts the
  ship back out with a gentle push and will not grab again until the ship has left the top. With nothing left to
  rescue it flies off with the ship and the level is won. A "Level complete" panel shows hostages and time.
- **Bombs.** Start with 3, carry at most 5. Slower than bolts, so gravity bends the path. They go off on terrain, a
  structure or a missile, or after 4 s. The blast (two ship radii) destroys any structure, missile and enemy shot in
  reach, and the ship unless its shield is up. Hostages are not hurt.
- **Shield.** Up while the key is held and there is energy. It blocks bolts and bombs. A shot costs 25, a missile 40,
  a blast 50; with no energy left hits get through. Touching terrain or a structure still destroys the ship.
- Tuning is in `GameConfig`. `MotherShipEnabled = false` switches the mother ship off.

## Flying enemies and volcanoes (milestone 7)

Spawn points: `Flying Turret Spawn` and `Flying Launcher Spawn` (the point is the flyer's centre, in the air), and
`Volcano Spawn` (the point is its base on the ground).

- **Flyers** have the player's physics: gravity pulls on them and they can only push along their nose, which they
  turn first. Properties: `TriggerRange` (default 500), `Aggression` (default 1) and `Strength`, which is the hit
  points (default 2). A bomb destroys one outright, and touching terrain destroys it. Touching one destroys the ship.
- **AI.** Each tick a flyer works out a desired acceleration from three sources: seek a hover spot beside and above the
  ship (it picks a side from which the ship is in sight), avoid terrain (a ring check, a look-ahead long enough to
  brake in, a clearance above the ground, and a climb when the way to its goal is blocked), and avoid other
  objects. A controller then turns that into a nose direction and an engine push, firing the engine only when the
  nose points near where it needs to push. States: Patrol (hover at home), Approach, Attack (fires), Evade (just hit).
- **Flying turret** fires bolts from a gun that turns on its own. **Flying launcher** fires one homing missile at a time.
- **Volcano.** `Strength` is hit points (default 6), `TriggerRange` (default 600), `Aggression` divides all intervals.
  `FlyingTurretInterval`, `FlyingLauncherInterval` and `MissileInterval` are seconds between spawns (defaults 15, 25 and
  8). If one is left out it uses the default, and 0 or less switches that kind off. `MaxFlyers` (default 3) caps its
  live flyers, and it keeps at most 2 missiles in the air. It spawns only while the ship is in range.
- Tuning is in `GameConfig` (the `Flyer...` and `Volcano...` values).
