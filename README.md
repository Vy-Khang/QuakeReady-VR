# QuakeReady VR — Earthquake Escape Training

**IN309 Virtual Reality · Yuan Ze University · Group 17**

QuakeReady is a virtual-reality game about what to do when a strong earthquake hits your school.
You start in a classroom on the 10th floor, listen to your teacher, and then the ground starts to shake:
you have to **Drop, Cover and Hold On**, and afterwards walk out of the damaged building safely,
dealing with a fire, a broken power line, a gas leak and a jammed fire door on the way down.

Act 1 is made for the **Meta Quest 3** (OpenXR + XR Interaction Toolkit) and can also be played on a PC
with the XR Interaction Simulator (keyboard + mouse), so it can be shown without a headset.

## What you do with your hands (Act 1 VR)

| Moment | Interaction |
| --- | --- |
| Your body | Hands instead of controller models: gloves, forearms and sleeves; every finger follows **GRIP** and **TRIGGER** |
| Classroom | Talk to Mr. Lin (dialogue system, Week 13), point at buttons on world-space XR UI panels |
| Earthquake | Alarm, the room shakes, the controllers rumble. Bend down (or press B) under the desk and **grip a desk leg** to hold on |
| Power cut | Grab the flashlight from the teacher's desk; TRIGGER switches it on and off |
| 8F fire | A real **P-A-S-S** fire extinguisher: pull the pin with your other hand, aim at the base of the fire, squeeze the trigger, sweep left and right |
| 7F | Pull the breaker lever down with your hand to cut the power |
| 6F | Grab the rim of the gas valve and turn it shut (270°) |
| 5F | Clear the rubble with your hands |
| 2F | Take the crowbar from a locker, put it in the gap of the jammed fire door (XR Socket) and work it like a lever |
| Tools | A tool belt with two hip holsters brings back the tools you leave behind |

The HUD (hearts, timer, goal, hints) is a panel that follows your view; the game texts change
to VR wording ("GRIP", "TRIGGER") when you play in VR.

## Controls

**Meta Quest 3**

- Look around: turn your head · Walk: left stick (or walk for real) · Turn: right stick
- Crouch: bend down for real (or press B / Y)
- GRIP: take things, hold a desk leg, work with your hands
- TRIGGER: click buttons, flashlight on / off, spray the extinguisher
- Menu button: pause · A: skip the tutorial

**PC (no headset):** the XR Interaction Simulator starts by itself when no headset is connected.
Its on-screen *Input Selection* panel (Y) shows the keys.

## Open and play

1. Install **Unity 6000.3.26f1** with Unity Hub (add **Android Build Support** for the Quest).
2. Unity Hub › Add › Add project from disk › this folder. The first opening takes a few minutes (Unity rebuilds the Library folder).
3. Open `Assets/QuakeReady/Scenes/QuakeReady_VR.unity` (or **Tools › QuakeReady › VR - Play Act 1 VR**) and press Play.

**On the Meta Quest 3**

1. **Tools › QuakeReady › VR - Set up Meta Quest 3** (OpenXR, Oculus Touch Controller Profile, Meta Quest Support, API 29, IL2CPP, ARM64).
2. Project Settings › XR Plug-in Management › Project Validation › **Fix All**.
3. Connect the headset (developer mode, USB) and **Build And Run** in the Android build profile.

**PC with Quest Link:** **Tools › QuakeReady › VR - PC: Quest Link**. Back to keyboard and mouse:
**Tools › QuakeReady › VR - PC: XR Interaction Simulator**.

**Self test:** **Tools › QuakeReady › VR - Self Test** plays Act 1 by itself and checks every interaction.

## Project layout

| Folder | What is in it |
| --- | --- |
| `Assets/QuakeReady/Scenes` | `QuakeReady_VR.unity` (Act 1 VR), `QuakeReady.unity` (Act 1, keyboard + mouse) |
| `Assets/QuakeReady_VR/Scripts` | VR rig, hands, HUD, extinguisher, lever, valve, crowbar door, tool belt, dialogue |
| `Assets/QuakeReady_VR/Editor` | the builder of the VR scene and the Quest / PC setup |
| `Assets/QuakeReady_Full_Story` | the game rules shared by all acts (player, tasks, HUD, fire, story flow) |
| `Assets/QuakeReady/Models`, `Megascans` | characters, animations and environment assets |
| `Assets/Samples`, `Assets/XR`, `Assets/XRI` | XR Interaction Toolkit samples and XR settings |

Acts 2 and 3 are in the project as the keyboard + mouse versions.

## Team (Group 17)

| Member | Student ID | Role |
| --- | --- | --- |
| 黃偉康 | 1103561 | Leader, VR development |
| 李忻育 | 1132058 | 3D scenes |
| Nolan | 1113543 | Characters and animation |
| Chen | 1113743 | Gameplay and UI |
| 温子健 | 1133576 | Research, sound and testing |

## The Video Link: https://youtu.be/q0IEG1Xq6s8

## Credits

- Unity XR Interaction Toolkit 3.7 (Starter Assets, XR Interaction Simulator), OpenXR Plugin, XR Plug-in Management, TextMesh Pro
- Characters and animations: Adobe Mixamo
- Environment assets: Quixel Megascans
- Dialogue system based on the IN309 Week 13 course material (DialogueManager)

Third-party assets stay under their own licenses and are only used for this course project.
