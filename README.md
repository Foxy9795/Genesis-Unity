# Genesis Unity 2.0.6

The Complete Campaign renderer keeps its last frame available between draws. The campaign bar gives direct orders for Reedwatch and Gildenfast.

Native Conquest opens on Relentless. The rival watches approaches farther from town, pays to train a larger reserve and can use fire against tightly grouped armies away from friendly settlements. The Complete Campaign briefing offers Veteran for a harder story run.

Village crews use separate work positions. Free workers repair damaged buildings with local timber and visit homes, wells, and the market between jobs. New soldiers muster on open ground and take individual positions around their flag. Shallow banks support flowering bulrushes, and farm rows follow the ground.

Genesis has two playable modes in the Windows Unity app.

## Play

Extract the Windows archive, keep the files together, and open `Genesis.exe`.

- **Play Complete Campaign** opens The River Crown inside the Unity window. It uses bundled local files and the installed Microsoft Edge WebView2 Runtime. The story has ten chapters across The River War and Beyond the Valley, with permanent rewards and optional commendations. Close the campaign briefing to access Sandbox, Conquest, the Atlas, and the other browser game modes. Use **Quick Save** to keep mid-mission progress before choosing **Return to Unity**. The embedded game stores its saves in `%LOCALAPPDATA%/Genesis/CompleteCampaign`.
- **Native 3D Conquest** and **Native 3D Sandbox** run the fixed-step C# simulation and native renderer. Conquest allows 45 seconds of preparation, with an early start after the rival is ready. Both modes let you select the map and seed. Sandbox begins in observer mode. Native checkpoints and Complete Campaign saves are independent.

- **WASD or arrows** move the camera. **Mouse wheel** zooms. **Q / E** or **right-drag** rotates. **Middle-drag** pans.
- **H** locates your home, **Space** pauses, **1** inspects, and **2** selects Rally.
- **F** selects Flood and **C** selects Cyclone. Select a tool from the bottom bar, then click the map to apply it.
- **Sail** dispatches supplied troops to a reachable dry coastline. Build markets to trade and academies to advance research. Use the settlement panel to see reserves and their monthly change.
- The settlement panel shows farmers and well workers. Civilian crews keep reachable jobs, leave during an attack, and return when the area is safer. A supplied army can damage watchtowers and sustain a siege. Soldiers replenish their supplies at depots they can reach overland.
- **Atlas** maps terrain, territory, resources, and hazards. Inspect a point, pin it, or fly the camera there.
- **What If** compares the current realm to an isolated copy with a terrain or weather intervention.
- Press **Esc** for the campaign menu. **Save checkpoint** writes the native checkpoint for this Windows user. **Continue Native** restores it, with automatic recovery from the preceding checkpoint if the latest file is damaged.
- Choose **Fullscreen · Alt + Enter** at the top right or in the pause menu. Use the Windows maximize button to fill the desktop while keeping the title bar. In Complete Campaign, the same control expands the outer Unity window.
- Graphics choices are remembered.

## Disasters

Floodwater follows connected low ground and drains on simulation time. Deep inundation blocks movement and suppresses farms and wells. Civilians and troops look for dry ground. Levees protect low crossings up to their crest. Ridges block the flow, coastal cyclones can push water inland, and sustained rain can overflow saturated ground. Earthquakes, fire, and volcanoes damage structures and nearby people. Shelters reduce damage.

## Native landscape

New River Valley maps have a continuous river, asymmetric bends, and shallow gravel fords that troops can wade. The channel's banks vary with terrain and moisture, and mixed woodland opens into meadow along irregular edges. New settlements favor even plots, and building placement checks the full ground footprint. Saved worlds keep their terrain shape and use the updated surface and water shading.

Riparian plants cluster at the water's edge, and river ripples follow channel bends. Emergency spending buys rations first, reserves money for farms or wells, then uses remaining gold to top up supplies. Short settlements can draw food and water from different reachable towns.

## Development

Open this directory as a Unity project and load `Assets/Genesis/Genesis.unity`. Use **Genesis → Run Simulation Checks** in the editor, or **Genesis → Build Windows Player** to regenerate the standalone build.

The native mode uses its own rules and roster. It includes terrain brushes, settlements, civilian work, wars and sieges, naval expeditions, economy, research, four victory goals, disasters, World Atlas, and What If.

The project archive contains the prebuilt Complete Campaign payload. When changing the browser source, run `python Tools/BuildCompleteCampaign.py` from the Unity directory before rebuilding the Windows player.

The woodland library uses alpha-cutout foliage, scanned stone, a photographed sky, and custom water lighting. `Tools/BuildCabin.py` is the Blender source for the original timber building. `Tools/BakeScenery.py` records the conversion from the source asset cache to the game meshes.

## Credits

- Photographic terrain, bark, masonry, and roof materials from ambientCG. [ambientCG license](https://docs.ambientcg.com/license/)
- Settlement models made in Blender with [Bricks 095](https://ambientcg.com/view?id=Bricks095), [Painted Plaster 017](https://ambientcg.com/view?id=PaintedPlaster017), and [Wood 026](https://ambientcg.com/view?id=Wood026) from ambientCG.
- Open morning sky from Qwantani Morning (Pure Sky). [Poly Haven asset](https://polyhaven.com/a/qwantani_morning_puresky)
- Meadow geometry and photos from Grass Medium 01, leaf card textures from Tree Small 02, and mossy stones from Rock Moss Set 01. [Grass](https://polyhaven.com/a/grass_medium_01) · [Leaves](https://polyhaven.com/a/tree_small_02) · [Rock scans](https://polyhaven.com/a/rock_moss_set_01) · [Poly Haven license](https://polyhaven.com/license)

Woodland meshes were authored in Blender using [Fir Tree 01](https://polyhaven.com/a/fir_tree_01) and [Tree Small 02](https://polyhaven.com/a/tree_small_02) photographs. Forest floors use [Forest Leaves 04](https://polyhaven.com/a/forest_leaves_04). [Poly Haven license](https://polyhaven.com/license)
