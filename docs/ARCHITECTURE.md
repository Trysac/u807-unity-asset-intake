# Architecture

`Trysac.UnityAssetIntake` is a manifest-driven import checker for Unity assets. The core is pure (no UnityEngine reference) and is tested with `dotnet test`.

## Layers

| Part | Role |
|---|---|
| `ManifestParser` | Strict manifest parser (size limit 1,000,000 characters, JSON depth 16, at most 10,000 assets); errors carry code `manifest-invalid`. |
| `MetaReader`, `MetaSettingsSource` | Read import settings from `.meta` text only; a setting that is absent stays null (not measured). |
| `Intake`, `Rules` | Evaluate assets inside the declared folders: `name-has-space`, `name-collision`, `texture-size`, `texture-compression`, `texture-size-uncompressed`, `normal-as-colour`, `colour-space`, `read-write`, `model-scale`, `audio-settings`, `no-limit`. Platform override findings have a subject ending in `@Platform`. |
| `RenamePlanner`, `RenameApplier`, `IAssetEditor` | Pure rename plan; the applier calls `StartAssetEditing`, and `StopAssetEditing` in a `finally` block exactly once. |
| `Provenance`, `Schemas`, `SchemaValidator`, `ReportBuilder` | Records of `asset-provenance.v2` and reports of `tool-report.v1`, validated against the schemas (copies in `docs/schemas/`). |
| `Cli` | `import` and `validate` commands; exit codes 0 pass or advisory, 1 error findings, 2 usage or configuration, 3 not measured. |

## Decisions

- A missing measure is null, never 0; a null measure gives verdict `not_measured` (exit 3) unless there is also an error, which wins (exit 1). Empty input is `not_measured`.
- A limit missing from the limits file is the finding `no-limit`, severity error.
- The codes `TEXTURE_TOO_LARGE` and `TEXTURE_UNCOMPRESSED` are cited in messages. The threshold is size strictly greater than the limit (assumption, not yet confirmed against the u512 tool).
- The command line tool is read only. Renames happen only in the Unity editor, through `AssetDatabase.MoveAsset` (GUID kept), after every move has been validated.
- `unity/` is the UPM package: importer reader, `AssetDatabase` rename adapter, menu and `-executeMethod` entry. It uses the core as a compiled assembly built into `unity/Editor/Plugins/` (not committed).
- There is no `AssetPostprocessor` and no settings applier: see [ADR 0003](decisions/0003-unity-package-that-reads-and-renames-only.md).
