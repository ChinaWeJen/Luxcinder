using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Content.Rarities
{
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

        public static void DrawNeonOutline(SpriteBatch sb, DrawableTooltipLine line, Vector2 pos, Color color, float radius)
        {
            for (int k = 0; k < 8; k++)
            {
                float ang = k * MathHelper.PiOver4;
                Vector2 off = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * radius;
                ChatManager.DrawColorCodedString(sb, line.Font, line.Text, pos + off, color, line.Rotation, Vector2.Zero, Vector2.One, -1);
            }
        }

        public static void DrawFrostFace(SpriteBatch sb, DrawableTooltipLine line, Vector2 pos)
        {
            ChatManager.DrawColorCodedString(sb, line.Font, line.Text, pos, Color.White, line.Rotation, Vector2.Zero, Vector2.One, -1);
        }
    }
}
