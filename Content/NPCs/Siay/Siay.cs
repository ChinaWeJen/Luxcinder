using System;
using System.Collections.Generic;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Functions.MissionSystem;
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
        private const string DialoguePath = "Content/NPCs/Siay/Dialogues/";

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
            // 调试器：手持调试道具时打开脚本选择 UI
            if (Main.LocalPlayer.HeldItem?.type == ModContent.ItemType<DialogueScriptDebugger>())
            {
                var layer = LuxUISystem.GetUI<DebugDialogueLayer>();
                layer.SetNPC(NPC);
                LuxUISystem.SetActive<DebugDialogueLayer>(true);
                Main.CloseNPCChatOrSign();
                return " ";
            }

            // 注册动作回调
            RegisterDialogueCallbacks();

            // 根据任务状态选择脚本
            string scriptPath = GetDialogueScript();

            if (DialogueAPI.Start(scriptPath, NPC))
                return " ";

            // 回退到默认消息
            Main.npcChatText = "（希娅沉默不语）";
            return " ";
        }

        /// <summary>
        /// 根据任务状态选择对话脚本
        /// </summary>
        private string GetDialogueScript()
        {
            // 按优先级检查任务状态（从后往前）
            if (MissionAPI.CanComplete(SiayMissions.Shimmer))
                return DialoguePath + "Phase5_Return";

            if (MissionAPI.CanComplete(SiayMissions.Chase) ||
                (MissionAPI.IsCompleted(SiayMissions.Chase) && !MissionAPI.IsAccepted(SiayMissions.Shimmer)))
                return DialoguePath + "Phase4_BossKilled";

            if (MissionAPI.CanComplete(SiayMissions.Tower) ||
                (MissionAPI.IsCompleted(SiayMissions.Tower) && !MissionAPI.IsAccepted(SiayMissions.Chase)))
                return DialoguePath + "Phase3_TowerDone";

            if (MissionAPI.CanComplete(SiayMissions.Help) ||
                (MissionAPI.IsCompleted(SiayMissions.Help) && !MissionAPI.IsAccepted(SiayMissions.Tower)))
                return DialoguePath + "Phase2_HelpDone";

            if (!MissionAPI.IsAccepted(SiayMissions.Help))
                return DialoguePath + "Phase1_Meet";

            // 任务进行中 - 闲置对话
            if (!MissionAPI.IsCompleted(SiayMissions.Help))
                return DialoguePath + "InProgress_01";

            return GetRandomIdleScript();
        }

        /// <summary>
        /// 获取解锁的闲置对话并随机选择
        /// </summary>
        private string GetRandomIdleScript()
        {
            var unlockedIdles = GetUnlockedIdleDialogues();
            if (unlockedIdles.Count == 0)
                return DialoguePath + "Idle_01"; // 默认

            int index = Main.rand.Next(unlockedIdles.Count);
            return unlockedIdles[index];
        }

        /// <summary>
        /// 根据任务进度获取已解锁的闲置对话列表
        /// </summary>
        private List<string> GetUnlockedIdleDialogues()
        {
            var list = new List<string>();

            // 每完成一个阶段任务，解锁两句闲置对话；阶段 1 未完成前不解锁任何闲置剧情
            if (MissionAPI.IsCompleted(SiayMissions.Help))
            {
                list.Add(DialoguePath + "Idle_01");
                list.Add(DialoguePath + "Idle_02");
            }

            if (MissionAPI.IsCompleted(SiayMissions.Tower))
            {
                list.Add(DialoguePath + "Idle_03");
                list.Add(DialoguePath + "Idle_04");
            }

            if (MissionAPI.IsCompleted(SiayMissions.Chase))
            {
                list.Add(DialoguePath + "Idle_05");
                list.Add(DialoguePath + "Idle_06");
            }

            if (MissionAPI.IsCompleted(SiayMissions.Shimmer))
            {
                list.Add(DialoguePath + "Idle_07");
                list.Add(DialoguePath + "Idle_08");
            }

            return list;

            // 完成任务2（建造塔）后解锁闲置对话
            // 如果还没完成塔，但任务进行中，也给一个基础闲置
        }

        /// <summary>
        /// 注册对话动作回调（静态版本，供调试器使用）
        /// </summary>
        public static void RegisterDialogueCallbacksStatic()
        {
            Mod mod = Terraria.ModLoader.ModContent.GetInstance<Luxcinder>();

            // 添加任务
            DialogueActionRegistry.OnAddMission = missionId =>
            {
                MissionAPI.Accept(missionId);
            };

            // 完成任务（通过检查条件）
            DialogueActionRegistry.OnAccomplishMission = missionId =>
            {
                MissionAPI.Complete(missionId);
            };

            // 立即完成任务
            DialogueActionRegistry.OnCompleteMission = missionId =>
            {
                MissionAPI.Complete(missionId);
            };

            // 给予物品
            DialogueActionRegistry.OnGiveItem = (itemType, stack) =>
            {
                // 尝试解析物品类型
                if (int.TryParse(itemType, out int itemId))
                {
                    Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), itemId, stack);
                }
                else
                {
                    // 尝试通过名称查找
                    var modItem = mod.Find<ModItem>(itemType);
                    if (modItem != null)
                    {
                        Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), modItem.Type, stack);
                    }
                    else
                    {
                        mod.Logger.Warn($"[Siay] 无法找到物品: {itemType}");
                    }
                }
            };
        }

        /// <summary>
        /// 注册对话动作回调
        /// </summary>
        private void RegisterDialogueCallbacks()
        {
            RegisterDialogueCallbacksStatic();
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

