# unity-asset-intake

> **Maturity: L1.** The core and the command line tool are tested with `dotnet test`. The Unity package was compiled and its EditMode tests were run locally in Unity 6000.3.27f1 on Windows; CI does not run Unity.

Manifest-driven verdict on Unity asset imports: names, size, compression, scale, colour space, collisions, plus a provenance record (origin, plan, prompt reference, licence, source, cost) per asset.

## Install

Command line tool, without Unity (needs the .NET 10 SDK):

```
dotnet run --project cli -- import manifest.json --json --root path/to/UnityProject
```

Unity package (Unity 6000.3 or later). The compiled core is not committed, so build it once before you add the package:

```
dotnet publish src/Library.csproj -c Release -f netstandard2.1 -o unity/Editor/Plugins
```

Then add `"com.trysac.unity-asset-intake": "file:path/to/unity-asset-intake/unity"` to `Packages/manifest.json`.

As a library: `dotnet add reference path/to/src/Library.csproj`.

## Usage

```csharp
using Trysac.UnityAssetIntake;
var manifest = ManifestParser.Parse(File.ReadAllText("manifest.json"));
var source = new MetaSettingsSource(p => File.Exists(p + ".meta") ? File.ReadAllText(p + ".meta") : null);
var result = Intake.Evaluate(manifest, source);
Console.WriteLine($"{result.Verdict} exit={result.ExitCode}");
```

Command line: `import manifest.json [--json] [--records] [--root DIR]` and `validate manifest.json`. It reads each asset's `.meta` file and never changes anything; `--apply` is refused with exit code 2, because only the Unity editor can rename an asset safely. The output is a verdict and a summary for people, then the report as one JSON line with `--json`, the records as one JSON line with `--records`, and one `plan:` line per proposed rename. Platform names are the ones Unity uses (`Standalone`, `Android`, `iOS`, `WebGL`); `iPhone` is read as `iOS`.

In Unity:

- `Tools > Asset Intake > Check Manifest...` prints the findings and the proposed renames.
- `Tools > Asset Intake > Apply Renames...` asks for confirmation and renames through `AssetDatabase`, so GUIDs and references are kept.
- Batch mode: `Unity -batchmode -quit -projectPath DIR -executeMethod Trysac.UnityAssetIntake.Editor.IntakeCommand.Run -intakeManifest FILE [-intakeReport FILE] [-intakeRecords FILE] [-intakeApply]`.

Exit codes of both commands: 0 pass or advisory, 1 error findings, 2 usage or configuration (`manifest-invalid`), 3 not measured.

## Manifest

Folders in scope, limits per type (`max_size`, `require_compression`, `colour_space`, `read_write`, `scale`, `audio_load_type`, per-platform overrides) and per asset `path`, `type`, `origin`, `plan`, `prompt_ref`, `license`, `source_url`, optional `cost`. Limit values in your manifest are yours; any limits in this repository's tests are examples only. A limit missing from the limits file is reported as `no-limit` with severity error. Platform override findings have a subject ending in `@Platform`.

## Unity Presets and Project Auditor

This tool writes no import setting and installs no `AssetPostprocessor`. `unity/Presets/` has starting presets for colour textures, normal maps, models and audio: apply them by hand or as default presets. Use Unity Presets to set import settings and Project Auditor to list texture, mesh and audio import data; use this tool for the manifest verdict and provenance.

## Related tool

[u512-unity-asset-auditor](https://github.com/Trysac/u512-unity-asset-auditor) audits the assets of a whole project. This tool only checks the files declared in a manifest and records where they came from.

## Contracts

Schemas `asset-provenance.v2` and `tool-report.v1` are in `docs/schemas/`.

## Security

See [docs/SECURITY.md](docs/SECURITY.md).

## License

MIT
