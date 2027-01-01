# Unity package that reads settings and renames, and sets nothing

Status: accepted

## Context

Unity already sets import settings: Presets store importer values and can be default presets, and `AssetPostprocessor` is the official import hook. Project Auditor reports texture, mesh and audio import data. What Unity does not offer is one verdict from a manifest, a naming plan and a provenance record with licence and cost.

## Decision

- The package reads `TextureImporter`, `ModelImporter` and `AudioImporter` and gives the values to the same core as the command line tool.
- It writes no import setting. Starting presets are shipped in `unity/Presets/`.
- It installs no `AssetPostprocessor`, so importing other folders is never affected.
- Renames use `AssetDatabase.MoveAsset`, never the file system, so the GUID is kept. All moves are validated first. The editing batch is always closed.
- The core is compiled for `netstandard2.1` into `unity/Editor/Plugins/`. Binaries are not committed.

## Consequences

The user corrects a wrong import setting with a preset and runs the check again. Installing from a Git URL does not work without the build step. CI has no Unity licence, so the EditMode tests are run by hand.

## Sources

Checked 2026-12-31.

- https://docs.unity.com/en-us/engine/6000.3/manual/assets-and-media/presets
- https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/assetpostprocessor
- Documentation bundled with com.unity.project-auditor 1.0.2
