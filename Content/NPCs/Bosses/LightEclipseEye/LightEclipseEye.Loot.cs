using Luxcinder.Content.Items.BOSS_Booty.LightEclipseEye;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.LightEclipseEye;

public partial class LightEclipseEye
{
    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.MasterModeDropOnAllPlayers(ModContent.ItemType<LightEclipseEyeTreasureChest>(), 1));
    }
}
