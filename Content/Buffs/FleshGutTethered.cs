#nullable enable
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs;

public class FleshGutTethered : ModBuff
{
    public override string Texture => "Terraria/Images/Buff_" + BuffID.Webbed;

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}
