# Build and editing handoff

See the [project README](../README.md) for the current campaign flow, controls, and Pangkat Parol roles.

## Play and edit

- **Windows** — Open `Builds/Presentation/Windows/SaKabilangPinto.exe` with the complete build folder intact.
- **Android** — Install `Builds/Presentation/Android/SaKabilangPinto-playtest.apk` on Android 8 (API 26) or newer with ARM64 support. The package ID is `com.pangkatparol.sakabilangpinto.playtest`.
- **Unity** — Open the project root in Unity **6000.6.6f1** and press Play. The editor starts from `Assets/Scenes/Boot.unity`.

## Build from source

- **Windows** — Run Unity in batch mode with `-executeMethod SkpHandoffBuild.Windows` against this project. The compressed player goes to `Builds/Presentation/Windows/`.
- **Android** — Run `tools/build_presentation_android.ps1` with an installed Unity editor that has Android Build Support. The script locates the editor or accepts `-EditorRoot`, builds from a temporary copy, and puts the APK in `Builds/Presentation/Android/`. Run `tools/verify_presentation_android.ps1` to inspect the signature and manifest.

## Editing and credits

Use the [project file map](../README.md#project-files) for the current campaign artwork, Tala animations, audio, UI, and level configuration. Preserve animation timings, sprite alignment, and collision geometry when replacing art. The current soundtrack and recorded sound sources are listed in [Audio sources](../AUDIO_SOURCES.md). When distributing builds, include the [credits](../CREDITS.md), font notices, and the WAV and FLAC copies of the CC BY-SA church-bell recording.

## Evidence

The [README verification section](../README.md#verification) records the December cleanup checks. The [presentation verification report](PRESENTATION_VERIFICATION.md) and [upgrade audit](../UPGRADE_AUDIT.md) record the earlier November handoff.
