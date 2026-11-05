using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Content.Rarities
{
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

        public static void DrawGoldOutline(SpriteBatch sb, DrawableTooltipLine line, Vector2 pos, Color color, float radius)
        {
            for(int j = 0 ; j < 8; j++)
            {
                float ang = j * MathHelper.PiOver4;
                Vector2 off = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * radius;
                ChatManager.DrawColorCodedString(sb, line.Font, line.Text, pos + off, color, line.Rotation, Vector2.Zero, Vector2.One, -1);
            }
        }
        public static void DrawGoldFace(SpriteBatch sb, DrawableTooltipLine line, Vector2 pos)
        {
            ChatManager.DrawColorCodedString(sb, line.Font, line.Text, pos, Color.White, line.Rotation, Vector2.Zero, Vector2.One, -1);
        }
    }
}
