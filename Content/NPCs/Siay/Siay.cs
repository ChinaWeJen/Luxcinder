using System;
using Luxcinder.Functions.Flow.NpcTalk;
using Luxcinder.Functions.NPCChat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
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

        public override string GetChat()
        {
            if (NpcTalkService.TryStartNpcTalk(Mod, NPC, NPCInternalName))
                return " ";

            const string defaultPortrait = "Luxcinder/Content/NPCs/Siay/SiayPortrait";
            var line = new DialogueLine(
                    () => $"[NpcTalk] 未找到或无法启动脚本：{NPCInternalName}\n" +
                          $"请检查 `Content/NPCs/Siay/{NPCInternalName}.json` 与 `Content/NPCs/Siay/{NPCInternalName}.luxscript`。\n" +
                          $"你也可以在存档目录下用 override 覆盖：\n" +
                          $"- `{Terraria.Main.SavePath}/Mods/{Mod.Name}/defs/NPCs/Siay/{NPCInternalName}.json`\n" +
                          $"- `{Terraria.Main.SavePath}/Mods/{Mod.Name}/flow/NPCs/Siay/{NPCInternalName}.luxscript`",
                    defaultPortrait
                )
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(NPC, line);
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
