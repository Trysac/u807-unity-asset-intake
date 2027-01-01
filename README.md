# unity-asset-intake

> **Maturity: L1. This tool was not tested inside Unity.** The pure core is tested with `dotnet test`; the Unity Editor adapter, the UPM package layout and the `Presets/` files are not part of this version.

Manifest-driven verdict on Unity asset imports: names, size, compression, scale, colour space, collisions, plus a provenance record (origin, plan, prompt reference, licence, source, cost) per asset.

## Install

From the repository until the package is published:

```
dotnet add reference path/to/src/Library.csproj
```

## Usage

```csharp
using Trysac.UnityAssetIntake;
var manifest = ManifestParser.Parse(File.ReadAllText("manifest.json"));
var source = new MetaSettingsSource(p => File.Exists(p + ".meta") ? File.ReadAllText(p + ".meta") : null);
var result = Intake.Evaluate(manifest, source);
Console.WriteLine($"{result.Verdict} exit={result.ExitCode}");
```

Command line entry point `Cli.Run`: `import manifest.json [--apply] [--json] [--records] [--root DIR]` and `validate manifest.json`. Exit codes: 0 pass or advisory, 1 error findings, 2 usage or configuration (`manifest-invalid`), 3 not measured. Nothing is modified without `--apply`; `--apply` moves a file together with its `.meta` and never overwrites or deletes.

## Manifest

Folders in scope, limits per type (`max_size`, `require_compression`, `colour_space`, `read_write`, `scale`, `audio_load_type`, per-platform overrides) and per asset `path`, `type`, `origin`, `plan`, `prompt_ref`, `license`, `source_url`, optional `cost`. Limit values in your manifest are yours; any limits in this repository's tests are examples only. A limit missing from the limits file is reported as `no-limit` with severity error. Platform override findings have a subject ending in `@Platform`.

## Unity Presets and Project Auditor

This tool writes no import setting. Use Unity Presets (set as default presets by folder) to set import settings and Project Auditor to list texture, mesh and audio import data; use this tool for the manifest verdict and provenance.

## Contracts

Schemas `asset-provenance.v2` and `tool-report.v1` are in `docs/schemas/`.

## Security

See [docs/SECURITY.md](docs/SECURITY.md).

## License

MIT
