using System;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Functions.Net;
using Luxcinder.Functions.NPCChat2.Runtime;
using Luxcinder.Functions.UISystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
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

        public override bool CanChat() => true;

        public override bool CheckActive() => false;

        public override string GetChat()
        {
            // 调试器：手持调试道具时打开脚本选择 UI
            if (Main.LocalPlayer.HeldItem?.type == ModContent.ItemType<DialogueScriptDebugger>())
            {
                var layer = LuxUISystem.GetUI<DebugDialogueLayer>();
                layer.SetNPC(NPC);
                LuxUISystem.SetActive<DebugDialogueLayer>(true);
                Main.CloseNPCChatOrSign();
                return " ";
            }

            // Multiplayer: server decides (turn-in + stage), client only requests.
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                LuxNet.RequestSiayDialogue(ModContent.GetInstance<Luxcinder>(), NPC.whoAmI);
                return " ";
            }

            // Singleplayer: auto turn-in before selecting script.
            SiayHelpBooksTurnIn.TryAutoTurnInAndMaybeComplete(Main.LocalPlayer, out _);

            // 根据任务状态选择脚本
            string scriptPath = SiayDialogueSelector.GetDialogueScriptPath();

            if (DialogueAPI.Start(scriptPath, NPC))
                return " ";

            // 回退到默认消息
            Main.npcChatText = "（希娅沉默不语）";
            return " ";
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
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

