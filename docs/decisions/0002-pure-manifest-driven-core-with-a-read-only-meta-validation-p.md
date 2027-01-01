# Pure manifest-driven core with a read-only .meta validation path

Status: accepted (generated, pending human review)

## Context

Unity import settings are set with Presets and listed by Project Auditor, but nothing gives one verdict on names, limits, collisions and provenance. The check must also run without the Unity editor in CI, and must never modify assets without an explicit apply step.

## Decision

Implement a pure C# core (manifest parser, .meta reader, rules, rename planner, provenance and report builders with schema validation) that reads settings through IImportSettingsSource and renames through IAssetEditor. The engine-free command reads only files and .meta text; an unreadable setting is null and gives not_measured (exit 3). The rename applier opens the editing batch and closes it in a finally block. Contract schemas are embedded as constants and checked by a small built-in validator, so no dependency is needed.

## Consequences

The core is testable with dotnet test and needs no Unity. The Unity Editor adapter and UPM package files still have to be written and are untested in Unity (L1). The u512 threshold semantics are assumed (strictly greater than the limit) until shared fixtures confirm them. The schema validator supports only the keywords the two contracts use.
