using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs
{
    public class EchoTag : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.Webbed;
        public override void SetStaticDefaults()
        {
            BuffID.Sets.IsATagBuff[Type] = true;

            Main.debuff[Type] = true;

        }
    }
}