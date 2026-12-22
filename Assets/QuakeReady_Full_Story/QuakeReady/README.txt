QuakeReady - Group 17 - three games in one story (Unity 6, URP or Built-in)

INSTALL (the full package: QuakeReady_FullGame_v8.zip)
1. Unity Hub: install Unity 6.3 LTS (6000.3.x) and make a NEW project with the template "Universal 3D" (URP).
2. Unzip. Copy the two folders inside the zip's "Assets" folder into the "Assets" folder of the new project:
     QuakeReady_Full_Story   the scripts, shaders and builders (this README is in it)
     QuakeReady              scanned textures and plants (Megascans, Textures) and the 7 characters (Models, about 320 MB)
3. Wait until Unity has imported everything and compiled (no red errors in the Console). The characters take a few minutes.
4. Menu:  Tools > QuakeReady > Build FULL GAME (Act 1 + 2 + 3)
   -> builds the scenes in Assets/QuakeReady/Scenes and puts them in the Build Settings. Always rebuild after an update.
   The first build also sets up the characters (it takes their pictures out of the .fbx files): give it a minute.
5. Menu:  Tools > QuakeReady > Play FULL GAME (starts with Act 1).
   If Unity asks "Enable the new Input System?" click Yes (Unity restarts once).
   If a character is plain white or people are blocks: run step 4 once more.
UPDATE an older copy: delete the old folder Assets/QuakeReady_Full_Story first (keep Assets/QuakeReady), then copy the new one.
   Keep only ONE copy of these scripts in the project, or Unity reports "already defines" errors.
The game also works without the folder Assets/QuakeReady (then people are simple block figures and walls have plain colours).

GRAPHICS (all made in code, no model files - like the tech demo)
  - QRNature.cs: trees with a bent trunk and real branches. A crown is NOT a ball: it is many thin branches with
    hundreds of small twigs of leaves all through it (you see the sky between them); pines have three rings of
    boughs on every layer. The bark has relief. Grass with dry blades and seed stalks, flowers with petals, hills
    around every outdoor scene.  QRCampus.cs puts trees, a lawn, rocks and hills around the school (Act 1).
  - QRVillage.cs (Act 3): a hamlet of timber houses on stone footings: boards, beams, shingle roofs, chimneys with
    smoke, doors that stand open (you can walk in: table, stools, bed, hearth), windows with shutters, lanterns that
    flicker, a well with a roof and a bucket, fences, barrels, crates, firewood. Every board and beam is its own
    piece: Explosion, Tornado and Singularity take a house apart.
  - Fire: the flames are pictures of real-looking fire that lick upward (Textures/Fire_Sheet.png, 16 pictures),
    with smoke, flying sparks and light that trembles on the ground.
  - QRDamage.cs (Act 1 + Act 2): what the earthquake breaks. Heaps of broken concrete (a Megascans scan with loose
    pieces and steel bars), holes in the ceiling with hanging panels, bent rails and loose cables, a broken water
    pipe that drips into a puddle, cracks, fallen plaster. In Act 1 it appears piece by piece while the ground
    shakes (QRQuakeDebris.cs); in Act 2 it is there from the start. It never blocks the way out.
  - Walls inside the school: old painted plaster with relief (hairline cracks, damp patches), a painted lower
    wall whose paint is chipped and dirty near the floor, a rail and a baseboard. After the earthquake: dirt at the
    foot of the walls, brown water streaks under the ceiling, big places where the plaster came down and the bricks
    show, dust and grit on the floors. The emergency lamps are less red, so the walls are not pink.
  - The 7 spells (IsekaiSpells.cs + QRMagic.cs) are drawn by shaders, in the manner of the open-source web game
    "Small Magic" by @blendi (MIT licence, https://patch.gg/play/blendi/small-magic). Its techniques were rewritten
    for Unity URP in the folder Shaders (see the credit at the top of QRMagic.hlsl):
      QRSigil     the circle of runes of a spell: written from the rim inward by a bright point, its parts turn against
                  one another. In the sky (Explosion: six circles one above another; Tornado: three rings), on the ground
                  (the seal of every spell), and in front of the crystal of the staff while a spell is cast.
      QRTongue    flames with a body, painted flat in three tones: burning grass, burning trees, where a fire ball hits.
      QRBillow    the body of an explosion: about 80 round billows that roll over and cool from white to a dark crust
                  with fire in its cracks, then to smoke.   QRFireball: the glowing ball inside them.
      QRHoleDisc  the disc that turns round the black hole (white, gold, rose, violet).   QRHoleLens: the hole itself,
                  black, with a thin bright ring; what is behind it is seen bent round it.
      QRFunnel    the tornado, worked out through its whole depth; over burning grass it becomes a pillar of fire.
      QRLid       the dark cloud that winds itself up over the tornado.   QRStrike: the stroke of lightning.
      QRStream    what pours from the staff (Frost, Growth, the tether of the Singularity).
      QRScreen    the instant an explosion lands the picture is black and white; as the black hole shuts it is drawn in.
    Fire: a ball that leaves small flames behind, a burst of billows where it hits.   Frost: poured from the staff,
    the frost widens with the seal, then ice in three rings.   Thunder: two circles in the sky, the stroke through them.
    Growth: poured, ribbons of green light rise.   Explosion: gathered for 2.8 s, a spark falls through the circles.
    Singularity: held for 5.5 s, shuts, then throws out a ring.   Tornado: gathers, lightning, the funnel comes down.
    Bending the picture (lens, ink) needs "Opaque Texture" in the URP asset: the game turns it on by itself when it starts.
  - Shaders: QRLeaves (leaves, wind, soft light), QRGrass (meadow), QRSky (clouds + far mountains),
    QRAdditive (glow of the spells), QRRim (shells of light), and the spell shaders above.
    If one of them shows an error in the Console, the game still runs: that part of a spell is left out or drawn the old way.
  - People: put Mixamo characters (FBX for Unity, With Skin) into Assets/QuakeReady/Models and build again.
    The files Remy_Idle, Amy_Walking, Bryce_Idle, Megan_Idle, Lewis_Idle are used like this: Amy -> Amy, Mr. Lin -> Remy,
    Wei -> Bryce, Mr. Wu -> Lewis, everybody else takes turns (QuakeReadyModels.cs).
  - Act 1 classroom: real windows (the sun shines in, you see the trees), green lower walls, notice board, cabinets,
    clock, ceiling fans, desks with books and chairs. People have smooth bodies, faces and hair (QuakeReadyBuilder.Person).
  - Act 3: spell icons (IsekaiIcons.cs), a bent staff with a crook, magic circles with runes, flames with a body and a
    glow, a tornado funnel, a black hole with glowing discs and lightning, smoke that climbs after an explosion.
  - QRLook.cs adds bloom, tone mapping, stronger colours, vignette, anti-aliasing and soft lamp shadows in every scene (URP).
  - For real human characters use Mixamo (see below). Scanned rocks / ground textures: Quixel Megascans (free on fab.com).
  - The builders switch off "Asynchronous Shader Compilation" (Project Settings > Editor), so nothing is drawn
    light blue while Unity is still compiling a shader. The first start of a scene can take a few seconds longer.

SCANNED ASSETS AND PICTURES (optional; QuakeReady_Assets.zip has both folders, unzip it into  Assets/QuakeReady)
  Assets/QuakeReady/Megascans  (Quixel Megascans, free on fab.com): ground, a twig of real leaves (and one in
  blossom), grass clumps, tundra grass, boxwood bushes, a group of beach rocks, a heap of cement rubble.
  Assets/QuakeReady/Textures   (painted for this game by a script): boards, beams, shingles, a stone wall, concrete,
  a ceiling panel, cracks, fallen plaster, stains, old wall paint, dirt, water streaks, the fire and smoke sheets.
  When the folders are there the builders use them by themselves (Editor/QRMegascans.cs + ScriptsStory/QRScans.cs).
  Without them the game still works: everything is made in code as before (plain colours, simple flames).
  Not used: the Megascans TREES and SHRUBS that were downloaded as ".usd" - those files hold only the shape, in a
  format Unity cannot read without an extra package, and no pictures. Download them again as FBX (with textures)
  and they can be used.

YUAN ZE UNIVERSITY (Act 1, outside)
  The classroom is on the first floor of a five-floor building. Around the sports field: the Library with its big
  portal, glass box and wide steps, the round Administration tower, teaching buildings, a paved plaza with trees in
  blossom, the name stone, lamps, benches, a basketball court and the red running track (QuakeReadyBuilder.YzuCampus).

SELF TEST (optional)
  Tools > QuakeReady > Self Test  builds the scenes, plays every act by itself and saves screenshots + log.txt
  in the folder <project>/QRTest. In its part "walk" a robot walks the whole way out of the school (Act 1) with the
  player's keys, does every job and takes cover in every aftershock: the log shows the time it needed on every floor. Nothing else in the game needs Editor/QRSelfTest.cs; you can delete that file.

THE STORY
  Act 1  ESCAPE (15:00)        Earthquake in class on the 10TH FLOOR: Drop, Cover, Hold On, then walk down nine floors
                               to the assembly point. Win = "MISSION COMPLETE".  0 hearts or time up = the way out
                               collapses -> Act 2.  A perfect run takes about 6 minutes, a first run 8 to 11.
                               The two stairs (east and west) are blocked in turn, so every floor is a corridor to cross:
                                 9F  smoke (crawl under it), big aftershock 1 (E at the table: get under it)
                                 8F  fire: take the extinguisher from the wall, hold E to put it out
                                 7F  dark; a live cable: switch off the power at the breaker box; aftershock 2 (inner wall)
                                 6F  gas leak: close the red valve; the ceiling came down: crawl under it (hold C)
                                 5F  rubble (hold E), Kai under a locker (lift it, +100), aftershock 3, rubble
                                 4F  fallen shelves; Ms. Chen is hurt: first-aid kit, bandage, lift the beam; aftershock 4
                                 3F  smoke, students behind a jammed door (+100), aftershock 5, rubble
                                 2F  jammed fire door: the crowbar is in a locker; broken glass
                                 1F  the door to the sports field
                               In an aftershock you have 6 seconds to take cover (E at a table or at a green wall mark),
                               or you lose a heart; on a shaking floor you can hardly walk. Nobody runs in the building.
  Act 2  180 SECONDS (3:00)    Ground floor of the school (Yuan Ze University). Search the rooms: most supplies are inside
                               a fridge, cupboard, locker, box or backpack that you must open. Carry them (4 hands) and lead
                               people down to the shelter (B1) at the EAST end of the corridor. Amy must be carried (3 hands).
                               Inside the shelter at 00:00 -> Act 2B.   Not inside -> the building falls -> Act 3.
  Act 2B 14 DAYS UNDER THE SCHOOL   (first person, no menus: you walk to things and people and use them)
                               Every day: take water / food / first aid from the three boxes and hand it to each
                               person (your own share: at YOUR MAT), go to the yellow  !  for the event of the day,
                               do jobs (3 energy: air fan, water pipe, lamp, radio, search the stairs), then sleep
                               on your mat. From day 3 the UNDERFOLK (people who live under the ground) come to the
                               crack in the wall: feed them, trade with them, help them - or block the crack.
                               The rescue team breaks through after day 14 (earlier with the whistle, the radio +
                               batteries, a text message, or friendly Underfolk).
  Act 3  ANOTHER WORLD         Reborn as a mage. Try the 7 spells in the meadow. Then the Gate of Trials (north)
                               opens: slimes -> three Quake Shards -> the Quake Titan.
                               Ending: blue PORTAL = back to the classroom (Act 1), golden CROWN = Emperor ending.

CONTROLS
  Act 1 + Act 2   walk: W A S D or hold LEFT mouse     run: Shift
                  use / take / open / help: E, RIGHT mouse, or LEFT click while looking at the thing
                  crouch: hold C or scroll DOWN (scroll UP = stand)      Enter = skip the tutorial
                  Take cover: walk to a desk / table / green wall mark and press E (you go under it and stay down;
                  walk, C or Space lets go when the ground is still). Or crouch and walk in by yourself.
                  A job (rubble, fire, door ...): keep E held until the bar is full.
  Act 2B          same as Act 2 (walk + E / RIGHT mouse on boxes, people and things)
                  event window: click an answer or press 1-4, Enter = OK / continue
  Act 3           spell: keys 1-7 or mouse wheel        cast: LEFT mouse (hold for Fire)
                  walk: W A S D or hold RIGHT mouse     run: Shift      jump: Space
  Everywhere      Esc pause   R play again (end screens)
                  F1 list of acts   F2 Act 1   F3 Act 2   F4 Act 3   F5 360 tour     <- handy for a demo

CHANGE THE TIMES
  Act 1: scene QuakeReady, object GameManager, field Time Limit (600 = 10 min, 900 = 15 min)
  Act 2: scene QuakeReady_Shelter, object ShelterGame, field Run Time (180 = 3 min)
  Act 2B: same object ShelterGame, script QR Shelter Days: Total Days (14; use 5 for a short demo), Energy Per Day (3)

NICER PEOPLE (optional, Mixamo)
  1. mixamo.com: choose a character, add the animation "Idle", download: FBX for Unity (.fbx), With Skin.
     Do the same with "Walking". (More characters = more different people.)
  2. Put the .fbx files into Assets/QuakeReady/Models  (the idle file must have "idle" in its name).
  3. Tools > QuakeReady > Build FULL GAME again (the block people are replaced automatically),
     or open one scene and use Tools > QuakeReady > Models - Use Mixamo Characters in This Scene.

OTHER MENUS
  Tools > QuakeReady > Act 1 - Build Escape Scene / Act 1 - Play Escape
  Tools > QuakeReady > Act 2 - Build Shelter Scene / Act 2 - Play Shelter Run
  Tools > QuakeReady > Act 3 - Build Another World Scene / Act 3 - Play Another World
  Tools > QuakeReady > Build 360 Gaze Tour (Week 10) / Play 360 Gaze Tour      (see below)

FOLDERS
  Scripts        Act 1 and the shared scripts (player, input, sounds made in code).
                 QRCoverSpot = E takes cover, QRTask = a job that takes a while, QRFire, QRZone = trigger boxes.
                 QRRobot is only for the self test: it plays the way out with the player's own keys.
  Shaders        grass and sky shaders for Act 3
  ScriptsStory   Act 2, Act 2B (QRShelterDays + QRShelterThing), Act 3, the menu, helpers that build UI / shapes / effects in code
  Scripts360     Week 10: 360 room + gaze interaction
  Editor         the builders behind the Tools menu
  Everything in Act 3 (meadow, trees, buildings, monsters, spell effects) is generated by code: no model files.

VR LATER
  The player is a keyboard/mouse rig. For a headset, replace "Player" with an XR Origin
  (XR Interaction Toolkit) and keep the managers / HUD - the rules stay the same.

==========================================================================
WEEK 10 - 360 ROOM + GAZE INTERACTION  (QuakeReady 360 Gaze Tour)
==========================================================================
1. Menu: Tools > QuakeReady > Build 360 Gaze Tour (Week 10)
   - takes 5 360-degree photos of our 3D school (classroom, classroom in the earthquake,
     corridor, stairs, sports field) -> Assets/QuakeReady/360/Panoramas (2:1 JPG)
   - makes Skybox/Panoramic materials Room360_... (Latitude Longitude Layout, 360 Degrees)
   - builds Assets/QuakeReady/Scenes/QuakeReady360.unity
2. Press Play (or Tools > QuakeReady > Play 360 Gaze Tour).
   PC: hold the RIGHT mouse button and move the mouse (or arrow keys) to look around.
   Look at a ball until the bar under the reticle is full:
     green ball = door (3 s)  /  blue ball = answer (2 s)  /  white ball = info point (3 s, open / close)
3. VR headset (week 10 steps 1.1 - 1.4): install OpenXR Plugin, enable OpenXR,
   then right-click Main Camera > XR > Convert Main Camera To XR Rig. Nothing else changes.

Week 10 parts in the scene:
  Main Camera: DesktopLookTest + GazeDoorSelector (Gaze Distance 40, Dwell Time 3)
  Canvas: Reticle (Knob), DoorProgressBar (Filled, Horizontal, custom bar sprite)
  Doors: GazeDoor (Next Skybox, Hide On Enter, Show On Enter, destroys itself)
  RoomX_..._InfoPoints: InfoSphere + GazeInfoPoint + World Space InfoPanel
  Quiz_Answers: GazeChoice (earthquake questions)   QR360_Tour: story, hearts, 03:00 timer, score
  All scripts are in namespace QuakeReady, so they do not clash with your own GazeDoor.cs etc.

Own 360 photo (360 Photo Cam app): drag the JPG into Assets, then drag it into the texture slot
of Assets/QuakeReady/360/Materials/Room360_Classroom (or another room) and move the balls
over the real door / window.
