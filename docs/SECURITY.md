# Security notes

## Threat model

`Trysac.UnityAssetIntake` is a pure library without network access. It reads manifest text and `.meta` text supplied by the caller; the command line tool only reads files. The Unity package renames assets through `AssetDatabase`, and only on an explicit order.

Defended:

- **Oversized or deeply nested manifests**: the parser rejects input above 1,000,000 characters, JSON depth above 16 and more than 10,000 assets, with code `manifest-invalid`.
- **Unsafe asset paths**: relative paths containing `..`, drive letters or backslashes are rejected by the schema checks; the report uses paths relative to the checked root.
- **Unintended modification**: the command line tool changes nothing and refuses `--apply`; the Unity package renames only with `-intakeApply` or after the menu confirmation, checks every move before the first one, and never overwrites or deletes; a rename batch closes the editing scope in a `finally` block.
- **Invalid provenance or report output**: records and reports are validated against the schema copies before use.

Not defended:

- **Hostile files on disk**: the library does not sandbox reads of the files it is pointed at; the caller chooses the paths.
- **Symbolic links and race conditions** between the check and the rename are not handled.
- **Secrets or personal data** placed in manifest fields (for example in `source_url`) are copied into reports unchanged.
- **Cost values** are stored as supplied; the tool does not verify invoices.

## Supply chain

Base class library only, no third-party runtime dependency. Build-time and CI gates (vulnerability audit, secret scanning, analyzers) are described in [STACK.md](STACK.md) and [TESTING.md](TESTING.md).

## Publishing

Releases are git tags; publishing to nuget.org needs an account and an API key, which are never stored in the repository.

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
