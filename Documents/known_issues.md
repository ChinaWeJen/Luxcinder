# Known Issues

## bug1: Missing legacy mission help asset (fixed)

`Content/Menu/ModListIconGlowSystem.cs` now requests the real asset path
`Luxcinder/Content/Menu/ModManagementTextures/Help`, and
`Content/Menu/ModManagementTextures/Help.png` exists. The old
`Functions/MissionSystem/Assets/UI/Help` path remains only as a guarded fallback
for older resource layouts.

Verified by source inspection and a successful full mod build/package.

## bug2: Flow parser test references a missing script (fixed)

The test used to expect `Content/NPCs/Rania/Rania.luxscript`, which does not exist and
belongs to neither the current `.luxscript2` dialogue format nor the Flow test
fixtures. It now validates the dedicated
`Tools/FlowTests/Luxcinder.FlowScript.Tests/Fixtures/Rania.luxscript` fixture.

## bug3: LuxScriptLint cannot build its main-project reference (fixed)

`Tools/LuxScriptLint/LuxScriptLint.csproj` now references the standalone
`Shared/LuxScriptCore/Luxcinder.LuxScript.Core.csproj` project. The lint tool no
longer traverses the tModLoader project, so it builds as a normal .NET 8 tool.
