# Sa Kabilang Pinto (The Lantern Between Worlds)

A 2D Filipino-folklore platformer by **Pangkat Parol** for the CSEL course. Play as Tala across the Ordinary, Spirit, and Inverted dimensions in a nine-level campaign.

## Play

- **Windows** — Open `Builds/Presentation/Windows/SaKabilangPinto.exe` with the other Windows build files beside it. The local build is about 205 MiB and runs independently of Unity.
- **Android** — Install `Builds/Presentation/Android/SaKabilangPinto-playtest.apk` on Android 8 (API 26) or newer with ARM64 support. For BlueStacks 5, use a Pie 64-bit instance with ARM 64-bit enabled.
- **Unity** — Open the project folder in Unity Hub with **6000.6.6f1** and press Play. The editor starts the campaign at `Assets/Scenes/Boot.unity` and rebuilds the local `Library/` cache on first open.

Builds are local and ignored by Git. See the [build and editing handoff](docs/PRESENTATION_HANDOFF.md).

## Game flow

1. The title menu offers **New Journey**, **Continue**, **Level Map**, **Settings**, **How to Play**, and **Credits**.
2. **New Journey** opens character selection for boy or girl Tala, then difficulty selection. **Story**, **Standard**, and **Nightmare** lead to the level map. A new journey clears the Continue point and keeps unlocked levels and learned skills.
3. On the **Level Map**, select an unlocked stage or replay a cleared one. Talk to Lola for hints and review the skills you have learned. **Continue** takes you directly back to the saved run when a Continue point exists.
4. Read the chapter introduction and begin the stage. Use doors to switch dimensions, reach lantern checkpoints, and gather flame and optional fragments. Letters in stages 1–8 teach permanent skills and unlock the exits. The Inverted dimension reverses gravity.
5. After a stage, **Level Clear** offers the next stage, replay, or the map. **Game Over** offers a retry or a return to the map. Defeat the Bellkeeper in stage 9 to reach the ending. Clearing the campaign unlocks **Endless Nightmare**, which starts a loop directly from difficulty selection.

## Controls

| Action | Keyboard |
| --- | --- |
| Move | A / D or Left / Right |
| Jump | Space, W, Up, or Z |
| Dash | Q, Shift, or K |
| Ward | F or J |
| Veil | C or L, once learned |
| Bolt | X or I, once learned |
| Drop through a platform | S, Down Arrow, or D-pad Down |
| Interact | E or Enter |
| Pause | Esc or P |
| Confirm in menus | Enter, Space, or Z |

Gamepad and touch controls are supported. On touch, drag to move, swipe to dash, and use the on-screen actions. The door button appears nearby and the Veil and Bolt buttons appear after those skills are learned. Open **Settings → Edit HUD** to adjust the touch layout. Enable **Touch controls** in Settings to use them in the Unity editor.

## Team

| Member | Role |
| --- | --- |
| Karylle G. Torres | Game Director and Lead Programmer |
| Mary Rose G. Balcarse | Art, Animation, UI/UX, and Audio |
| Ronn Lester T. Esquierda | Level Designer, Narrative Writer, and QA Lead |

## Project files

| Area | Location |
| --- | --- |
| Boot, Title, Map, and Level scenes | `Assets/Scenes/` |
| Campaign artwork and Tala animations | `Assets/Art/Smooth/` and `Assets/Art/Smooth/Tala/` |
| Menu and HUD | `Assets/UI/`, `Assets/Prefabs/UI/`, and `Assets/Resources/Presentation/` |
| Levels and skills | `Assets/Data/Levels/` and `Assets/Data/Skills/` |
| UI text and code | `Assets/Resources/UI/Strings_en.asset` and `Assets/Scripts/` |
| Audio | `Assets/Audio/Upbeat/`, `Assets/Audio/Licensed/`, and `Assets/Resources/Audio/` |
| Unity tests and comparison fixtures | `Assets/Tests/` and `tests/Screenshots/presentation/baseline/` |

The current soundtrack uses **Bell Hop** for the title, map, and ending, **Lantern Run** for stages, and **Shadow Chase** for the Bellkeeper. See [Credits](CREDITS.md) and [Audio sources](AUDIO_SOURCES.md).

## Verification

After the December 2026 cleanup, the Windows build launched with the editor cache absent and the scripted run passed all nine levels through the ending. PlayMode recorded 57 passes, the same five failures as before cleanup, and one skip. Focused EditMode checks recorded 50 passes and two failures from existing art and audio import expectations. The Android playtest APK was rebuilt from the current project with version code 2 and passed signature and manifest verification. Android device and BlueStacks playthroughs remain unverified.

See the [manual QA checklist](tests/MANUAL_QA.md), [project decisions](DECISIONS.md), and [original proposal](docs/03_ORIGINAL_PROPOSAL.md).
