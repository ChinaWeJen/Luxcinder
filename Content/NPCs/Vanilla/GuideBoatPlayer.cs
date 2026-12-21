using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.Vanilla;

public sealed class GuideBoatPlayer : ModPlayer
{
    private const string SaveKey = "ReceivedBoatHelp";

    internal bool ReceivedBoatHelp { get; set; }

    public override void SaveData(TagCompound tag)
    {
        if (ReceivedBoatHelp)
            tag[SaveKey] = true;
    }

    public override void LoadData(TagCompound tag) => ReceivedBoatHelp = tag.GetBool(SaveKey);
}
