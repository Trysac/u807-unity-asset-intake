# Engine evidence, 2027-01-01

- Level: **L2**
- Engine: Unity 6000.3.27f1
- System: Windows 11
- Tool commit: `33fb6386`, or the last commit before it for the cases run earlier that day

The level holds only for this engine and version.

| Case | Expected | Observed |
|---|---|---|
| Five correct assets: two textures, a normal map, a model, a sound | pass, no warning, valid record | pass, exit 0, five valid records |
| Uncompressed 8K texture, normal map marked as colour, name with spaces | fail | the three defects reported, exit 1 |
| The same asset recorded by this tool and by `u801-ue-asset-intake-toolset` | same record except tool and date | only `tool` and `created_at` differ, in all five records |
| Same manifest in the editor and on the command line | same report | same report |
| EditMode tests of the package | pass | 9 of 9 |

## Reports

Reports written by the tool in these runs:

- [good.report.json](good.report.json)
- [bad.report.json](bad.report.json)

## Limits

- The comparison with `u801` gave the same field values to its record builder. The files were not imported in Unreal for it.
- All assets are generated.
