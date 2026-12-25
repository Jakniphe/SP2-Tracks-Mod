# Tracks for SimplePlanes 2 (Early Access)

Working tank tracks for SimplePlanes 2: drive sprockets with links that run round your wheels, tank steering, four tank suspensions and a transmission made for tanks.

**This mod is in early access.** Expect bugs, and things may change between versions. Multiplayer is untested. Keep a copy of any craft you care about. A craft with a Track Sprocket needs the mod to open.

## Install
1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (Windows x64) into the SimplePlanes 2 folder and start the game once.
2. Download the zip from the [Releases](../../releases) page and unpack it into the same folder. The mod ends up at `BepInEx/plugins/Tracks/Tracks.dll`.
3. Start the game.

To remove it, delete `BepInEx/plugins/Tracks`.

## How to use
1. Build a hull with an engine and road wheels (Racing, Street or Offroad) down each side. For suspension, bolt **VVSS**, **HVSS** or **Leaf Spring Bogies** (Wheels > Tracks) to the hull and put a wheel on each of their wheel points, or use **Churchill Bogies**, which come with their own wheels. See [Lining up bogies and wheels](#lining-up-bogies-and-wheels).
2. Add a **Track Sprocket** (Wheels > Tracks) to each side, in line with the wheels. The inner end mounts to the hull.
3. Give the sprockets power. The quick way: put a **Tank Transmission** (Engines) on the engine, set its Top Speed, and pick it as **Magic Engine** in the settings of the sprockets on both sides. Or connect the engine to the point on the sprocket's hub with drive shafts, through a gearbox and a differential.
4. Select a sprocket, press **Edit Track** and click the wheels the track should run round. Click a point on a wheel's rim to make the track touch it on that side. Wheels on one axle, as on both sides of the HVSS bogie, are picked together with one click. Wheels you don't pick stay ordinary wheels, for half-tracks. A mirrored sprocket gets the mirrored wheels.
5. Pick a **Style** (the country) and its **Track** (and **Guides** for American Rubber and British Ribbed), then set Teeth, Track Width, Stand-off, Scale and Track Slack.
6. Drive: **Pitch** is the throttle, **Roll** turns, **Brake** brakes. Roll alone turns the tank round one held track, or spins it on the spot with **Steering** set to Neutral. **Turn Speed** (10 to 90° a second) is how fast it turns with Roll all the way on, as far as the engine's power and the ground's grip allow.

## Lining up bogies and wheels
The middle of every wheel, or of a pair side by side, belongs under the middle of the track. The mod's parts do that by themselves when their settings match.

1. **Use one flat hull side.** Put the sprocket and all bogies of a side on the same flat wall. Their back plates lie on it.
2. **Set up the sprocket first:** Style, Track, Scale, Track Width and Stand-off.
3. **Copy two numbers to every bogie:** the Track Width and Stand-off that the sprocket shows. Their wheels are then under the middle of the track. Do it again when you change the sprocket.
4. **Is the bogie too wide for the track?** Then its Track Width stops at the least it can have: at 100% Size that is 30 cm for Leaf Spring, 36.6 cm for VVSS with the standard Wheel Gap and 52 cm for HVSS. Leave the bogie's Stand-off at 0 and give the sprocket half the difference as Stand-off. Example: HVSS (52 cm) with a 40 cm track needs 6 cm on the sprocket.
5. **Put the wheels on.** Drop a wheel on each wheel point of the bogie. It moves to its place by itself. Then make room for it: Wheel Gap on the VVSS, Wheel Width on the Leaf Spring Bogie.
6. **Keep the bogies of a side at the same height**, so that all road wheels touch the ground together, and far enough apart that the wheels don't touch. Mount the sprocket and the wheel at the other end of the track higher than the road wheels.
7. **Check with Edit Track.** Wheels that line up get a ring, white when they are not in the track and blue when they are. The other parts are hidden. A wheel without a ring is too far to the side or stands at an angle.

Things to know
- **Churchill Bogies** need no numbers. They come with their wheels: click those in Edit Track, and the bogie lines itself up. If Edit Track says that a bogie is too far out, give the sprocket that much more Stand-off.
- **Wheels without a bogie:** the middle of the track is half the Track Width, plus 1.2 cm, plus the Stand-off away from the hull. Move the wheels there, or change the sprocket's Stand-off until the track is over them.
- **A ring only means that the wheel is under the track**, not that it is in the middle. Look from the front to see whether it runs clear of the guides.
- **Scale above 100%:** give the sprocket and the bogies a Stand-off of at least 2.5 cm. With less, the sprocket of a big track stands up to 2.4 cm further out than the bogies.
- **Guides:** with two rows, one wheel runs between them. With one row, use two wheels side by side with a gap for it, as on the HVSS Bogie.

## Styles and tracks
| Style | Sprocket | Track | Guides |
|---|---|---|---|
| American | toothed plate with a wavy opening, bolted onto a bowl-shaped hub | Rubber: Sherman, rubber pads | two, or one with **Guides** on Single |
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
| British, Ribbed with Rail guides | the same, with longer teeth | the ribbed link as a flat plate that hangs from two tall rails | none |
| British, Infantry | the same, with teeth for the long links | long broad steel links with one flat shoe whose ends sweep up, in the manner of the Churchill | one |
| British, WWI | the same, with two teeth for each link that grip its hinge bar from both sides | flat bolted steel plates with a low ridge front and back, on two raised rails that carry the hinges, in the manner of the Mark I to V | none |

Tips
- With two guides the wheels run between them; with one guide use wheels in pairs with a gap for it.
- Very small wheels are too tight for the links. Try a smaller Scale.
- Use Scale for a giant tank. In the designer's XML properties, `scale` of a sprocket or bogie is the same number as its Scale or Size setting, and goes up to 1000%. The part stays on the hull. One scaled in the craft file itself takes that over when the craft loads.
- No drive? A message at the start of the flight names a sprocket that has no engine connected.

Found a bug? Open an issue with your `BepInEx/LogOutput.log` and, if you can, the craft.

## Details
- **Tank Transmission** (Engines, below Transmission): a transmission for tanks, 35% larger than a regular one on the same engine and heavier to match. It works out its gears from the Top Speed you pick, the engine's power and revs, the sprocket and the craft's weight, and picks the gears by what the ground takes: it goes up by at most two gears at once, shifts down for hills and doesn't shift up in turns. The ratio moves smoothly from one gear to the next while the engine eases off. In first gear and reverse it drives lower for steep hills and standing turns, and when the tank hangs on something and its tracks stand still.
  - *Gears* (1 to 10), *Driving Style* (Pull, Balanced, Speed), *Shifting* (Automatic, or Manual with the Manual Shift input), *Shift Feel* (smooth to a firm kick).
  - *Gear Setup* Custom: your own ratios, final ratio and shift RPMs, starting from the automatic ones.
  - *Driving Band* input (Shifting on Automatic): takes any expression; -1 keeps the revs high for pull, 1 keeps them low.
  - *Tactical Idle* (gas turbines): keeps the turbine spinning with the throttle closed, so that its power is there sooner. The transmission takes turbine revs without a gearbox in between.
  - Regular transmissions work as in the game, without help on hills or in standing turns.
- **Track Sprocket** (Wheels > Tracks): a drive sprocket. It has two connection points on its axle line: the mount at the inner end, which takes any normal part, and the engine point on the hub, which takes a drive shaft, gearbox or differential. Instead of a shaft, **Magic Engine** takes the power straight from a transmission, gearbox or engine: pick the same one for the sprockets on both sides, and they share its pull as with a differential. A sprocket with a drive shaft on its hub uses that instead. The Brake input slows the sprocket, and **Brake Torque** sets how hard. The Turn input (Roll by default) slows the sprocket on the inside of the turn, with a brake of its own. Turning also gives the engine the throttle it needs, up to a track speed of 4 m/s, so Roll alone pivots the craft around the held track; Pitch and the engine's own throttle input drive it. A message at the start of a flight names a sprocket that no engine is connected to.

  **Edit Track** in its settings picks the wheels the track runs round. Clicking a wheel (Racing, Street or Offroad) puts it in the track or takes it out; clicking one of the four points on its rim makes the track touch it on that side. Without a picked point the track goes round the outside of the wheels and touches the others on their nearest side. A mirrored sprocket gets the mirrored wheels. **Remove Track** clears it.

  **Style** picks the country, which sets the sprocket: American, German, Czechoslovak, French, Russian or British. **Track** picks the links where there is a choice: Rubber or E8 Steel for American, Light or Heavy for German, Light, Heavy or Postwar for French, Light, Light Notched, Medium or Heavy for Russian, Ribbed, Infantry or WWI for British. British Ribbed also has **Guides**: Single, or Rail for the Churchill Bogie. The German sprocket is fitted to each of its two tracks. The Czechoslovak link is a steel one with one pin, one guide in the middle and a slot near each end for the teeth, from the craft "Track Links!" by Diver. It is 130 mm long and 500 mm wide as standard, from 450 mm. A wider track moves the slots and the toothed rings apart together. It has 12 to 20 teeth, and its hinges bend back 30 degrees. It hangs in flatter curves than the American track and holds less slack. The German Light track is an open steel link with one guide, 120 mm long and 400 mm wide as standard. The German Heavy track is a broad steel link with two guides and weight-saving grooves, 150 mm long and 660 mm wide as standard, from 650 mm. Both have one pin and 12 to 20 teeth.

  The French sprocket is fitted to each of its three tracks, with 12 to 20 teeth. All three links have one pin and can be as narrow as 350 mm. Light: 105 mm long, 360 mm wide as standard, with one rib that zigzags from edge to edge over the knuckles and one guide. Heavy: 150 mm long, 410 mm wide as standard with a 25 mm tab on each end, with a broad rounded ridge the sprocket's teeth reach up into, and two guides. Postwar: 145 mm long, 400 mm wide as standard, with a rubber pad between two steel bars, which has a paint slot of its own, and two guides.

  All four Russian tracks are steel with one pin. Every link has one guide in the middle, or two on the Heavy. Light: flat plates 255 mm long and 260 mm wide as standard, from 240 mm; its wheel has 5 to 20 rollers between two rims, which push the guides. The other three have a wheel with 10 to 20 teeth. Light Notched: flat plates 172 mm long and 370 mm wide as standard, from 350 mm, with a notch in each side for the teeth. Medium: 172 mm long and 500 mm wide as standard, from 450 mm. Heavy: 160 mm long and 650 mm wide, the narrowest it gets. Long links need big wheels: at 100% scale at least about 30 cm across for Light and 24 cm for the others. On wheels other than the drive wheel the links lie flat and the hinges stand out as corners.

  The British Ribbed track is steel with one pin and one guide on every link, 122 mm long and 440 mm wide as standard, from 420 mm. A round bar runs all the way across each link and past the hinges on both sides. Its sprocket has 10 to 20 teeth. With Rail guides it is a flat plate without knuckles that hangs from two rails, 30 mm wide and 116 mm apart at the standard width, which carry the hinges; its sprocket's teeth reach further out. The British Infantry track has the same wheel with teeth to suit its long links: 211 mm long and 560 mm wide as standard, from 540 mm, with 8 to 20 teeth. The British WWI track has flat plates without guides: 190 mm long and 520 mm wide as standard, from 460 mm. The wheels run on its two rails, 50 mm wide and 208 mm apart at the standard width, which move apart on a wider track. Its **Teeth** setting (8 to 20) counts the links that go round the sprocket. It bends back only 12 degrees, so it hangs in flat curves and holds little slack.

  American Rubber has a **Guides** button: Double has two guides with the wheels between them, and Single has one guide in the middle for wheels in pairs, which need a gap of more than 15 mm (at 100% scale) between them. E8 Steel is the broad all-steel track of the M4A3E8: each link is a plate in two halves with a zigzag ridge, held by a link at each end and one in the middle, which carries the guide. It is 585 mm wide as standard, needs a gap of more than 20 mm between the wheels, and sounds like bare steel.

  American Rubber links are Sherman-style shoes and connectors on a 147 mm pitch, 405 mm wide as standard, from 385 mm, with their own three paint slots (metal, rubber, pins and connectors). With double guides, wheels need to be under about 200 mm wide to fit between them, and about 280 mm or more across for the links to bend round them. In flight the wheels stand on this track 58 mm above the ground.

  The links of every track follow the wheels' suspension and turn with the sprocket. The track weighs what its links' steel and rubber weigh; the sprocket carries that weight, balanced at the middle of the track, except for the part that lies on the ground.

  Three sliders set the size of the sprocket and its track. **Teeth** (10 to 20 for American, Russian and British Ribbed, 8 to 20 for British Infantry and WWI, 12 to 20 for the others; **Rollers**, 5 to 20, for Russian Light) changes the sprocket's diameter; the links keep their size. **Track Width** widens the links and the sprocket. The extra width is shared between a link's blocks, knuckles and gaps, so its pattern stays even and the room for wheels beside or between the guides grows; guides and tooth holes keep their size, and the toothed rings follow the holes. **Scale** (50% to 300%) enlarges the whole, that room and the smallest wheel included. The readings of the other sliders are the sizes at that scale. The mount and drive shaft points, the sprocket's weight and the number of links follow. Once wheels are picked, the track stays in line with them at another Scale: Stand-off changes by itself, from 0 to 30 cm.

  Every track can be up to 1 m wide, in steps of 0.5 cm. **Stand-off** (0 to 30 cm) pushes the sprocket and its track further out from the hull; the flange behind it stays on the hull, and so it does when the width or scale changes. The bogies have the same setting: with the same Track Width and Stand-off as the sprocket, their wheels stand under the middle of the track.

  **Track Slack** adds up to 40 cm of track (at 100% scale). It hangs between the wheels, most in the longest gaps, and lies on any of the track's wheels under it. A little goes a long way: 5 cm lets a bare 4 m top run sag by about 25 cm. While driving, the slack moves: the side the sprocket pulls on goes tight and the rest gathers on the other, and hanging track bounces over bumps. This is only for looks.

  In flight the track does the driving, braking, turning and holding: its grip depends on the weight on it, its size and the ground (road or off road). The chosen wheels only carry the tank and turn with the track; their own traction, brakes and steering are off. **Turn** slows the inside track as much as the turn needs, with a steering brake that is strong enough whatever Brake Torque says, down to a standstill at low speed, where a Tank Transmission drives the other track in a lower gear, and gives the power it takes there to the outside track. **Steering** sets what Turn does without throttle when the craft is nearly standing (under 7 km/h): Brake swings it round the held track, Neutral drives the tracks against each other and spins it on the spot, at up to the **Turn Speed** (10 to 90 degrees a second). With throttle, or faster, both turn the same way. Neutral needs a gearbox between the engine and the tracks and the same setting on every sprocket of that engine, and Turn alone then doesn't add throttle while the craft still rolls. With a Tank Transmission, the clutch comes in by how hard the tracks can pull and the engine holds its revs while it slips. On a hill it drives in a gear that can pull the tank up, lower than first gear if need be. A regular transmission shifts and starts off as in the game. Between the wheels the track gives way to the ground and carries the vehicle there too: it uses up its slack first, then it is tight and lifts. Road wheels close together take that load off it; a heavy vehicle on two wheels far apart is hard to drive over a ridge.

  Tracks clatter faster with speed, and scrape and squeal when they slide over the ground, as in a turn with one track held or on the spot. Tracks with rubber pads sound softer than bare steel ones and grind more than they squeal, soft ground dampens the squeal, and heavier tanks are louder. The wheels on the track keep their own sounds.

All bogies lie with their back plate flat on the hull where they are dropped. **Track Width** and **Stand-off** push the bogie and its wheels out from there, Stand-off up to 30 cm further, and the plate stays on the hull. On a track too narrow for a bogie, the bogie shows the least width it can have; give the sprocket some Stand-off to match. In the designer a bogie is clicked by its visible shape, the return roller included.

- **VVSS Bogie** (Wheels > Tracks): the Sherman's suspension for two wheels. Its inner side or its top mounts to the hull, and each axle takes a Racing, Street or Offroad wheel, whose tyre goes to the middle between the arms. The arms, levers, spring seat and volute springs move with the wheels. **Wheel Spacing** sets the distance between the wheels, 62 to 95 cm at 100% size; longer arms also have more travel. **Wheel Gap** is the room between the arms for the width of a wheel, 17 to 50 cm. **Return Roller** puts a roller on top that holds the track up on its way back. It works with whichever track runs under the bogie's wheels, with nothing to select.

- **HVSS Bogie** (Wheels > Tracks): the suspension of the M4A3E8, for four wheels, one on each side of both arms. The track's guides run in the 7 cm between them, so it suits tracks with one row of guides, such as E8 Steel or American Rubber with Guides on Single. Its inner side mounts to the hull. The springs lie in rubber sleeves between the arms, with a damper above them. The damper, its rod, the pins, the bolts and the sleeves each have their own paint slot.

- **Leaf Spring Bogie** (Wheels > Tracks): the suspension of the Panzer 38(t), for two big wheels, one on each axle. Both wheels share one leaf spring. Its clamp rocks on a pin, so with both wheels on the ground they press on it equally hard. A bolted rubber stop above each arm marks the end of its travel. **Wheel Spacing** sets the distance between the wheels, 78 to 102 cm at 100% size. **Wheel Width** is the room for a wheel beside the arms. **Leaves** (4 to 15) sets how many leaves the spring has: more leaves make it stiffer, and 14 is twice as stiff as the standard 7. Above 10 they get thinner, so the stack stays as high as with 10. **Load** thickens the arms and leaves for heavier tanks: 0% suits about 1.2 tonnes on each wheel, 100% about 2.5 tonnes. The bracket, arms, clamp, pins, spring and rubber each have their own paint slot.

- **Churchill Bogie** (Wheels > Tracks): one axle on a swinging arm with nested coil springs over it, as on the Churchill. It comes with its own pair of steel wheels with a tall flange on the outer side, which run on the rails of the British WWI track, or of the Ribbed one with Rail guides. On other tracks and on the ground they roll on the edges of their flanges. **Wheel Size** goes from 20 to 30 cm. Once its wheels are in a track (Edit Track), the bogie fits itself to it: the wheels take the width and place of the rails, or a place clear of the guides on a track without them, and it reaches out from the hull as far as the track does, whatever the sprocket's Stand-off is. Track Width and Stand-off are then hidden. Edit Track says so when a bogie is too far out or too big for the track. Set its Size to the track's Scale. In a row they fit about 46 cm apart. **Arm Direction** turns the arm round, and a mirrored bogie does so by itself. In Edit Track, click its wheels as any other.

  On the VVSS and HVSS bogies each wheel has its own spring, as on the Double Wishbone. On all bogies, in the designer the arms hang down, and on the ground they rise under the craft's weight. The bogies don't pass on engine power: the wheels are turned by the track or roll freely. **Track Width** moves the wheels away from the hull: set it and Stand-off to what the sprocket shows, and both fit the same side of the hull. **Size** (50% to 150%) enlarges the bogie but not its wheels. Connected wheels move along with these settings. **Stiffness** and **Damper** work as on the game's own suspensions; the springs are fitted to the craft's weight.

A craft with one of these parts needs the mod to open.

## Build
`dotnet build Tracks/Tracks.csproj -c Release`

The project finds the game in its default Steam folder. Use `-p:GameDir=...` for another place. Copy `Tracks/bin/Release/netstandard2.1/Tracks.dll` to `BepInEx/plugins/Tracks/`.

## Models
Models are finished files inside the DLL. `tools/pack_model.py <model.obj> <out.mesh>` converts an OBJ exported from Blender; its materials `Paint1_...`, `Paint2_...`, `Paint3_...` become the part's paint slots in that order. Names given after the output file are slots the model gets even when it has nothing in them.

## Sounds
Sounds are loops inside the DLL: WAV, one channel, 16 bits, 24 kHz. The rubber scrape is generated, and so is the steel squeal, with the ringing tones and some of the scraping of an [iron weight](https://freesound.org/s/545562/). The rest are cut from recordings. All recordings are Creative Commons 0, from freesound.org: [71738](https://freesound.org/s/71738/), [121531](https://freesound.org/s/121531/), [329800](https://freesound.org/s/329800/), [407296](https://freesound.org/s/407296/), [637500](https://freesound.org/s/637500/) and [703149](https://freesound.org/s/703149/).

## Licence
Copyright (c) 2026 Jakniphe. All rights reserved. You may download and play with the mod, and share crafts, screenshots and videos made with it. Re-uploading it, changing it, or using its code or models elsewhere needs permission: open an issue to ask. Full terms are in [LICENSE](LICENSE).
