# Testing

## Running

```sh
dotnet test Library.sln                # xUnit tests
```

## Policy

- Tests exercise the public API and assert returned values, thrown exceptions (`Assert.Throws`) and their messages.
- Tests are deterministic: no network, no wall clock, no dependence on test order.

## Test files

All files are in `tests/`, namespace `Trysac.UnityAssetIntake.Tests`.

- `ManifestTests.cs`: manifest parsing, size, depth and asset-count limits, and the `manifest-invalid` error.
- `MetaTests.cs`: reading import settings from `.meta` text; absent settings stay null.
- `RulesTests.cs`: the rule set (names, size, compression, colour space, normal maps, read/write, scale, audio, `no-limit`) and platform `@Platform` subjects.
- `RenameTests.cs`: rename planning, the apply idempotence, and the editing scope closed exactly once.
- `CliTests.cs`: the `import` and `validate` commands and their exit codes.
- `ProvenanceSchemaTests.cs`: provenance records and reports validated against the schema copies in `docs/schemas/`.
- `LiteralTests.cs`: the literal helpers used by the parser.
- `Fx.cs`: shared test helpers.

## Not covered

The Unity Editor adapter, play tests and the UPM package layout are not part of this version and are not tested.
