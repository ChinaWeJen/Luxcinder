using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Tiles.Building.RuinsBuilding;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission.One
{
    public class ReversedPrayer : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Cyan;
            Item.value = Item.buyPrice(0, 20, 0, 0);
        }

        public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
        {
            Texture2D texture = Terraria.GameContent.TextureAssets.Item[Type].Value;

            float angle = Main.GlobalTimeWrappedHourly * 1.5f;
            float radius = 16f * scale + (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f) * 5f;
            Vector2 offset = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius;

            spriteBatch.Draw(texture, position + offset, frame,
                new Color(100, 220, 255, 100) * 0.7f,
                angle, origin, scale * 0.35f, SpriteEffects.None, 0f);
        }

        public override void UpdateInventory(Player player)
        {
            if (Main.rand.NextBool(10))
            {
                Vector2 position = player.Center + new Vector2(Main.rand.Next(-40, 40), Main.rand.Next(-40, 40));
                Dust dust = Dust.NewDustPerfect(position, DustID.PurpleTorch, Main.rand.NextVector2Circular(1f, 1f));
                dust.noGravity = true;
                dust.scale = 1.8f;
                dust.velocity *= 0.5f;
            }
        }

        public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
            ref float rotation, ref float scale, int whoAmI)
        {
            RuinsRewardGlow.Draw(spriteBatch, Item.Center, 0.72f, new Color(181, 147, 224), Color.White);
            return true;
        }

        public override void Update(ref float gravity, ref float maxFallSpeed)
        {
            Lighting.AddLight(Item.Center, new Vector3(0.22f, 0.16f, 0.32f));
        }

        public override bool OnPickup(Player player)
        {
            RuinsRestorationWorldSystem.MarkRewardClaimed(Type);
            return true;
        }
    }
}
