using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Rarities
{
    /// <summary>
    /// 冰之吻专属稀有度：冰蓝呼吸。名字描边/字面绘制已收敛到
    /// <see cref="Luxcinder.Common.Graphics.TooltipNameFX"/>（本类不再承载画法）。
    /// </summary>
    public class FrozenRarity : ModRarity, INameStyledRarity
    {
        public Color NameEdgeColor => new Color(100, 200, 255);
        public override Color RarityColor
        {
            get
            {
                float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f);
                return Color.Lerp(new Color(110, 180, 255), Color.White, pulse * 0.55f);
            }
        }
    }
}
