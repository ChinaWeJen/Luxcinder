using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang
{
    [AutoloadBossHead] // 这允许Boss显示自定义头像
    public class FleshSacrificedFang : ModNPC
    {
        // AI状态枚举
        private enum AIState
        {
            Phase1,    // 第一阶段：基础行为模式
            Phase2,    // 第二阶段：增强行为模式
            Phase3,    // 第三阶段：狂暴行为模式
            Charging,  // 冲撞状态：向玩家发起冲刺
            Returning  // 归位状态：冲撞后返回原点
        }

        // 冲撞相关变量
        private Vector2 chargeTarget; // 冲撞目标位置(玩家位置)
        private int chargeCooldown;   // 冲撞冷却计时器(单位：游戏刻，60刻=1秒)
                                      // 建议值：180 = 3秒冷却

        private AIState CurrentAIState
        {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        public override void SetStaticDefaults()
        {

            Main.npcFrameCount[Type] = 7; // 7帧动画
            NPCID.Sets.MPAllowedEnemies[Type] = true; // 允许在多人游戏中生成
            NPCID.Sets.BossBestiaryPriority.Add(Type); // Boss图鉴优先级
            
            // 设置Boss音乐
            // Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/FleshSacrificedFangTheme");
        }

        public override void SetDefaults()
        {
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/Blood/FoulAbyssEcho");
            NPC.width = 150;
            NPC.height = 150;
            NPC.lifeMax = 7500;
            NPC.damage = 25;
            NPC.defense = 20;
            NPC.knockBackResist = 0.03f;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = Item.buyPrice(0, 10, 0, 0);
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.npcSlots = 15f; // 更高的值意味着更不容易被其他NPC挤掉
            NPC.aiStyle = -1; // 自定义AI
            NPC.scale = 1.2f;
        }

        // Boss主AI逻辑
        public override void AI()
        {
            // 确保Boss有目标(玩家)
            if (NPC.target < 0 || NPC.target == 255 || Main.player[NPC.target].dead || !Main.player[NPC.target].active)
            {
                NPC.TargetClosest(); // 自动寻找最近的有效玩家
            }

            Player player = Main.player[NPC.target];
            if (player.dead)
            {
                // 玩家死亡时的行为
                NPC.velocity.Y -= 0.04f; // 缓慢下落
                if (NPC.timeLeft > 10)
                {
                    NPC.timeLeft = 10; // 设置Boss消失时间
                }
                return;
            }

            // 冲撞冷却计时(单位：游戏刻)
            if (chargeCooldown > 0)
            {
                chargeCooldown--; // 每帧减少冷却时间
            }

            // 根据当前AI状态执行不同行为
            switch (CurrentAIState)
            {
                case AIState.Phase1:
                    Phase1AI(player); // 执行第一阶段AI
                    TryStartCharge(player, 400f); // 尝试发起冲撞(最小距离400像素)
                    break;
                case AIState.Phase2:
                    Phase2AI(player); // 执行第二阶段AI
                    TryStartCharge(player, 300f); // 尝试发起冲撞(最小距离300像素)
                    break;
                case AIState.Phase3:
                    Phase3AI(player); // 执行第三阶段AI
                    TryStartCharge(player, 200f); // 尝试发起冲撞(最小距离200像素)
                    break;
                case AIState.Charging:
                    ChargeBehavior(player); // 执行冲撞行为
                    break;
                case AIState.Returning:
                    ReturnBehavior(player); // 执行归位行为
                    break;
            }

            // 阶段转换检查
            if (CurrentAIState == AIState.Phase1 && NPC.life < NPC.lifeMax * 0.7f)
            {
                // 生命值低于70%时进入第二阶段
                CurrentAIState = AIState.Phase2;
                NPC.netUpdate = true; // 同步到多人游戏
            }
            else if (CurrentAIState == AIState.Phase2 && NPC.life < NPC.lifeMax * 0.3f)
            {
                // 生命值低于30%时进入第三阶段
                CurrentAIState = AIState.Phase3;
                NPC.netUpdate = true; // 同步到多人游戏
                // 进入第三阶段时播放狂暴音效(可调整音效和音高)
                SoundEngine.PlaySound(SoundID.ForceRoar with { Pitch = 0.5f }, NPC.Center);
            }
        }

        private void TryStartCharge(Player player, float minDistance)
        {
            // 不在冷却期且距离合适时开始冲撞
            if (chargeCooldown <= 0 && (player.Center - NPC.Center).Length() > minDistance * 1.35f && Main.rand.NextBool(120))
            {
                CurrentAIState = AIState.Charging;
                chargeTarget = player.Center + player.velocity * 30f; // 预测玩家位置
                
                // 根据阶段调整冲撞速度
                float chargeSpeed = CurrentAIState switch
                {
                    AIState.Phase1 => 18f,
                    AIState.Phase2 => 20f,
                    AIState.Phase3 => 23f,
                    _ => 20f
                };
                
                NPC.velocity = (chargeTarget - NPC.Center).SafeNormalize(Vector2.Zero) * chargeSpeed;
                SoundEngine.PlaySound(SoundID.Item71 with { 
                    Pitch = CurrentAIState == AIState.Phase3 ? 0.3f : -0.2f,
                    Volume = CurrentAIState == AIState.Phase3 ? 1.2f : 1f
                }, NPC.Center);
                // 设置冲刺冷却时间
                chargeCooldown = CurrentAIState switch
                {
                    AIState.Phase1 => 240, // 第一阶段冷却更长
                    AIState.Phase2 => 180, // 第二阶段中等冷却
                    AIState.Phase3 => 140, // 第三阶段冷却更短
                    _ => 180
                };
            }
        }

        private void ChargeBehavior(Player player)
        {
            // 冲撞到目标位置后转为归位状态
            if (NPC.velocity.Length() < 5f || (chargeTarget - NPC.Center).Length() < 50f)
            {
                CurrentAIState = AIState.Returning;
            }
        }

        private void ReturnBehavior(Player player)
        {
            // 返回初始位置
            Vector2 returnDirection = (chargeTarget - NPC.Center).SafeNormalize(Vector2.Zero);
            NPC.velocity = returnDirection * 10f;

            // 接近目标位置后恢复普通状态
            if ((chargeTarget - NPC.Center).Length() < 100f)
            {
                CurrentAIState = GetPhaseState();
                NPC.velocity = Vector2.Zero;
            }
        }

        private AIState GetPhaseState()
        {
            // 根据生命值返回当前阶段
            if (NPC.life < NPC.lifeMax / 3)
                return AIState.Phase3;
            if (NPC.life < NPC.lifeMax * 2 / 3)
                return AIState.Phase2;
            return AIState.Phase1;
        }

        private void Phase1AI(Player player)
        {
            // 第一阶段: 简单追踪
            Vector2 direction = player.Center - NPC.Center;
            float distance = direction.Length();
            direction.Normalize();

            float speed = 6f;
            float acceleration = 0.1f;

            if (distance > 540f)  // 增加第一阶段追踪距离阈值(400f * 1.35)
            {
                speed = 12f;
                acceleration = 0.2f;
                // 远距离时播放飞行音效
                if (Main.rand.NextBool(60))
                {
                    SoundEngine.PlaySound(SoundID.Item17 with { Pitch = -0.5f }, NPC.Center);
                }
            }

            NPC.velocity = (NPC.velocity * (10f - acceleration) + direction * speed) / (10f - acceleration + 1f);
            
            // 随机播放低吼音效
            if (Main.rand.NextBool(300))
            {
                SoundEngine.PlaySound(SoundID.Zombie20 with { Pitch = 0.3f }, NPC.Center);
            }
        }

        private void Phase2AI(Player player)
        {
            // 第二阶段: 更快的追踪+随机冲刺
            Vector2 direction = player.Center - NPC.Center;
            float distance = direction.Length();
            direction.Normalize();

            float speed = 8f;
            float acceleration = 0.15f;

            if (distance > 405f)  // 增加第二阶段追踪距离阈值(300f * 1.35)
            {
                speed = 15f;
                acceleration = 0.25f;
            }

            // 随机冲刺 (降低频率)
            if (Main.rand.NextBool(180))  // 从120增加到180
            {
                NPC.velocity = direction * 18f;  // 略微降低冲刺速度
                // 冲刺时播放音效
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.2f }, NPC.Center);
            }
            else
            {
                NPC.velocity = (NPC.velocity * (10f - acceleration) + direction * speed) / (10f - acceleration + 1f);
            }

            // 第二阶段特有的低吼音效
            if (Main.rand.NextBool(200))
            {
                SoundEngine.PlaySound(SoundID.Zombie20 with { Pitch = 0.5f }, NPC.Center);
            }
        }

        private void Phase3AI(Player player)
        {
            // 第三阶段: 狂暴模式
            Vector2 direction = player.Center - NPC.Center;
            float distance = direction.Length();
            direction.Normalize();

            float speed = 10f;
            float acceleration = 0.2f;

            if (distance > 270f)  // 增加第三阶段追踪距离阈值(200f * 1.35)
            {
                speed = 20f;
                acceleration = 0.3f;
            }

            // 调整冲刺频率和速度
            if (Main.rand.NextBool(90))  // 从60增加到90
            {
                NPC.velocity = direction * 22f;  // 从25f降低到22f
                // 狂暴冲刺音效
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.3f, Volume = 1.2f }, NPC.Center);
            }
            else
            {
                NPC.velocity = (NPC.velocity * (10f - acceleration) + direction * speed) / (10f - acceleration + 1f);
            }

            // 第三阶段特有的痛苦咆哮
            if (Main.rand.NextBool(150))
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.7f }, NPC.Center);
            }
        }

        public override void HitEffect(NPC.HitInfo hit)
        {
            {
                // 受伤时播放音效
                if (NPC.life > 0)
                {
                    SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = -0.2f }, NPC.Center);

                    // 第三阶段受伤时有额外音效
                    if (CurrentAIState == AIState.Phase3 && Main.rand.NextBool())
                    {
                        SoundEngine.PlaySound(SoundID.NPCDeath19 with { Pitch = 0.3f }, NPC.Center);
                    }
                }
                else // 死亡时
                {
                    SoundEngine.PlaySound(SoundID.NPCDeath21 with { Pitch = 0.5f, Volume = 1.5f }, NPC.Center);
                }
            }
        }
        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/FleshSacrificedFang/FleshSacrificedFang").Value;
            Vector2 drawPos = NPC.Center - screenPos;
            SpriteEffects effects = NPC.spriteDirection == -1 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            spriteBatch.Draw(texture, drawPos, NPC.frame, drawColor, NPC.rotation, NPC.frame.Size() / 2, NPC.scale, effects, 0f);
            return false;
        }

        // 动画帧更新方法
        public override void FindFrame(int frameHeight)
        {
            // 动画帧计数器递增
            NPC.frameCounter++;
            
            // 每5帧更新一次动画(可调整此数值改变动画速度)
            if (NPC.frameCounter >= 5) // 建议范围：3-10，数值越小动画越快
            {
                NPC.frameCounter = 0;
                // 循环播放7帧动画(0-6)
                NPC.frame.Y = (NPC.frame.Y + frameHeight) % (7 * frameHeight); 
            }

            // 冲撞状态使用特定动画帧
            if (CurrentAIState == AIState.Charging)
            {
                // 使用第7帧(索引6)作为冲撞帧
                NPC.frame.Y = 6 * frameHeight; 
            }
        }

        public override void BossHeadSpriteEffects(ref SpriteEffects spriteEffects)
        {
            // 可以在这里添加Boss头像的特殊效果
        }



        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {

            Item.NewItem(NPC.GetSource_Loot(), NPC.getRect(), ModContent.ItemType<FleshSacrifice>(), 1);

        }

        public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        {
            bestiaryEntry.Info.AddRange(new IBestiaryInfoElement[] {
                BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheCrimson,
                new FlavorTextBestiaryInfoElement("血肉祭坛的守护者，吞噬了无数献祭者的生命精华。"),

                
            });
        }
    }
}