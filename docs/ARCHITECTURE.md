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

- A missing measure is null, never 0; any null measure gives verdict `not_measured` (exit 3). Empty input is `not_measured`.
- A limit missing from the limits file is the finding `no-limit`, severity error.
- The codes `TEXTURE_TOO_LARGE` and `TEXTURE_UNCOMPRESSED` are cited in messages. The threshold is size strictly greater than the limit (assumption, not yet confirmed against the u512 tool).
- Nothing is modified without `--apply`; files are moved together with their `.meta` (GUID kept), never overwritten or deleted.
- The Unity Editor adapter (AssetImporter reading, `AssetDatabase.MoveAsset`, menu item, `-executeMethod`) and the UPM package files (`Presets/`, `.meta` files) are not part of this version.
