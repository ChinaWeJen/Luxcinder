using Luxcinder.Content.World.JungleObservatory;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Biomes;
using Terraria.GameContent.Biomes.CaveHouse;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private readonly record struct Reservation(StructureMap Map, Rectangle Area, string Name, bool VanillaMinorStructure = false);
    private static readonly List<Reservation> reservations = new();
    private static readonly object reservationLock = new();
    private static volatile bool collecting;
    private static Rectangle? changedAfterBuild;

    private static void BeginCollecting()
    {
        lock (reservationLock)
        {
            reservations.Clear();
            changedAfterBuild = null;
            collecting = true;
        }
    }

    private static void EndCollecting()
    {
        lock (reservationLock)
        {
            collecting = false;
            reservations.Clear();
        }
    }

    internal static void RecordStructure(On_StructureMap.orig_AddProtectedStructure orig, StructureMap self, Rectangle area, int padding)
    {
        orig(self, area, padding);
        if (!collecting && pendingAudit == null) return;
        area.Inflate(padding, padding);
        lock (reservationLock)
        {
            if (collecting) reservations.Add(new(self, area, "StructureMap", (padding is 4 or 5 or 8) && IsVanillaMinorStructure(padding)));
            else if (pendingAudit is { } audit && self == GenVars.structures && audit.Site.Footprint.Any(c => c.Area.Intersects(area)))
                changedAfterBuild = area;
        }
    }

    private static bool IsVanillaMinorStructure(int padding)
    {
        // A mod can invoke the same builders. Only accept calls from the vanilla pass.
        Type builder = padding switch
        {
            4 => typeof(CampsiteBiome),
            5 => typeof(MiningExplosivesBiome),
            _ => typeof(HouseBuilder)
        };
        bool sawBuilder = false;
        foreach (var frame in new System.Diagnostics.StackTrace().GetFrames())
        {
            Type type = frame.GetMethod()?.DeclaringType;
            if (type == builder) sawBuilder = true;
            if (!sawBuilder || type == null) continue;
            if (type == typeof(WorldGen) || type.DeclaringType == typeof(WorldGen)) return true;
            if (type.Assembly != typeof(WorldGen).Assembly && !type.Assembly.IsDynamic) return false;
        }
        return false;
    }

    internal static void ResetStructures(On_StructureMap.orig_Reset orig, StructureMap self)
    {
        orig(self);
        lock (reservationLock)
            if (collecting) reservations.RemoveAll(entry => entry.Map == self);
    }

    internal static bool RegisterExclusion(Rectangle area, string name)
    {
        if (area.Width <= 0 || area.Height <= 0) return false;
        lock (reservationLock)
        {
            if (!collecting)
            {
                if (pendingAudit is not { } audit) return false;
                if (audit.Site.Footprint.Any(c => c.Area.Intersects(area))) changedAfterBuild = area;
                return true;
            }
            if (GenVars.structures == null) return false;
            reservations.Add(new(GenVars.structures, area, name));
            return true;
        }
    }

    internal static Rectangle[] GetWorldGenExclusions(Rectangle bounds, bool allowVanillaMinorStructures = false)
    {
        lock (reservationLock)
            return reservations.Where(entry => entry.Map == GenVars.structures && entry.Area.Intersects(bounds) &&
                    (!allowVanillaMinorStructures || !entry.VanillaMinorStructure))
                .Select(entry => entry.Area).ToArray();
    }

    internal static Rectangle[] GetVanillaMinorStructures(Rectangle bounds)
    {
        lock (reservationLock)
            return reservations.Where(entry => entry.VanillaMinorStructure && entry.Map == GenVars.structures && entry.Area.Intersects(bounds))
                .Select(entry => entry.Area).ToArray();
    }

    internal static bool TryGetAquaticDepths(out Rectangle bounds)
    {
        bounds = default;
        if (!ModLoader.TryGetMod("ThoriumMod", out Mod thorium)) return false;
        try
        {
            if (thorium.Call("GetAquaticDepthsBounds") is not Rectangle depths) return false;
            bounds = depths;
            return true;
        }
        catch (Exception exception)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Debug($"[WorldGen] Thorium {thorium.Version} did not supply Aquatic Depths bounds: {exception.Message}");
            return false;
        }
    }
}
