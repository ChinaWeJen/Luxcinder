using System;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.NPCChat.Scripting;    
using Luxcinder.Functions.Flow;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Siay
{
    public class Siay : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 25;
        }

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 70;
            NPC.aiStyle = NPCAIStyleID.Passive;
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

        public const string NPCInternalName = nameof(Siay);

        public override bool CanChat()
        {
            return true;
        }

        public override string GetChat()
        {
            var player = Main.LocalPlayer;
            DialogueLine dialogue;

            // 检测玩家是否手持调试道具
            if (player.HeldItem?.ModItem is Items.Debug.DialogueDebugger debugger)
            {
                dialogue = SiayDialogue.BuildDebugDialogue(Mod, debugger.Counter);
            }
            else if (player.HeldItem?.ModItem is Items.Debug.DialogueScriptDebugger)
            {
                FlowProfileStore.TryGet(Mod, "npcTalkMux", out FlowProfileFile profile, out _);
                NPCChatScriptAPI.Start(
                    NPC,
                    Mod,
                    "Scripts/NPC/Siay/siay_demo.luxflow",
                    entryLabel: "npcTalk",
                    defaultAvatarPath: "Luxcinder/Content/NPCs/Siay/SiayPortrait",
                    alsoToTerraChat: true,
                    profile: profile
                );
                return " ";
            }
            else
            {
                if (FlowNpcChatRouter.TryStartNpcTalk(Mod, NPC, NPCInternalName))
                    return " ";

                dialogue = SiayDialogue.BuildDialogue(Mod);
            }

            NPCChatAPI.Start(NPC, dialogue);
            return " "; // 返回非空字符串以触发对话框
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // Texture2D texture = TextureAssets.Npc[Type].Value;
            // Vector2 drawOrigin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);
            // float scale = 0.5f;


            // Main.EntitySpriteDraw(texture, NPC.Center - Main.screenPosition,
            //     NPC.frame, drawColor, NPC.rotation,
            //     drawOrigin, scale, NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

            // return false;
            return true;
        }

        public override void FindFrame(int frameHeight)
        {
            NPC.frameCounter++;
            if (NPC.frameCounter >= 6.0)
            {
                NPC.frameCounter = 0.0;

                if (NPC.ai[1] == 1)
                {
                    NPC.frame.Y += frameHeight;
                    if (NPC.frame.Y < 1 * frameHeight || NPC.frame.Y >= 10 * frameHeight)
                        NPC.frame.Y = 1 * frameHeight;
                }
                else if (NPC.velocity.Y != 0)
                {
                    NPC.frame.Y = 0 * frameHeight;
                }
                else if (NPC.velocity.X != 0)
                {
                    NPC.frame.Y += frameHeight;
                    if (NPC.frame.Y >= 24 * frameHeight)
                        NPC.frame.Y = 11 * frameHeight;
                    else if (NPC.frame.Y < 11 * frameHeight)
                        NPC.frame.Y = 11 * frameHeight;
                }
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
