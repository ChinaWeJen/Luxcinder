using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Rarities
{
    /// <summary>
    /// 源灵之弓专属稀有度：金边暖白呼吸。名字描边/字面绘制已收敛到
    /// <see cref="Luxcinder.Common.Graphics.TooltipNameFX"/>（本类不再承载画法）。
    /// </summary>
    public class SourceSpiritRarity : ModRarity, INameStyledRarity
    {
        public Color NameEdgeColor => new Color(255, 205, 110);

        public override Color RarityColor
        {
            get
            {
                float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f);
                return Color.Lerp(new Color(255, 205, 110), Color.White, pulse * 0.55f);
            }
        }
    }
}
