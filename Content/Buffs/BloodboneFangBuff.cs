using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs;

public sealed class BloodboneFangBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (!player.dead && player.ownedProjectileCounts[ModContent.ProjectileType<BloodboneFang>()] > 0)
            player.buffTime[buffIndex] = 18000;
        else
        {
            player.DelBuff(buffIndex);
            buffIndex--;
        }
    }
}
