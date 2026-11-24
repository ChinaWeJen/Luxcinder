# Portal elastic rebound regressions

Run `dotnet run --project Tools/PortalReboundTests/PortalReboundTests.csproj` from the repository root. The host links the production player controller and contact rules. It covers left-to-right swept contact, the 34-tick compression, release impulse, pose cleanup, collision/source gates, the per-player six-tile retreat and fresh crossing, server authority, duplicate messages and late-join snapshots. It does not simulate Terraria terrain resolution or real multiplayer transport.

The impact and wake in `Assets/Shaders/AncientPortalRebound.fx` are local fields drawn over the building. `AncientPortalTear.fx` deforms the clipped aperture interior, preserving the compression on the first release frame before the refraction wave spreads. Rebuild the changed XNB using `Tools/fxc/rebuild-xnb.ps1 -NoPreshaders`.

The swept leading-edge contact is stored separately from the player's body-center anchor. Charge holds the player at that contact height, allowing only a small horizontal tremor. Release starts at the same body anchor; the impact ring, material ripple, light and sound use the stored surface contact. Both coordinates are replicated to clients. Regression cases cover low, middle and high diagonal approaches to prevent a return to a fixed central attraction point.
