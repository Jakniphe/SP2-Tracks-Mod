# Tracks for SimplePlanes 2 (BETA)

Working tank tracks for SimplePlanes 2: a drive sprocket, links that run round your wheels, and tank steering.

**This is a beta.** Expect bugs, and things may change between versions. Multiplayer is untested. Keep a copy of any craft you care about. A craft with a Track Sprocket needs the mod to open.

## Install
1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (Windows x64) into the SimplePlanes 2 folder and start the game once.
2. Download the zip from the [Releases](../../releases) page and unpack it into the same folder. The mod ends up at `BepInEx/plugins/Tracks/Tracks.dll`.
3. Start the game.

To remove it, delete `BepInEx/plugins/Tracks`.

## How to use
1. Build a hull with an engine and road wheels (Racing, Street or Offroad) down each side.
2. Add a **Track Sprocket** (Wheels > Tracks) to each side, in line with the wheels. The inner end mounts to the hull.
3. Connect the engine to the point on the sprocket's hub with drive shafts, through a gearbox and a differential.
4. Select a sprocket, press **Edit Track** and click the wheels the track should run round. Click a point on a wheel's rim to make the track touch it on that side. A mirrored sprocket gets the mirrored wheels.
5. Pick a **Style** (the country) and its **Track**, then set Teeth, Track Width, Scale and Track Slack.
6. Drive: **Pitch** is the throttle, **Roll** turns, **Brake** brakes. Roll alone turns the tank round one held track, or spins it on the spot with **Steering** set to Neutral.

| Style | Sprocket | Track | Guides |
|---|---|---|---|
| American | closed plate with a wavy edge | Double Guides: Sherman, rubber pads | two |
| | | Single Guide: the same with one guide | one |
| German | eight open spokes sloping in to a domed hub | Light: early Panzers | one |
| | | Heavy: Panther and Tiger | two |
| Czechoslovak | dished plate with round holes | steel links with trapezoid holes | one |

Tips
- With two guides the wheels run between them; with one guide use wheels in pairs with a gap for it.
- Very small wheels are too tight for the links. Try a smaller Scale.
- No drive? A message at the start of the flight names a sprocket that has no engine connected.

Found a bug? Open an issue with your `BepInEx/LogOutput.log` and, if you can, the craft.

## Details
- **Track Sprocket** (Wheels > Tracks): a drive sprocket. It has two connection points on its axle line: the mount at the inner end, which takes any normal part, and the engine point on the hub, which takes a drive shaft, gearbox or differential. The Brake input slows it, and the Turn input (Roll by default) slows the sprocket on the inside of the turn, so a differential speeds up the other one. Brake Torque sets how hard. Turning also gives the engine the throttle it needs, up to a track speed of 4 m/s, so Roll alone pivots the craft around the held track; Pitch and the engine's own throttle input drive it. A message at the start of a flight names a sprocket that no engine is connected to.

  **Edit Track** in its settings picks the wheels the track runs round. Clicking a wheel (Racing, Street or Offroad) puts it in the track or takes it out; clicking one of the four points on its rim makes the track touch it on that side. Without a picked point the track goes round the outside of the wheels and touches the others on their nearest side. A mirrored sprocket gets the mirrored wheels. **Remove Track** clears it.

  **Style** picks the country, which sets the sprocket: American, German or Czechoslovak. **Track** picks the links where there is a choice: Double or Single Guides for American, Light or Heavy for German. The German sprocket is fitted to each of its two tracks. The Czechoslovak link is a steel one with one pin, one guide in the middle and a slot near each end for the teeth, from the craft "Track Links!" by Diver. It is 130 mm long and 500 mm wide as standard, from 450 to 805 mm. A wider track moves the slots and the toothed rings apart together. It has 12 to 20 teeth, and its hinges bend back 30 degrees. It hangs in flatter curves than the American track and holds less slack. The German Light track is an open steel link with one guide, 120 mm long and 400 mm wide as standard. The German Heavy track is a broad steel link with two guides and weight-saving grooves, 150 mm long and 660 mm wide as standard, from 650 mm. A wider German Heavy track has more room between the guides. Both have one pin and 12 to 20 teeth. Tracks can be up to 805 mm wide.

  With the American style, Double Guides has two guides with the wheels between them, and Single Guide has one guide in the middle for wheels in pairs, which need a gap of more than 15 mm (at 100% scale) between them.

  Links are Sherman-style shoes and connectors on a 164 mm pitch, with their own three paint slots (metal, rubber, pins and connectors). They follow the wheels' suspension and turn with the sprocket. With double guides, wheels need to be under about 200 mm wide to fit between them, and about 280 mm or more across for the links to bend round them. In flight the wheels stand on the track, 70 mm above the ground. The links weigh nothing.

  Three sliders set the size of the sprocket and its track. **Teeth** (10 to 20, from 12 for German and Czechoslovak) changes the sprocket's diameter; the links keep their size. **Track Width** widens the links and the sprocket outside the guides, so the room for wheels stays the same. **Scale** (50% to 150%) enlarges the whole, that room and the smallest wheel included. The mount and drive shaft points, the sprocket's weight and the number of links follow.

  **Track Slack** adds up to 40 cm of track (at 100% scale). It hangs between the wheels, most in the longest gaps, and lies on any of the track's wheels under it. A little goes a long way: 5 cm lets a bare 4 m top run sag by about 25 cm.

  In flight the track does the driving, braking, turning and holding: its grip depends on the weight on it, its size and the ground (road or off road). The chosen wheels only carry the tank and turn with the track; their own traction, brakes and steering are off. **Turn** slows the inside track as much as the turn needs, down to a standstill at low speed, where the engine drives the other track in a lower gear, with at most the **Brake Torque**, and gives the power it takes there to the outside track. **Steering** sets what Turn does without throttle when the craft is nearly standing (under 7 km/h): Brake swings it round the held track, Neutral drives the tracks against each other and spins it on the spot, at up to about 50 degrees a second. With throttle, or faster, both turn the same way. Neutral needs a gearbox between the engine and the tracks and the same setting on every sprocket of that engine, and Turn alone then doesn't add throttle while the craft still rolls. An engine that drives a track gets a driver who lets the clutch in by how hard the tracks can pull and holds the revs while it slips, and its automatic gearbox shifts by the speed of the tracks.

A craft with one of these parts needs the mod to open.

## Build
`dotnet build Tracks/Tracks.csproj -c Release`

The project finds the game in its default Steam folder. Use `-p:GameDir=...` for another place. Copy `Tracks/bin/Release/netstandard2.1/Tracks.dll` to `BepInEx/plugins/Tracks/`.

## Models
Models are finished files inside the DLL. `tools/pack_model.py <model.obj> <out.mesh>` converts an OBJ exported from Blender; its materials `Paint1_...`, `Paint2_...`, `Paint3_...` become the part's paint slots in that order.

## Licence
Copyright (c) 2026 Jakniphe. All rights reserved. You may download and play with the mod, and share crafts, screenshots and videos made with it. Re-uploading it, changing it, or using its code or models elsewhere needs permission: open an issue to ask. Full terms are in [LICENSE](LICENSE).
