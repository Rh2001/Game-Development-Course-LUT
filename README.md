# Pixelvania

The source code and all the assets required for **Pixelvania**, my Game Development Project course submission: a 2D action platformer in the style of the classic Metroidvanias made in Unity.

The only assets not included here are the paid **Gothicvania Cemetery Addon** files, which can't be freely shared. A link to them is in [`Assets/LICENSES.md`](Assets/LICENSES.md), along with the source and license of every other asset used.

## The game

Pixelvania has a hub stage and four areas to explore:

| Area | Scene |
|---|---|
| The town (hub) | `Hub` |
| Tarnonowice | `Level 01` |
| Drăgul's Castle | `Level 02` |
| Inner Sanctum | `Level 03` |
| The Forgotten Cemetery | `Level 04` |

## Launching the game

### Requirements
- **Unity 6000.3.5f2** (Unity 6.3). Other Unity 6 versions should theoretically work, but this is the version I used for the project.
- [Unity Hub](https://unity.com/download)

### Opening the project
1. Clone the repository:
   ```
   git clone https://github.com/Rh2001/Game-Development-Course-LUT.git
   ```
2. In Unity Hub, choose **Add → Add project from disk** and select the cloned folder.
3. Open it with Unity **6000.3.5f2**. The first import takes a while.
4. Open `Assets/Scenes/Main Menu.unity` and press **Play**.

Always start from the **Main Menu** scene. The intro, the hub's opening and the save system all start from there. 

### Making a build
1. Go to **File → Build Profiles** and pick **Windows** or **Web**.
2. Check that all the scenes are listed, with **Main Menu** first.
3. Click **Build**.

The Web build is set up for itch.io (Gzip compression with decompression fallback, 1280x720). Saves are kept in the browser's storage so they persist between sessions.

### Without the paid add-on
The project runs without the Gothicvania Cemetery Addon, but the following animations will be missing:
- the hero's air attack, charge attack, crouch attack, special attack and drinking animations
- a few props in Tarnonowice (`Level 01`)

To restore them, buy the add-on and place its contents in `Assets/Art/Paid/Gothicvania Cemetery Addon/`.

## Controls

All gameplay controls except Pause can be rebound in **Settings** on the main menu. Sub-weapons are unlocked by buying the dagger from Beatrice the shopkeeper. 

### Gameplay

| Action | Keyboard & mouse | Gamepad |
|---|---|---|
| Move | A / D | Left stick / D-pad |
| Look up | W | Up |
| Crouch | S | Down |
| Jump | Space | A (South) |
| Attack | Left mouse button | X (West) |
| Special attack | Right mouse button or Q | Y (North) or Right shoulder |
| Interact | E | B (East) |
| Pause | Esc | Start |

### Moves

| Move | How |
|---|---|
| Sub-weapon | Look up + Attack. Uses hearts. |
| Charge attack | Hold Attack, then release. Needs the Charge Attack ability. |
| Special attack | Special attack button. Needs the Special Attack ability, and uses mana. |
| Double jump | Jump again in the air. Needs the Double Jump ability. |
| Drop through a platform | Crouch + Jump |
| Crouch attack | Crouch + Attack |

**Interact** is used to talk to characters, save at obelisks, use shops, pull levers and travel between scene teleporters.

### Menus

| Action | Keyboard & mouse | Gamepad |
|---|---|---|
| Move between options | W / S, arrow keys, or the mouse | Left stick / D-pad |
| Select | Enter, Space or left click | A (South) |
| Back / close | Esc | B (East) |
| Skip the intro or credits | Esc | Start |

## Project structure

| Folder | Contents |
|---|---|
| `Assets/Scenes` | Main Menu, Intro, Hub, Levels 01–04, Interlude, Ending and Credits |
| `Assets/Scripts` | All the game code, grouped by system (Player, Enemies, Rooms, Save, UI and so on) |
| `Assets/Characters` | The hero, NPCs and enemies, with their prefabs and animations |
| `Assets/Art`, `Assets/Music`, `Assets/Sound Effects` | Third-party assets; see [`Assets/LICENSES.md`](Assets/LICENSES.md) |
| `Assets/Credits/Credits.txt` | The in-game credits |

## Development history

The project has two side branches, `level-01` and `level-02`, which were both merged. I originally meant to push each level before moving on to the next, but got carried away with level design, so the entire game was completed and merged alongside level 2 and is complete.

## Credits and licenses

Game design, programming and level design by Roham Harandifasih.

Art, music, sound effects and fonts are by their respective creators. [`Assets/LICENSES.md`](Assets/LICENSES.md) lists every asset with its source and license, and can also be found in the in-game credits.

Happy hunting wanderer!
