# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Added manifest-driven Unity asset intake: name, size, compression, scale and colour rules per type and platform, rename planning, provenance records (asset-provenance.v2) and tool reports (tool-report.v1) with exit codes 0, 1, 2 and 3.
- Added the Unity package (`unity/`): importer reader, GUID-safe renames, menu and `-executeMethod` entry, starting presets and EditMode tests.
- Added the `asset-intake` command line project (`cli/`).
- The command line tool refuses `--apply`; renames are made only by the Unity editor.
- Contract schemas are exact copies of the originals, checked by SHA-256.
- Initial project structure from the factory utility template.
