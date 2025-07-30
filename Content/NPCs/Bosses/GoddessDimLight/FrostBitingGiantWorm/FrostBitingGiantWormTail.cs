﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿﻿using Microsoft.Xna.Framework;
using Terraria;


using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.FrostBitingGiantWorm;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.FrostBitingGiantWorm;

    internal class FrostBitingGiantWormTail : ModNPC
    {
        private bool EnteredPortal = false;
        private FrostBitingGiantWormBody HeadNPC;
        
        public override void SetStaticDefaults()
        {
            NPC.damage = 24;
            NPC.defense = 0;
        }

        public override void SetDefaults()
        {
            NPC.width = 16;
            NPC.height = 18;
            NPC.scale = 1.0f;
            NPC.aiStyle = -1;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
        }

        public override void AI()
        {
            // 尾部跟随逻辑
            if (NPC.ai[1] <= 0f)
            {
                NPC.active = false;
                return;
            }

            NPC parent = Main.npc[(int)NPC.ai[1]];
            if (!parent.active)
            {
                NPC.active = false;
                return;
            }

            Vector2 direction = parent.Center - NPC.Center;
            float distance = direction.Length();
            direction.Normalize();

            // 计算理想间距
            float segmentDistance = (parent.width + NPC.width) * 0.5f * 0.8f;
            
            // 平滑跟随
            if (distance > segmentDistance)
            {
                float speedFactor = MathHelper.Clamp((distance - segmentDistance) / 50f, 0.1f, 1f);
                NPC.velocity = direction * speedFactor * parent.velocity.Length();
            }
            else
            {
                NPC.velocity = Vector2.Lerp(NPC.velocity, Vector2.Zero, 0.1f);
            }

            // 平滑旋转
            float targetRotation = direction.ToRotation() + MathHelper.PiOver2;
            NPC.rotation = NPC.rotation.AngleLerp(targetRotation, 0.2f);

            // 网络同步
            if (Main.netMode == NetmodeID.Server && NPC.netUpdate)
            {
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
            }
        }

        public override void FindFrame(int frameHeight)
        {
            NPC.frame.Y = 0;
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/GoddessDimLight/FrostBitingGiantWorm/FrostBitingGiantWormTail").Value;
            Vector2 drawPos = NPC.Center - screenPos;
            spriteBatch.Draw(texture, drawPos, NPC.frame, drawColor, NPC.rotation, NPC.frame.Size() / 2, NPC.scale, SpriteEffects.None, 0f);
            return false;
        }


            }
        
