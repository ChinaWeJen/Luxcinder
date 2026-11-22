using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Content.World.NightmareCorruption;
namespace NightmareTerrainProbe;
public sealed class NightmareTerrainProbe : Mod { }
public sealed class ZProbeSystem : ModSystem
{
    public override void PreWorldGen() { WorldGen.crimson = false; WorldGen.WorldGenParam_Evil = 0; }
    public override void PostWorldGen()
    {
        string output = Path.Combine(Main.SavePath, "NightmareTerrainProbe");
        Directory.CreateDirectory(output);
        bool success = NightmarePlaceCorruptionGen.HasNebulaArena;
        var arena = NightmarePlaceCorruptionGen.BuildingBounds;
        var core = NightmarePlaceCorruptionGen.BuildingCenter;
        File.WriteAllText(Path.Combine(output, $"world-{Main.maxTilesX}.json"), JsonSerializer.Serialize(new {
            success, arena = arena.ToString(), core = new[] { core.X, core.Y },
            spores = NightmarePlaceCorruptionGen.ScanSporePositions().Select(p => new[] { p.X, p.Y }),
            failure = NightmareArenaWorldGen.LastFailureSummary,
            movement = success ? NativeMovementChecks.Run() : null
        }));
    }
}
