// Luxcinder Mod - Solar Chariot Boss
// Author: [Your Name]
// Created: 2025/8/29
// Description: This file defines the Solar Chariot boss behavior, including phases, attacks, and visual effects.

// Luxcinder Mod - 太阳战车 BOSS
// 作者: [你的名字]
// 创建日期: 2025/8/29
// 描述: 定义太阳战车 BOSS 的行为，包括阶段、攻击和视觉效果。

using System;
using System.Threading.Tasks;
using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot
{
    /// <summary>
/// The Solar Chariot boss class, defining its behavior, phases, and attacks.
/// Inherits from ModNPC to integrate with tModLoader's NPC system.
/// </summary>
/// <summary>
/// 太阳战车 BOSS 类，定义其行为、阶段和攻击。
/// 继承自 ModNPC，以与 tModLoader 的 NPC 系统集成。
/// </summary>
public class SolarChariot : ModNPC
    {
        private bool hasTriggeredSpecialAttack = false; // 标记是否已触发特殊攻击

        // 三次方缓动函数（Cubic Ease Out）
        private float CubicEaseOut(float t, float start, float end, float duration)
        {
            t /= duration;
            t--;
            return end * (t * t * t + 1) + start;
        }

        // 回弹缓动函数（Bounce Ease Out）
        private float BounceEaseOut(float t, float start, float end, float duration)
        {
            t /= duration;
            if (t < (1f / 2.75f))
                return end * (7.5625f * t * t) + start;
            else if (t < (2f / 2.75f))
            {
                t -= (1.5f / 2.75f);
                return end * (7.5625f * t * t + 0.75f) + start;
            }
            else if (t < (2.5f / 2.75f))
            {
                t -= (2.25f / 2.75f);
                return end * (7.5625f * t * t + 0.9375f) + start;
            }
            else
            {
                t -= (2.625f / 2.75f);
                return end * (7.5625f * t * t + 0.984375f) + start;
            }
        }
        /// <summary>
        /// 设置静态默认值，如动画帧数。
        /// </summary>
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = 1; // 设置动画帧数
        }

        /// <summary>
        /// 设置 BOSS 的默认属性，如大小、生命值、伤害等。
        /// </summary>
        public override void SetDefaults()
        {
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/TYSC/TheMelodyOfTheBlazingSun"); // 设置 BOSS 战斗音乐
            NPC.width = 978; // BOSS 宽度
            NPC.height = 246; // BOSS 高度
            NPC.lifeMax = 5000; // 最大生命值
            NPC.damage = 50; // 伤害值
            NPC.defense = 50; // 防御值
            NPC.HitSound = SoundID.NPCHit4; // 受击音效
            NPC.DeathSound = SoundID.NPCDeath14; // 死亡音效
            NPC.value = 10000; // 掉落金币
            NPC.knockBackResist = 0f; // 击退抗性
            NPC.noGravity = true; // 无重力
            NPC.noTileCollide = true; // 无视地形碰撞
            NPC.boss = true; // 标记为 BOSS
        }

        /// <summary>
        /// 定义 BOSS 的 AI 状态，包括三个阶段。
        /// </summary>
        private enum AIState
        {
            Phase1, // 第一阶段
            Phase2, // 第二阶段
            Phase3  // 第三阶段
        }

        /// <summary>
        /// BOSS 的 AI 逻辑，包括目标选择、阶段切换和行为执行。
        /// </summary>
        public override void AI()
        {
            // 获取玩家目标
            Player player = Main.player[NPC.target];
            if (NPC.target < 0 || NPC.target == 255 || player.dead || !player.active)
            {
                NPC.TargetClosest(); // 重新选择最近的玩家为目标
                player = Main.player[NPC.target];
            }

            // 根据血量比例切换阶段
            float lifeRatio = (float)NPC.life / NPC.lifeMax;
            AIState currentState = lifeRatio > 0.5f ? AIState.Phase1 : (lifeRatio > 0.25f ? AIState.Phase2 : AIState.Phase3);



            // 根据当前阶段执行对应的行为
            switch (currentState)
            {
                case AIState.Phase1:
                    ExecutePhase1Behavior(player); // 第一阶段行为
                    break;
                case AIState.Phase2:
                    ExecutePhase2Behavior(player); // 第二阶段行为
                    break;
                case AIState.Phase3:
                    ExecutePhase3Behavior(player); // 第三阶段行为
                    break;
            }
        }

        /// <summary>
        /// 执行第一阶段的行为，包括移动模式和技能释放。
        /// </summary>
        /// <param name="player">目标玩家</param>
        private void ExecutePhase1Behavior(Player player)
        {
            // 基础移动模式
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight / 4 * 0.7f + screenEdgeOffset);

            float moveSpeed = 0.08f; // 移动速度提升
            float acceleration = 0.05f; // 加速度提升
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            // 应用三次方缓动效果
            float t = MathHelper.Clamp(NPC.Distance(targetPosition) / 1000f, 0f, 1f);
            float easedT = CubicEaseOut(t, 0f, 1f, 1f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, easedT * acceleration);

            // 金色漩涡技能（加速）
            if (Main.rand.NextBool(75))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1.2f }, NPC.Center);
                for (int i = 0; i < 12; i++)
                {
                    Vector2 spawnPos = NPC.Center + new Vector2(0, 200f).RotatedBy(MathHelper.TwoPi / 12 * i);
                    Vector2 velocity = (NPC.Center - spawnPos).SafeNormalize(Vector2.Zero) * 7f;
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), spawnPos, velocity, 
                        ModContent.ProjectileType<PA>(), 35, 3f, Main.myPlayer);
                }
            }

            // 弹幕风暴（加速）
            if (Main.rand.NextBool(50))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1.5f }, NPC.Center);
                for (int i = 0; i < 24; i++)
                {
                    Vector2 shootDirection = new Vector2(0, 10f).RotatedBy(MathHelper.TwoPi / 24 * i);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, 
                        shootDirection, ModContent.ProjectileType<PA>(), 40, 4f, Main.myPlayer);
                }
            }

            // 金属粒子效果（增强）
            if (Main.rand.NextBool(5))
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 150, default, 3f);
                dust.noGravity = true;
            }

            // 环境色调调整（金橙色）
            Lighting.AddLight(NPC.Center, 1f, 0.6f, 0.1f);
        }

        /// <summary>
        /// 执行第二阶段的行为，包括更快的移动和召唤小怪。
        /// </summary>
        /// <param name="player">目标玩家</param>
        private void ExecutePhase2Behavior(Player player)
        {
            // 更快的移动模式
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight / 4 * 0.7f + screenEdgeOffset);

            float moveSpeed = 0.08f;
            float acceleration = 0.05f;
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);

            // 召唤小怪（必定召唤）
            Vector2 spawnPos = NPC.Center + new Vector2(Main.rand.Next(-200, 200), -50f);
            NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigateA>());
            NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigateB>());
            NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigateC>());

            // 环形弹幕
            if (Main.rand.NextBool(250))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1f }, NPC.Center);
                for (int i = 0; i < 8; i++)
                {
                    Vector2 shootDirection = new Vector2(0, 10f).RotatedBy(MathHelper.TwoPi / 8 * i);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                        shootDirection, ModContent.ProjectileType<PA>(), 30, 5f, Main.myPlayer);
                }
            }

            // 金属粒子效果
            if (Main.rand.NextBool(8))
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 100, default, 2.5f);
                dust.noGravity = true;
            }
        }

        /// <summary>
        /// 执行第三阶段的行为，包括狂暴模式和全屏弹幕。
        /// </summary>
        /// <param name="player">目标玩家</param>
        private void ExecutePhase3Behavior(Player player)
        {
            // 狂暴模式 - 高速移动
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight / 4 * 0.7f + screenEdgeOffset);

            float moveSpeed = 0.12f;
            float acceleration = 0.08f;
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);

            // 全屏弹幕
            if (Main.rand.NextBool(150))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1.2f }, NPC.Center);
                for (int i = 0; i < 12; i++)
                {
                    Vector2 shootDirection = new Vector2(0, 15f).RotatedBy(MathHelper.TwoPi / 12 * i);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                        shootDirection, ModContent.ProjectileType<PA>(), 50, 3f, Main.myPlayer);
                }
            }

            // 金属粒子效果
            if (Main.rand.NextBool(5))
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 100, default, 3f);
                dust.noGravity = true;
            }
        }
    }

    public class TimerSystem
    {
    	/// <summary>
    	/// 简单的延迟执行：以“tick”为单位（60 tick = 1 秒）。
    	/// 注意：此实现依赖 <see cref="Main.QueueMainThreadAction"/>，用于在主线程调度。
    	/// 如果将来需要更精确/可取消的计时器，建议迁移到 ModSystem 的 Update 里维护队列。
    	/// </summary>
    	public static void DelayAction(int ticks, Action action)
    	{
    		if (action == null)
    			return;
   
    		if (ticks <= 0)
    		{
    			Main.QueueMainThreadAction(action);
    			return;
    		}
   
    		// 以 Task.Delay 粗略等待，然后回到主线程执行。
    		_ = Task.Run(async () =>
    		{
    			try
    			{
    				await Task.Delay(TimeSpan.FromSeconds(ticks / 60d)).ConfigureAwait(false);
    			}
    			catch
    			{
    				// ignore
    			}
   
    			Main.QueueMainThreadAction(action);
    		});
    	}
    }
   }