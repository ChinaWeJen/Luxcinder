using System.IO;
using Luxcinder.Configs;
using SubworldLibrary;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.Vanilla;

public sealed class GuideBoatWorld : ModSystem
{
    private const string SaveKey = "GeneratedWithGuideBoatSupport";
    private bool _generatedWithGuideBoatSupport;

    internal static bool CanOfferBoat => SubworldSystem.Current == null &&
        LuxcinderWorldGenConfig.Instance.EnableOlympusRange &&
        !ModContent.GetInstance<GuideBoatWorld>()._generatedWithGuideBoatSupport;

    public override void ClearWorld() => _generatedWithGuideBoatSupport = false;

    public override void PostWorldGen() => _generatedWithGuideBoatSupport = SubworldSystem.Current == null;

    public override void SaveWorldData(TagCompound tag)
    {
        if (_generatedWithGuideBoatSupport)
            tag[SaveKey] = true;
    }

    public override void LoadWorldData(TagCompound tag) => _generatedWithGuideBoatSupport = tag.GetBool(SaveKey);

    public override void NetSend(BinaryWriter writer) => writer.Write(_generatedWithGuideBoatSupport);

    public override void NetReceive(BinaryReader reader) => _generatedWithGuideBoatSupport = reader.ReadBoolean();
}
