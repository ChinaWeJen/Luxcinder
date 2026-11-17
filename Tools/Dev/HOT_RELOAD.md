# Development tools in the same repository

The independent developer Mod is now at `Tools/LuxcinderDevTools`. Development-only bridge sources are at `Tools/LuxcinderDevBridge`. Both are included when cloning Luxcinder; neither requires a separate repository.

From the repository root, run `Dev.ps1 -TmlInstall "your tModLoader install" -StageOnly`, then save and exit the game and run `Dev.ps1 -InstallStaged`. The default flavor is Development. Add `-Flavor Production` to build only the production gameplay Mod without the bridge, or `-CompileOnly` to validate compilation.

Use F10 for the panel, F8 to refresh, or `/luxdev`. Runtime profiles remain under the tModLoader save directory at `LuxcinderDevTools/Profiles/AquariusMirus.json`. The old `/luxreload` command and source `Tools/Dev/LiveTuning.json` are retired.

See `Tools/LuxcinderDevTools/README.md` for installation, sharing, supported resources and checks. Ordinary in-game rebuilding of the gameplay Mod excludes the development bridge; use the Development build entry point.
