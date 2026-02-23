using System.Collections.Generic;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Projectiles.NightmareCore.Weapon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
    public class BitterProjectile : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/Projectiles/NightmareCore/Weapon/BitterProjectile";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.IsAWhip[Type] = true;
        }

        public override void SetDefaults()
        {
            Projectile.DefaultToWhip();

            Projectile.WhipSettings.Segments = 16; // 这是鞭子的段数
            Projectile.WhipSettings.RangeMultiplier = 1.5f;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            Main.player[Projectile.owner].MinionAttackTargetNPC = target.whoAmI;
            var player = Main.player[Projectile.owner];

            target.AddBuff(ModContent.BuffType<EchoTag>(), 300);
            //if (target.HasBuff<EchoTag>())
            //{
            //    if (Main.netMode != NetmodeID.MultiplayerClient)
            //    {
            //        Projectile.NewProjectile(
            //            player.GetSource_ItemUse(player.HeldItem),
            //            target.Center,
            //            Vector2.Zero,
            //            ModContent.ProjectileType<BitterEcho>(),
            //            20,
            //            2f,
            //            player.whoAmI
            //        );
            //    }
            //}
        }

        private void DrawLine(List<Vector2> list)
        {
            Texture2D texture = TextureAssets.FishingLine.Value;
            Rectangle frame = texture.Frame();
            Vector2 origin = new Vector2(frame.Width / 2, 2);

            Vector2 pos = list[0];
            for (int i = 0; i < list.Count - 1; i++)
            {
                Vector2 element = list[i];
                Vector2 diff = list[i + 1] - element;

                float rotation = diff.ToRotation() - MathHelper.PiOver2;
                Color color = Lighting.GetColor(element.ToTileCoordinates(), Color.White);
                Vector2 scale = new Vector2(1, (diff.Length() + 2) / frame.Height);

                Main.EntitySpriteDraw(texture, pos - Main.screenPosition, frame, color, rotation, origin, scale, SpriteEffects.None, 0);

                pos += diff;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            List<Vector2> list = new List<Vector2>();
            Projectile.FillWhipControlPoints(Projectile, list);

            //DrawLine(list);

            Main.DrawWhip_WhipBland(Projectile, list);
            return false;
        }
    }
}
