# Particle portal arrival backup

Exact source snapshots taken before the dimensional tear replacement on 2026-11-18.
These `.cs.bak` files and this directory are excluded from compilation and mod packaging.

Restore each snapshot to its original location:

- `RaniaPortalArrivalProjectile.cs.bak` → `Content/Projectiles/Mission/RaniaPortalArrivalProjectile.cs`
- `AncientDeepLightPortalMaskSystem.cs.bak` → `Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalMaskSystem.cs`
- `RaniaPortalArrivalCinematicSystem.cs.bak` → `Content/Effects/RaniaPortalArrivalCinematicSystem.cs`

The old particle drawing helpers also remain in the projectile source, disconnected
from the new compositor. No original artwork or audio was removed.

New presentation: `PortalTearTimeline.cs` owns stage timing and the scanline contour;
`PortalTearRenderer.cs` draws the slit, electric rim, purple depth and outward rays.
The existing mask compositor clips the artwork and Rania to that same contour.

`SpaceRift.png` is a luminance recoloring of the existing `Space.png` into indigo,
violet and ice blue. The original is intact. The arrival uses this variant, then
blends back to the normal starfield over 90 ticks after ejection.
