using System;
using System.Collections.Generic;
using Humanizer;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.NPCChat.Nodes;
using Luxcinder.Functions.UISystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Sylvia
{
    public class Sylvia : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 25;
        }

        private NPCChatControlFlow _flow;

        public NPCChatControlFlow GetFlow
        {
            get
            {
                if (_flow == null) RefreshDialogue();
                return _flow;
            }
        }

        public void RefreshDialogue()
        {
            _flow = SylviaDialogue.BuildFlow(Mod);
        }

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 70;
            NPC.aiStyle = 7;
            NPC.damage = 10;
            NPC.defense = 15;
            NPC.lifeMax = 250;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.knockBackResist = 0.5f;
            NPC.friendly = true;
            NPC.townNPC = true;
            NPC.noGravity = false;
            NPC.noTileCollide = false;
            NPC.rarity = 1;
            NPC.value = Item.buyPrice(0, 5, 0, 0);
        }

        public const string NPCInternalName = nameof(Sylvia);

        public override bool CanChat()
        {
            return true;
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D texture = TextureAssets.Npc[Type].Value;
            Vector2 drawOrigin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);
            float scale = 0.5f; // 全局缩小50%
            
            Main.EntitySpriteDraw(texture, NPC.Center - Main.screenPosition,
                NPC.frame, drawColor, NPC.rotation, 
                drawOrigin, scale, NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
                
            return true; // 保留默认绘制
        }

        public override void FindFrame(int frameHeight)
        {
            NPC.frameCounter++;
            if (NPC.frameCounter >= 6.0)
            {
                NPC.frameCounter = 0.0;

                // 投掷动作检测(帧1-4)
                if (NPC.ai[1] == 1)  // 假设使用ai[1]作为投掷标志
                {
                    NPC.frame.Y += frameHeight;
                    if (NPC.frame.Y < 1 * frameHeight || NPC.frame.Y >= 10 * frameHeight)
                        NPC.frame.Y = 1 * frameHeight;
                }
                // 掉落状态(帧5)
                else if (NPC.velocity.Y != 0)
                {
                    NPC.frame.Y = 0 * frameHeight;
                }
                // 行走动画(帧6-18)
                else if (NPC.velocity.X != 0)
                {
                    NPC.frame.Y += frameHeight;
                    if (NPC.frame.Y >= 24 * frameHeight)
                        NPC.frame.Y = 11 * frameHeight;
                    else if (NPC.frame.Y < 11 * frameHeight)
                        NPC.frame.Y = 11 * frameHeight;
                }
                // 站立(帧0)
                else
                {
                    NPC.frame.Y = 0;
                }
            }
        }

        public override void AI()
        {
            if (NPC.velocity.X > 0)
                NPC.spriteDirection = -1;
            else if (NPC.velocity.X < 0)
                NPC.spriteDirection = 1;
        }
    }
}