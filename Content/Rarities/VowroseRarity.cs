using Microsoft.Xna.Framework;
using Luxcinder.Systems.Vowrose;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Rarities
{
    /// <summary>
    /// 誓约玫瑰专属稀有度（1+2 混合的核心）：颜色随当前玩家手持武器的职业实时联动——
    /// 大圈暗警示色 ↔ 小圈亮庇护色之间呼吸（与脚下双圈同源同款呼吸曲线），
    /// 主题="誓约回应你手中的武器"：拿剑是近战暗红，拿杖是魔法色。
    /// </summary>
    public class VowroseRarity : ModRarity
    {
        public override Color RarityColor
        {
            get
            {
                VowroseClass cls = VowroseAuraRules.GetClass(Main.LocalPlayer);
                VowroseAuraPalette.GetColors(cls, out Color outer, out Color inner);
                float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f);
                return Color.Lerp(outer, inner, pulse * 0.55f);
            }
        }
    }
}
