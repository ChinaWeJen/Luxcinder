using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs;

public sealed class GloomHaven : ModBuff
{
    private const int NightLifeRegenBonus = 4;

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (Main.dayTime)
        {
            player.DelBuff(buffIndex);
            buffIndex--;
            return;
        }

        player.lifeRegen += NightLifeRegenBonus;
    }
}
