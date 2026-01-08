using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Common;

public class LuxModPlayer : ModPlayer
{
    public bool xianji2;
    public int SuppressIchorTicks;

    public override void ResetEffects()
    {
        if (SuppressIchorTicks > 0)
            SuppressIchorTicks--;
    }

    public override void PostUpdateBuffs()
    {
        if (SuppressIchorTicks > 0)
            Player.ClearBuff(BuffID.Ichor);
    }
}
