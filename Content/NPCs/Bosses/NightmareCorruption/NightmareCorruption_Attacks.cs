/*
// 暂时注释掉，等待迁移到新的Boss框架
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Core.BehaviorTree;
using static Luxcinder.Core.BehaviorTree.NodeBuilder;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    /// <summary>
    /// NightmareCorruption的攻击逻辑部分
    /// 包含所有攻击模式的行为树实现
    /// </summary>
    public partial class NightmareCorruption_OLD
    {
        #region 基础行为
        /// <summary>
        /// 创建生成阶段的行为
        /// </summary>
        private Node CreateSpawnBehavior()
        {
            return Sequence(
                Once(() =>
                {
                    if (Main.netMode != NetmodeID.Server)
                    {
                        SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCorruptionSpawn"), NPC.Center);
                    }
                }),
                Parallel(
                    FadeIn(1f),
                    Breathe(1.5f),
                    Shake(1.5f),
                    OnceApproach(() => TargetPlayer.Center + new Vector2(0, -300))
                )
            );
        }

        /// <summary>
        /// 创建空闲行为
        /// </summary>
        private Node CreateIdleBehavior()
        {
            return Sequence(
                Approach(() => TargetPlayer.Center + new Vector2(0, -200)),
                WaitSeconds(0.5f)
            );
        }

        /// <summary>
        /// 创建第二阶段空闲行为
        /// </summary>
        private Node CreatePhase2IdleBehavior()
        {
            return Sequence(
                Approach(() => TargetPlayer.Center + new Vector2(0, -150)),
                WaitSeconds(0.3f)
            );
        }
        #endregion

        #region 第一阶段攻击
        /// <summary>
        /// 向玩家射击攻击
        /// </summary>
        private Node ShootTowardPlayer()
        {
            return Sequence(
                Once(() =>
                {
                    // 网络同步：仅在服务器端决定射击参数
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        // 使用npc.ai[3]存储射击种子，确保客户端同步
                        NPC.ai[3] = Main.rand.Next(1000);
                        NPC.netUpdate = true;
                    }
                }),
                WaitSeconds(0.5f),
                Do(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        // 使用同步的随机种子
                        var localRand = new System.Random((int)NPC.ai[3]);

                        Vector2 direction = (TargetPlayer.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                        Vector2 velocity = direction * 8f;

                        // 添加随机偏移
                        float randomAngle = (float)(localRand.NextDouble() - 0.5) * 0.3f;
                        velocity = velocity.RotatedBy(randomAngle);

                        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                            ProjectileID.DeathLaser, 25, 0f);
                    }
                    return NodeState.Success;
                }),
                WaitSeconds(0.2f)
            );
        }

        /// <summary>
        /// 蓄力冲刺攻击
        /// </summary>
        private Node RushTowardsWithBuildUp()
        {
            Vector2 rushTarget = Vector2.Zero;

            return Sequence(
                // 蓄力阶段
                Once(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        rushTarget = TargetPlayer.Center;
                        // 同步冲刺目标
                        NPC.ai[3] = rushTarget.X;
                        NPC.localAI[0] = rushTarget.Y;
                        NPC.netUpdate = true;
                    }
                    else
                    {
                        // 客户端从同步数据读取
                        rushTarget = new Vector2(NPC.ai[3], NPC.localAI[0]);
                    }
                }),
                Parallel(
                    Shake(1f),
                    Breathe(2f)
                ),
                WaitSeconds(1f),

                // 冲刺阶段
                Do(() =>
                {
                    Vector2 direction = (rushTarget - NPC.Center).SafeNormalize(Vector2.UnitX);
                    Movement?.SetTarget(NPC.Center + direction * 400f);
                    return NodeState.Success;
                }),
                WaitSeconds(0.5f),

                // 恢复位置
                Approach(() => TargetPlayer.Center + new Vector2(0, -200))
            );
        }

        /// <summary>
        /// 螺旋攻击
        /// </summary>
        private Node SpiralAttack()
        {
            float spiralAngle = 0f;
            int projectileCount = 0;

            return Sequence(
                Once(() =>
                {
                    spiralAngle = 0f;
                    projectileCount = 0;

                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        NPC.ai[3] = Main.rand.Next(1000); // 随机种子
                        NPC.netUpdate = true;
                    }
                }),

                Repeat(
                    Sequence(
                        Do(() =>
                        {
                            if (Main.netMode != NetmodeID.MultiplayerClient && projectileCount < 12)
                            {
                                Vector2 direction = Vector2.UnitX.RotatedBy(spiralAngle);
                                Vector2 velocity = direction * 6f;

                                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                                    ProjectileID.DeathLaser, 20, 0f);

                                spiralAngle += MathHelper.Pi / 6f;
                                projectileCount++;
                            }
                            return NodeState.Success;
                        }),
                        WaitFrames(8)
                    ),
                    12
                )
            );
        }
        #endregion

        #region 第二阶段攻击
        /// <summary>
        /// 增强射击攻击
        /// </summary>
        private Node EnhancedShootTowardPlayer()
        {
            return Sequence(
                Once(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        NPC.ai[3] = Main.rand.Next(1000);
                        NPC.netUpdate = true;
                    }
                }),

                Repeat(
                    Sequence(
                        Do(() =>
                        {
                            if (Main.netMode != NetmodeID.MultiplayerClient)
                            {
                                var localRand = new System.Random((int)NPC.ai[3]);
                                Vector2 direction = (TargetPlayer.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

                                // 发射3发子弹，形成扇形
                                for (int i = -1; i <= 1; i++)
                                {
                                    Vector2 velocity = direction.RotatedBy(i * 0.2f) * 10f;
                                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                                        ProjectileID.DeathLaser, 30, 0f);
                                }
                            }
                            return NodeState.Success;
                        }),
                        WaitSeconds(0.3f)
                    ),
                    3
                )
            );
        }

        /// <summary>
        /// 地面重击攻击
        /// </summary>
        private Node GroundSlamAttack()
        {
            return Sequence(
                // 飞到玩家上方
                Approach(() => TargetPlayer.Center + new Vector2(0, -400)),
                WaitSeconds(0.5f),

                // 重击下落
                Do(() =>
                {
                    Movement?.SetTarget(TargetPlayer.Center + new Vector2(0, 50));
                    return NodeState.Success;
                }),

                // 等待撞击
                WaitUntil(() => NPC.collideY || NPC.Center.Y >= TargetPlayer.Center.Y),

                // 撞击效果
                Once(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        // 生成冲击波
                        for (int i = 0; i < 8; i++)
                        {
                            Vector2 velocity = Vector2.UnitX.RotatedBy(i * MathHelper.Pi / 4f) * 8f;
                            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                                ProjectileID.DeathLaser, 35, 0f);
                        }
                    }

                    // 屏幕震动效果
                    Animation?.ApplyShake(10f, 1f);
                }),

                WaitSeconds(1f),

                // 恢复位置
                Approach(() => TargetPlayer.Center + new Vector2(0, -150))
            );
        }

        /// <summary>
        /// 腐化波攻击
        /// </summary>
        private Node CorruptionWaveAttack()
        {
            return Sequence(
                Once(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        NPC.ai[3] = Main.rand.Next(1000);
                        NPC.netUpdate = true;
                    }
                }),

                WaitSeconds(0.8f),

                Do(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        // 发射腐化波
                        Vector2 leftDirection = Vector2.UnitX.RotatedBy(MathHelper.Pi * 0.75f);
                        Vector2 rightDirection = Vector2.UnitX.RotatedBy(MathHelper.Pi * 0.25f);

                        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, leftDirection * 12f,
                            ProjectileID.DeathLaser, 40, 0f);
                        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, rightDirection * 12f,
                            ProjectileID.DeathLaser, 40, 0f);
                    }
                    return NodeState.Success;
                }),

                WaitSeconds(0.5f)
            );
        }
        #endregion
    }
}
*/
