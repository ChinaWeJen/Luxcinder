#nullable enable
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs;

public class FleshGutTethered : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}

