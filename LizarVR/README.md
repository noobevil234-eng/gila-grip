# Lizar VR (Unity, Meta Quest)

You're a lizard in a red-rock canyon. Each round one player becomes the monster (or the AI monster hunts) and rips arms, legs, tails and heads off everyone else. Survive the 2-minute round, or be the monster and get them all.

There's a second game mode, **Don't Splash**: hop across floating junk to the far end of a huge, dark, bloody pool room while a blind octopus listens for you.

Everything (canyon, pool, lizards, monsters, sounds, textures) is built in code. The only audio file is the octopus screech (`Assets/Lizar/Resources/LizarScreech.mp3`).

## What's in it
- **Gorilla Tag movement for lizards, and for the Rustgrip, the Merrymaker and the Hollow Idol.** The Canyon Raptor and the Fish Golem walk with the thumbstick. No walking stick: push your hands against the ground, rocks and cliff walls to move, swing and let go to fling yourself. Hands stop on surfaces instead of going through them, and the controllers buzz when they touch.
- **Play as the monster.** Players take turns. Monsters are big, walk with the stick and rip lizards by grabbing (triggers) or just swiping a hand at them.
- **All five monsters** with their original models and animations: Canyon Raptor, Rustgrip, Fish Golem, Hollow Idol (only moves while nobody watches) and Merrymaker (chainsaw).
- **Bodies that follow you.** Every player's lizard or monster turns its head where their headset looks, reaches its arms to their real hands and moves its mouth when they talk. Bots look around and keep an eye on the monster.
- **Your arms.** Your first-person hands are your lizard's colour, with forearms and upper arms joining them to your shoulders.
- **Online multiplayer** for up to 6 players with 6-letter join codes (Unity Relay, works over the internet).
- **Proximity voice chat** (Unity Vivox): you hear people louder up close and from the direction they're standing.
- **High quality.** Smooth high-detail models with scale normal maps, the web game's rock and sand textures, soft shadows, 4x MSAA, HDR bloom and filmic tone mapping, a sharper headset image, a sky with clouds and distant buttes, grass and shrubs.
- Gore, goo blasters, cat grenades, the sun spirit dash, a scoreboard on the cliff, the watch on your left wrist. Pop-up messages are off; the watch shows the timer and status.

## Don't Splash
Pick it with the **Mode** button in the menu (the host's choice is used), or tick *Start In Dont Splash* on the Lizar object.
- A 260 m pool room: grimy tiled walls and ceiling, flickering lights, dark doorways, murky red-tinged water, old blood and bones.
- Rows of floats (rafts, rubber rings, lily pads, crates, foam mats, giant ducks). Every row has one that holds; others wobble and sink a moment after you land, then come back up.
- Touch the water and you splash. You float with your head out and swim slowly; paddle with your hands under the water, then climb or fling yourself back onto a float.
- **The octopus is blind.** It hears running footsteps, jumps, landings, splashes and anyone talking on voice chat. Walk, stay quiet, and freeze when it's close.
- One grab and it lifts you out of the water and pulls you apart. Lizards win if anyone reaches the exit; 3:30 rounds.
- **Playing the octopus:** your view is pitch black. Every noise sends out a ring and shows the outlines of nearby lizards (red if they're wet) and floats for a moment. Left stick swims (click to go faster); hearing anything makes you very fast for a moment. Triggers or a hand swipe grab any lizard in reach, wet or dry. **B** screeches: everything nearby keeps echoing back for 5 seconds (45 second cooldown). **A** is a jet burst. Your watch still shows the timer.
- The AI octopus (when no player is it) hunts the same way, by sound. Bot lizards freeze when it's near and leap away when its arms rise for a swing.

Not ported yet: the monsters' special moves (hook, cleaver throw, jump crush, rev charge, rage), the other maps and the lobby, bleeding out.

## Controls (Quest Touch controllers)
| | Lizard | Monster |
|---|---|---|
| Move | Push off with your hands (Gorilla Tag) | Rustgrip, Merrymaker, Hollow Idol: push off with your hands. Raptor, Fish Golem: left stick, click to sprint |
| Turn | Right stick (30° snaps) | Right stick |
| Jump | Fling yourself | Rustgrip, Merrymaker, Hollow Idol: fling yourself. Raptor, Fish Golem: A |
| Attack | Right trigger: goo blaster | Triggers grab, or swipe a hand at a lizard |
| Special | Left trigger: dash with your sun spirit | B: tail swing (Raptor, Fish Golem) |
| Items | X: throw a cat grenade. Touch pickups to grab them | |
| Hollow Idol rounds | Y blinks early. Keep your eyes on the Idol | You can only move while nobody watches you |
| Menu | Left menu button: host, join, mute, play solo, game mode. Poke the buttons with your claws | same |
| Octopus (Don't Splash) | | Left stick swims, triggers/swipe grab, B screech, A jet burst |

Testing in the editor without a headset: WASD, hold right mouse to look, Space, left click, Q, G, B, E, and Tab for the menu.

## Build it in the cloud (no computer needed)
Unity Build Automation can build the Quest app for you from GitHub. Do this from your phone's browser:
1. Go to **cloud.unity.com**, sign in (or make a free Unity account) and create a project called Lizar.
2. Open **DevOps > Build Automation** for that project and start the setup. Connect **GitHub** and pick the repository `noobevil234-eng/gila-grip`.
3. Make a build target (configuration):
   - Platform: **Android**
   - Branch: **unity-vr**
   - Project subfolder: **LizarVR**
   - Unity version: the latest **6000.0** (Unity 6.0 LTS)
   - Advanced settings > **Pre-Export Method Name**: `CloudBuild.PreExport`
   - Leave signing as the default debug key (fine for installing on your own Quest).
4. Start the build. When it finishes, open the build on your Quest's browser and download the **.apk**, then install it (see *Install on Quest without a computer*).
   If the build fails, copy the red error lines from the build log and send them over to get them fixed.

`CloudBuild.PreExport` does everything the editor setup below asks you to click: it makes the scene and materials, a URP asset if there isn't one,
turns on OpenXR for Android with Meta Quest support and the Touch controller profile, and sets IL2CPP, ARM64, Vulkan and min API 32.
This first cloud build plays solo with bots (both modes). Online rooms and voice need the multiplayer packages and a linked Unity Cloud project; that's a second step.

## Install on Quest without a computer
1. On your phone, at **developers.meta.com**, sign in, create a team and finish the account verification (Meta needs this before developer mode on a Quest 3S).
2. In the **Meta Horizon** phone app: Devices > your headset > Headset settings > **Developer Mode** on. Restart the headset.
3. In the headset, download the APK with the **Meta Quest Browser**, then open the **Files** app, find it in Downloads, tap the three dots > **Open with > Package Installer** and install.
4. Find **Lizar** in your library under **Unknown Sources**.

## Setup (with a computer)
1. Install **Unity 6 (6000.0 LTS)** from Unity Hub, with **Android Build Support** (OpenJDK, Android SDK & NDK).
2. Create a new project from the **Universal 3D** template.
3. Copy the `Assets/Lizar` folder from this zip into your project's `Assets` folder. If you have an older `Assets/GilaGrip` or `Assets/Lizar` folder, delete it first.
4. **Edit > Project Settings > XR Plug-in Management**: install it if asked. On the **Android** tab, tick **OpenXR**. Accept any offer to install or enable the Input System and let Unity restart.
5. **XR Plug-in Management > OpenXR** (Android tab): add **Oculus Touch Controller Profile** under *Enabled Interaction Profiles*, tick **Meta Quest Support**, and click **Fix All** in *Project Validation*.
6. Click **Lizar > Set Up Scene** in the menu bar.
7. **File > Build Profiles**: choose **Android** (or **Meta Quest**), **Switch Platform**, plug in your Quest (developer mode on, USB debugging allowed) and click **Build And Run**.

### Online multiplayer and voice chat
8. Click **Lizar > Install Multiplayer and Voice** and wait for the packages to install. The game switches its online code on by itself once they're in.
9. **Edit > Project Settings > Services**: sign in and link the project to a Unity Cloud project (create one if asked).
10. In the **Unity Cloud dashboard** (cloud.unity.com) for that project, open **Multiplayer > Relay** and turn it on, then **Vivox** and click **Get started**. Both have free tiers.
11. Build again. In the headset, open the menu and poke **Host online**. Your room code shows on the menu and on your watch. Friends poke **Join online**, type the code on the keypad and poke **Join**. Allow the microphone when the Quest asks.

## Tuning (on the **Lizar** object in the scene)
- **Ultra Quality**: untick if the Quest drops frames.
- **Monster**: pick one, or Rotate Each Round.
- **Players Can Be Monster**: untick to always have the AI monster.
- **Stick Walking For Lizards**: tick to allow the left stick as well as hand movement.
- **Player Name**, **Gore**.
- Gorilla movement feel: `GorillaMove` (`jumpMultiplier`, `maxJumpSpeed`, `maxArmLength`).

## Files
- `Bootstrap.cs` settings, lighting, start-up · `Quality.cs` rendering quality, textures, sky
- `GameManager.cs` rounds, who's the monster, events, network glue · `Net.cs` Relay rooms and messages · `NetMsg.cs` what gets sent · `Voice.cs` Vivox voice chat
- `VRPlayer.cs` you: tracking, Gorilla movement, monster controls, hands and arms, watch · `GorillaMove.cs` the hand locomotion · `Menu.cs` the poke menu
- `RemoteAvatar.cs` other players · `LizardBody.cs` the lizard model, animation, head turning and arm reaching · `LizardBot.cs` bots
- `Raptor.cs` the AI monster · `Monsters.cs` the five monster models · `Props.cs` hands, blaster, cat, spirit, cleaver, grabber, chainsaw
- `Canyon.cs` the map · `Goo.cs` pickups, goo, cats · `Gore.cs` · `Sfx.cs` · `WebKit.cs` shape and texture tools · `XRIn.cs` headset and controllers
- `Editor/LizarSetup.cs` the Lizar menu items
