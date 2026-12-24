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
| American | toothed plate with a wavy opening, bolted onto a bowl-shaped hub | Double Guides: Sherman, rubber pads | two |
| | | Single Guide: the same with one guide | one |
| | | E8 Steel: M4A3E8, broad steel links with a zigzag ridge | one |
| German | eight open spokes sloping in to a domed hub | Light: early Panzers | one |
| | | Heavy: Panther and Tiger | two |
| Czechoslovak | dished plate with round holes | steel links with trapezoid holes | one |
| French | closed riveted disc with a bolted cap | Light: Somua S35 | one |
| | | Heavy: Char B1 (real size at Scale 140%) | two |
| | | Postwar: AMX-13, AMX-30, rubber pads | two |
| Russian | cast wheel with thick ribs and a big hub | Light: BT-2, flat plates, on a wheel with rollers | one |
| | | Light Notched: flat plates with notches for the teeth | one |
| | | Medium: cast waffle pattern, like the T-34 | one |
| | | Heavy: two ridged halves side by side with a hole between them | two |
| British, Ribbed | flat rim that steps down into a bowl | steel links with a round bar and five ribs, between the Universal Carrier, Crusader and Centurion | one |
| British, Infantry | the same, with teeth for the long links | long broad steel links with one flat shoe whose ends sweep up, in the manner of the Churchill | one |
| British, WWI | the same, with two teeth for each link that grip its hinge bar from both sides | flat bolted steel plates with a low ridge front and back, on two raised rails that carry the hinges, in the manner of the Mark I to V | none |

Tips
- With two guides the wheels run between them; with one guide use wheels in pairs with a gap for it.
- Very small wheels are too tight for the links. Try a smaller Scale.
- No drive? A message at the start of the flight names a sprocket that has no engine connected.

Found a bug? Open an issue with your `BepInEx/LogOutput.log` and, if you can, the craft.

## Details
- **Track Sprocket** (Wheels > Tracks): a drive sprocket. It has two connection points on its axle line: the mount at the inner end, which takes any normal part, and the engine point on the hub, which takes a drive shaft, gearbox or differential. The Brake input slows it, and the Turn input (Roll by default) slows the sprocket on the inside of the turn, so a differential speeds up the other one. Brake Torque sets how hard. Turning also gives the engine the throttle it needs, up to a track speed of 4 m/s, so Roll alone pivots the craft around the held track; Pitch and the engine's own throttle input drive it. A message at the start of a flight names a sprocket that no engine is connected to.

  **Edit Track** in its settings picks the wheels the track runs round. Clicking a wheel (Racing, Street or Offroad) puts it in the track or takes it out; clicking one of the four points on its rim makes the track touch it on that side. Without a picked point the track goes round the outside of the wheels and touches the others on their nearest side. A mirrored sprocket gets the mirrored wheels. **Remove Track** clears it.

  **Style** picks the country, which sets the sprocket: American, German, Czechoslovak, French, Russian or British. **Track** picks the links where there is a choice: Double Guides, Single Guide or E8 Steel for American, Light or Heavy for German, Light, Heavy or Postwar for French, Light, Light Notched, Medium or Heavy for Russian, Ribbed, Infantry or WWI for British. The German sprocket is fitted to each of its two tracks. The Czechoslovak link is a steel one with one pin, one guide in the middle and a slot near each end for the teeth, from the craft "Track Links!" by Diver. It is 130 mm long and 500 mm wide as standard, from 450 to 805 mm. A wider track moves the slots and the toothed rings apart together. It has 12 to 20 teeth, and its hinges bend back 30 degrees. It hangs in flatter curves than the American track and holds less slack. The German Light track is an open steel link with one guide, 120 mm long and 400 mm wide as standard. The German Heavy track is a broad steel link with two guides and weight-saving grooves, 150 mm long and 660 mm wide as standard, from 650 mm. Both have one pin and 12 to 20 teeth. Tracks can be up to 805 mm wide.

  The French sprocket is fitted to each of its three tracks, with 12 to 20 teeth. All three links have one pin and can be as narrow as 350 mm. Light: 105 mm long, 360 mm wide as standard, with one rib that zigzags from edge to edge over the knuckles and one guide. Heavy: 150 mm long, 410 mm wide as standard with a 25 mm tab on each end, with a broad rounded ridge the sprocket's teeth reach up into, and two guides. Postwar: 145 mm long, 400 mm wide as standard, with a rubber pad between two steel bars, which has a paint slot of its own, and two guides.

  All four Russian tracks are steel with one pin. Every link has one guide in the middle, or two on the Heavy. Light: flat plates 255 mm long and 260 mm wide as standard, from 240 mm; its wheel has 5 to 20 rollers between two rims, which push the guides. The other three have a wheel with 10 to 20 teeth. Light Notched: flat plates 172 mm long and 372 mm wide as standard, from 350 mm, with a notch in each side for the teeth. Medium: 172 mm long and 500 mm wide as standard, from 450 mm. Heavy: 160 mm long and 650 mm wide, the narrowest it gets. Long links need big wheels: at 100% scale at least about 30 cm across for Light and 24 cm for the others. On wheels other than the drive wheel the links lie flat and the hinges stand out as corners.

  The British Ribbed track is steel with one pin and one guide on every link, 122 mm long and 440 mm wide as standard, from 420 mm. A round bar runs all the way across each link and past the hinges on both sides. Its sprocket has 10 to 20 teeth. The British Infantry track has the same wheel with teeth to suit its long links: 211 mm long and 560 mm wide as standard, from 540 mm, with 8 to 20 teeth. The British WWI track has flat plates without guides: 190 mm long and 520 mm wide as standard, from 460 mm. The wheels run on its two rails, 50 mm wide and 208 mm apart at the standard width, which move apart on a wider track. Its **Teeth** setting (8 to 20) counts the links that go round the sprocket. It bends back only 12 degrees, so it hangs in flat curves and holds little slack.

  With the American style, Double Guides has two guides with the wheels between them, and Single Guide has one guide in the middle for wheels in pairs, which need a gap of more than 15 mm (at 100% scale) between them. E8 Steel is the broad all-steel track of the M4A3E8: each link is a plate in two halves with a zigzag ridge, held by a link at each end and one in the middle, which carries the guide. It is 585 mm wide as standard, needs a gap of more than 20 mm between the wheels, and sounds like bare steel.

  Links are Sherman-style shoes and connectors on a 147 mm pitch, with their own three paint slots (metal, rubber, pins and connectors). They follow the wheels' suspension and turn with the sprocket. With double guides, wheels need to be under about 200 mm wide to fit between them, and about 280 mm or more across for the links to bend round them. In flight the wheels stand on the track, 58 mm above the ground. The track weighs what its links' steel and rubber weigh; the sprocket carries that weight, balanced at the middle of the track.

  Three sliders set the size of the sprocket and its track. **Teeth** (10 to 20 for American, Russian and British Ribbed, 8 to 20 for British Infantry and WWI, 12 to 20 for the others; **Rollers**, 5 to 20, for Russian Light) changes the sprocket's diameter; the links keep their size. **Track Width** widens the links and the sprocket. The extra width is shared between a link's blocks, knuckles and gaps, so its pattern stays even and the room for wheels beside or between the guides grows; guides and tooth holes keep their size, and the toothed rings follow the holes. **Scale** (50% to 150%) enlarges the whole, that room and the smallest wheel included. The readings of the other sliders are the sizes at that scale. The mount and drive shaft points, the sprocket's weight and the number of links follow.

  **Track Slack** adds up to 40 cm of track (at 100% scale). It hangs between the wheels, most in the longest gaps, and lies on any of the track's wheels under it. A little goes a long way: 5 cm lets a bare 4 m top run sag by about 25 cm. While driving, the slack moves: the side the sprocket pulls on goes tight and the rest gathers on the other, and hanging track bounces over bumps. This is only for looks.

  In flight the track does the driving, braking, turning and holding: its grip depends on the weight on it, its size and the ground (road or off road). The chosen wheels only carry the tank and turn with the track; their own traction, brakes and steering are off. **Turn** slows the inside track as much as the turn needs, with a steering brake that is strong enough whatever Brake Torque says, down to a standstill at low speed, where the engine drives the other track in a lower gear, and gives the power it takes there to the outside track. **Steering** sets what Turn does without throttle when the craft is nearly standing (under 7 km/h): Brake swings it round the held track, Neutral drives the tracks against each other and spins it on the spot, at up to about 50 degrees a second. With throttle, or faster, both turn the same way. Neutral needs a gearbox between the engine and the tracks and the same setting on every sprocket of that engine, and Turn alone then doesn't add throttle while the craft still rolls. An engine that drives a track gets a driver who lets the clutch in by how hard the tracks can pull and holds the revs while it slips, and its automatic gearbox shifts by the speed of the tracks.

  Tracks clatter faster with speed, and scrape and squeal when they slide over the ground, as in a turn with one track held or on the spot. Tracks with rubber pads sound softer than bare steel ones and grind more than they squeal, soft ground dampens the squeal, and heavier tanks are louder. The wheels on the track keep their own sounds.

A craft with one of these parts needs the mod to open.

## Build
`dotnet build Tracks/Tracks.csproj -c Release`

The project finds the game in its default Steam folder. Use `-p:GameDir=...` for another place. Copy `Tracks/bin/Release/netstandard2.1/Tracks.dll` to `BepInEx/plugins/Tracks/`.

## Models
Models are finished files inside the DLL. `tools/pack_model.py <model.obj> <out.mesh>` converts an OBJ exported from Blender; its materials `Paint1_...`, `Paint2_...`, `Paint3_...` become the part's paint slots in that order.

## Sounds
Sounds are loops inside the DLL: WAV, one channel, 16 bits, 24 kHz. The rubber scrape is generated, and so is the steel squeal, with the ringing tones and some of the scraping of an [iron weight](https://freesound.org/s/545562/). The rest are cut from recordings. All recordings are Creative Commons 0, from freesound.org: [71738](https://freesound.org/s/71738/), [121531](https://freesound.org/s/121531/), [329800](https://freesound.org/s/329800/), [407296](https://freesound.org/s/407296/), [637500](https://freesound.org/s/637500/) and [703149](https://freesound.org/s/703149/).

## Licence
Copyright (c) 2026 Jakniphe. All rights reserved. You may download and play with the mod, and share crafts, screenshots and videos made with it. Re-uploading it, changing it, or using its code or models elsewhere needs permission: open an issue to ask. Full terms are in [LICENSE](LICENSE).
