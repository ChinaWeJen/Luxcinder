using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Tiles.Building.RuinsBuilding;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission.One
{
    public class EndlessFairytale : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Orange;
            Item.value = Item.buyPrice(0, 15, 0, 0);
        }

        public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
        {
            Texture2D texture = Terraria.GameContent.TextureAssets.Item[Type].Value;
            Color glowColor = Color.Lerp(Color.Orange, Color.LightGoldenrodYellow, (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f) * 0.5f + 0.5f) * 0.6f;
            
            spriteBatch.Draw(texture, position, frame, glowColor, 0f, origin, scale, SpriteEffects.None, 0f);

            float rotation = Main.GlobalTimeWrappedHourly * 1.2f;
            float radius = 12f * scale + (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2f) * 4f;
            Vector2 offset = new Vector2((float)Math.Cos(rotation), (float)Math.Sin(rotation)) * radius;

            spriteBatch.Draw(texture, position + offset, frame, new Color(255, 180, 60, 150) * 0.7f,
                rotation, origin, scale * 0.45f, SpriteEffects.None, 0f);
        }

        public override void UpdateInventory(Player player)
        {
            if (Main.rand.NextBool(12))
            {
                Vector2 position = player.Center + new Vector2(Main.rand.Next(-40, 40), Main.rand.Next(-40, 40));
                Dust dust = Dust.NewDustPerfect(position, DustID.Torch, Vector2.Zero);
                dust.noGravity = true;
                dust.scale = 1.6f;
            }
        }

        public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
            ref float rotation, ref float scale, int whoAmI)
        {
            RuinsRewardGlow.Draw(spriteBatch, Item.Center, 0.72f, new Color(226, 183, 116), Color.White);
            return true;
        }

        public override void Update(ref float gravity, ref float maxFallSpeed)
        {
            Lighting.AddLight(Item.Center, new Vector3(0.30f, 0.21f, 0.12f));
        }

        public override bool OnPickup(Player player)
        {
            RuinsRestorationWorldSystem.MarkRewardClaimed(Type);
            return true;
        }
    }
}
