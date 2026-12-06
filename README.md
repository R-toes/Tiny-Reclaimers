<div align="center">

<img src="Docs/media/hero.gif" alt="Tiny Reclaimers: a card-draft tower defense" width="100%">

<br>

![Unity 6](https://img.shields.io/badge/Unity-6000.6-222c37?logo=unity&logoColor=white&style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-playable-0078d4?logo=windows&logoColor=white&style=for-the-badge)
![Android](https://img.shields.io/badge/Android-touch%20build-3ddc84?logo=android&logoColor=white&style=for-the-badge)
![Act 1](https://img.shields.io/badge/Act%201-6%20stages-ffcc33?style=for-the-badge)

### Don't pick a squad. Draft one, wave by wave, and hold the line.

[**Features**](#features) &nbsp;·&nbsp; [**How it plays**](#how-it-plays) &nbsp;·&nbsp; [**Operators**](#meet-the-operators) &nbsp;·&nbsp; [**Enemies**](#the-invasion) &nbsp;·&nbsp; [**Stages**](#the-stages) &nbsp;·&nbsp; [**Build it**](#build-it-yourself)

</div>

---

## About the game

**Tiny Reclaimers** (working title *TRASH TD*) is a 2D pixel-art tower defense where **you never build a squad up front**. Between waves the game deals you three cards; you keep the ones that fit, drop them onto the map as **operators** and watch them stand against whatever the wasteland throws at you. Spills, scrap-heap monsters and rogue machines are overrunning the old National Energy Resource Corporation industrial zone, and a tiny crew of reclaimers is all that is left to hold it.

Every run is different because every draft is. A lucky pull of three copies fuses into a stronger operator, an unlucky one makes you rethink the whole line.

<p align="center">
  <img src="Docs/media/invasion.gif" alt="A wave of enemies marches across a stage" width="100%">
</p>

## Features

| | |
|---|---|
| 🃏 **Draft, don't pick** | Each round offers 3 cards, never two of the same class. There is no squad-select screen: you play the hand you are dealt. Better rarities become more likely as the waves go on. |
| ⭐ **Merge to upgrade** | Collect **3 copies** of a card and they merge into a higher rarity (up to 5★) that unlocks more of that operator's kit. Recall a deployed operator to bring its card back to your deck and merge it. |
| 🐾 **25 operators, 6 classes** | Guards, Defenders, Snipers, Casters, Medics and Specialists, each with its own attacks, abilities and upgrades. |
| 👾 **25 enemy types** | Grunts, rushers, tanks, casters and fliers, each with its own animations. Fliers need ranged answers; tanks need real damage. |
| 🗺️ **Terrain that matters** | Low ground, high ground, acid tiles and linked holes decide where each operator can stand and how enemies move. |
| 🌪️ **Stages with hazards** | Six hand-built stages, each with its own environment: mist and rain, flying scrap, sandstorms, factory heat that ignites your operators, highway traffic and acid rain. |
| 🏅 **Difficulty and stars** | Easy, Normal and Hard. Earn up to 3 stars per stage: clear it, finish with 50%+ of your lives, leak nothing. |
| 📺 **Terminal-style presentation** | Pixel art, a retro CRT screen option, per-stage lighting and music, deploy and retreat effects, and a "SIGNAL LOST" screen when you fail. |
| 📖 **Reclaimers' Intel** | An in-game almanac of every operator and enemy you have met, unlocked as you play. |
| ⏩ **Quality of life** | 2x and 3x game speed, pause, save and continue a stage later, an interactive tutorial, and a touch build for Android phones and tablets. |

## How it plays

<table>
<tr>
<td width="25%" valign="top" align="center"><h3>1 · DRAFT</h3>Pick 1 of 3 cards before each wave. One card per class on offer, so every hand is a real choice.</td>
<td width="25%" valign="top" align="center"><h3>2 · DEPLOY</h3>Place operators on the tiles they can stand on. Melee operators block the path; ranged ones cover them from a distance.</td>
<td width="25%" valign="top" align="center"><h3>3 · DEFEND</h3>Survive the wave. Damage is <code>ATK - DEF</code> (never below 5% of ATK); arts damage is checked against RES instead.</td>
<td width="25%" valign="top" align="center"><h3>4 · MERGE</h3>Three of a kind fuse into a stronger operator. Recall an operator to feed its card back into the deck.</td>
</tr>
</table>

If enough enemies reach the exit, the signal is lost and the stage ends. Clear every wave to win.

## Meet the operators

<p align="center">
  <img src="Docs/media/roster.gif" alt="All 25 operators, grouped by class" width="100%">
</p>

| Class | Role | Position | Notes |
|---|---|---|---|
| **Guard** | Melee damage | Melee | High single-target damage, blocks 1-2 enemies |
| **Defender** | Tank | Melee | High defence and health, holds the path, blocks 2-4 |
| **Sniper** | Ranged damage | Ranged | Big single-target hits, no blocking |
| **Caster** | Area damage | Ranged | Arts damage that ignores DEF and is checked against RES |
| **Medic** | Healer | Ranged | Restores health to allies in range |
| **Specialist** | Utility | Flexible | Odd tools that do not fit another class, such as the mimic Framiliar |

## The invasion

<p align="center">
  <img src="Docs/media/bestiary.gif" alt="The enemy bestiary" width="100%">
</p>

Ground enemies follow the path and fight whatever blocks them. Fliers ignore blockers and need operators that can hit air. Casters hit from range, tanks soak damage, and rushers try to get to the exit before you can stop them.

## The stages

<p align="center">
  <img src="Docs/media/stages.png" alt="The six stages of Act 1" width="100%">
</p>

Act 1 of the campaign is playable: six stages across the NERC Development Zone, picked from a terminal-style map.

<p align="center">
  <img src="Docs/media/campaign-map.png" alt="The Act 1 stage map" width="70%">
</p>

**Where it is going:** acts 2 and 3 already exist as "coming soon" placeholders on the world map (12 more stages are planned).

<sub>The pictures and GIFs above are composed from the game's own sprite sheets, stage art and logo by <code>Tools/make_readme_media.py</code>. They are not gameplay captures.</sub>

---

# Build it yourself

The rest of this page is for people working on the project.

## Requirements

- **Unity 6000.6.1f1** (Unity 6; the exact version is in `TRASH-TD/ProjectSettings/ProjectVersion.txt`)
- Universal Render Pipeline with the 2D Renderer, the new Input System, uGUI
- Python 3 (only for the repository checks in `Tools/`)

## Open and run

1. Open the `TRASH-TD/` folder (the one with `Assets/` and `ProjectSettings/`) in Unity Hub.
2. Open `Assets/_Project/Scenes/MainMenu.unity` and press Play. The menu loads the stages; `GameplayTest.unity` is the
   gameplay scene they run in.
3. **TRASH TD > Dev Mode** (editor menu) turns on developer tools: the QA sandbox, the developer card picker and every
   stage unlocked. It is off by default, which is how a player sees the game.

## Tests and checks

- **Unity tests:** Window > General > Test Runner > **EditMode** > Run All. They cover combat maths, pathfinding, the
  card draft, waves, stage hazards and the save system.
- **Repository checks:** `python Tools/check_project.py` (no Unity needed). It verifies that every asset has its `.meta`
  file and no GUID is used twice, that C# files have balanced braces, that no merge-conflict markers were left behind,
  and it warns about oversized files and stage-id string checks.
- **Stage Maker:** *TRASH TD > Stage Maker* is a level editor for every stage: set the grid size, paint or drag tiles
  (spawn, exit, low / high ground, acid low / high ground, blocked, hole), add stage and bounds art (size-checked), preview
  the enemy routes and redraw them by hand. See
  `PROJECT_GUIDELINES.md`, "Stage Maker".
- **Lore & Text Sheet** and **Range Pattern** (*TRASH TD* menu): the first edits every name, field note, ability
  text, stage / act description and tutorial line in one place, with checks, find and replace and CSV export / import;
  the second draws and edits operator range patterns, shows them per facing and per star, and tests them on a stage.
  See `PROJECT_GUIDELINES.md`.
- **Git hooks:** `.githooks/` runs those repository checks before every commit and every push, so a half-resolved merge
  or stash never leaves your machine. Opening the Unity project turns them on for your clone; without Unity run
  `python Tools/setup_hooks.py` once. Python 3 must be installed or the commit is stopped.
- **CI:** `.github/workflows/ci.yml` runs the repository checks on every push and pull request. Its Unity EditMode test
  job is optional and skipped by default (it needs a Unity licence secret, which a free Personal licence cannot provide on a
  CI machine any more; see the comments in that file), so run the EditMode tests yourself before pushing: **Window >
  General > Test Runner > EditMode > Run All**, or headless with Unity closed (command in `PROJECT_GUIDELINES.md`).

## Android

The game also runs on Android phones and tablets (landscape, touch). Open the project in Unity, install the **Android
Build Support** module for this Unity version through Unity Hub (with OpenJDK and Android SDK & NDK Tools), then use
**TRASH TD > Android > Build Android APK...**. **Apply Android Settings** in the same menu only sets the Player Settings.
Copy the `.apk` to the phone and open it, or run `adb install -r TinyReclaimersTD.apk`. The touch controls have been tested
with simulated input only so far. Details are in `PROJECT_GUIDELINES.md`, "Android (touch) version".

## Saves

Progress (stage clears and stars, the tutorial flag, the Intel enemy files) is one JSON file,
`trash_td_save.json`, in `%USERPROFILE%\AppData\LocalLow\<company>\<product>` on Windows. Settings (audio, graphics,
controls) are kept separately in `PlayerPrefs`.

- In game: **Settings > Gameplay > SAVE DATA > RESET** (main menu only) erases progress.
- In the editor: **TRASH TD > Reset Player Progress**, and **TRASH TD > Open Save Folder** to find the file.

## Where things are

| Path | What |
|---|---|
| `TRASH-TD/Assets/_Project/Scripts/` | All game code (`Core`, `Combat`, `Enemies`, `Operators`, `UI`, `Audio`, `Data`, `Systems`, `Development`, `Editor`) |
| `TRASH-TD/Assets/_Project/Tests/EditMode/` | Unity EditMode tests |
| `TRASH-TD/Assets/_Project/Art`, `Audio`, `Data`, `Prefabs`, `Scenes` | Content, one folder per unit or level |
| `TRASH-TD/Assets/Resources/Stages/` | One `StageData` asset per stage (map, waves, environment) |
| `TRASH-TD/Assets/Resources/Acts/` | One `ActData` asset per act: its stages, marker positions on its stage map, map art and zone text (see "Acts" in `PROJECT_GUIDELINES.md`) |
| `Docs/` | The audio guide, the Sound Manager guide (`TRASH_TD_Sound_Manager_Guide.html` / `.pdf`) and `Docs/media/`, the pictures and GIFs this README shows (rebuilt from the game art by `Tools/make_readme_media.py`) |
| `Tools/` | Repository scripts (`check_project.py`, `setup_hooks.py`, placeholder texture generator, `make_readme_media.py` for the README pictures) |
| `.githooks/` | Git hooks (pre-commit, pre-push) that run the repository checks |
| `PROJECT_GUIDELINES.md` | **Read this first when working on the project:** design rules, implementation notes, working agreements |

Large classes are split into partial files by topic (`GameplayHUDUI.TopBar.cs`, `EnemyBase.Movement.cs`, ...); the
table in the "Code layout" section of `PROJECT_GUIDELINES.md` lists the parts.
