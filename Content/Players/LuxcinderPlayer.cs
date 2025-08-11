using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
    public class LuxcinderPlayer : ModPlayer
    {
        public int shieldCooldown = 0;

        public override void ResetEffects()
        {
            // 重置冷却时间或其他效果
            shieldCooldown = 0;
        }
    }
}