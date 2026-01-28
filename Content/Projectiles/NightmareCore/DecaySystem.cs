using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
    #region 溃烂数据结构
    /// <summary>
    /// 溃烂数据 - 记录每个NPC的溃烂状态
    /// </summary>
    public class DecayData
    {
        public int Stacks;           // 当前层数 (1-5)
        public int Timer;            // 剩余时间（帧）
        public int DamageTimer;      // 伤害计时器
        public int WeaponDamage;     // 武器基础伤害（用于结算）
        public int OwnerIndex;       // 施加者玩家索引

        public const int MaxStacks = 6;
        public const int Duration = 300; // 5秒 = 300帧
    }
    #endregion

    #region 溃烂系统 GlobalNPC
    /// <summary>
    /// 溃烂系统 - 管理所有NPC的溃烂debuff状态
    /// </summary>
    public class DecaySystemGlobalNPC : GlobalNPC
    {
        // 每个NPC的溃烂数据
        public override bool InstancePerEntity => true;

        public DecayData DecayInfo { get; private set; } = null;

        /// <summary>
        /// 应用溃烂效果
        /// </summary>
        public void ApplyDecay(NPC npc, int weaponDamage, int ownerIndex)
        {
            if (DecayInfo == null)
            {
                // 新增溃烂
                DecayInfo = new DecayData
                {
                    Stacks = 1,
                    Timer = DecayData.Duration,
                    DamageTimer = 0,
                    WeaponDamage = weaponDamage,
                    OwnerIndex = ownerIndex
                };

                // 视觉效果
                for (int i = 0; i < 8; i++)
                {
                    Dust.NewDustDirect(
                        npc.position,
                        npc.width,
                        npc.height,
                        DustID.Corruption,
                        Main.rand.NextFloat(-2f, 2f),
                        Main.rand.NextFloat(-2f, 2f),
                        150,
                        default,
                        1.2f
                    );
                }

                CombatText.NewText(npc.getRect(), new Color(100, 50, 150), "溃烂");
            }
            else
            {
                // 已有溃烂，增加层数并重置计时
                if (DecayInfo.Stacks < DecayData.MaxStacks)
                {
                    DecayInfo.Stacks++;
                    DecayInfo.Timer = DecayData.Duration;
                    DecayInfo.WeaponDamage = Math.Max(DecayInfo.WeaponDamage, weaponDamage);

                    CombatText.NewText(npc.getRect(), new Color(120, 60, 180), $"溃烂 x{DecayInfo.Stacks}");

                    // 粒子效果
                    for (int i = 0; i < 5; i++)
                    {
                        Dust.NewDustDirect(
                            npc.position,
                            npc.width,
                            npc.height,
                            DustID.Corruption,
                            Main.rand.NextFloat(-1f, 1f),
                            Main.rand.NextFloat(-1f, 1f),
                            100,
                            default,
                            1f
                        );
                    }
                }
                else
                {
                    // 已达6层，触发结算
                    TriggerMaxStackSettlement(npc);
                }
            }

            npc.netUpdate = true;
        }

        /// <summary>
        /// 6层结算 - 造成 5 * 层数 伤害（受玩家装备加成影响，与武器伤害无关）
        /// </summary>
        private void TriggerMaxStackSettlement(NPC npc)
        {
            if (DecayInfo == null)
                return;

            // 每层5点伤害，与武器伤害无关
            int baseDamage = 5 * DecayInfo.Stacks;
            
            // 受玩家装备伤害加成影响
            Player owner = Main.player[DecayInfo.OwnerIndex];
            int damage = (int)(baseDamage * owner.GetTotalDamage(DamageClass.Generic).Additive);

            // 造成伤害
            npc.SimpleStrikeNPC(damage, 0, false, 0, null, false, 0, true);

            // 爆发特效
            for (int i = 0; i < 20; i++)
            {
                float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
                float speed = Main.rand.NextFloat(3f, 7f);
                Vector2 velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed;

                Dust dust = Dust.NewDustDirect(
                    npc.Center - new Vector2(4, 4),
                    8,
                    8,
                    DustID.Corruption,
                    velocity.X,
                    velocity.Y,
                    100,
                    default,
                    1.8f
                );
                dust.noGravity = true;
            }

            CombatText.NewText(npc.getRect(), new Color(180, 80, 220), $"溃烂爆发! {damage}");

            // 清除溃烂
            DecayInfo = null;
            npc.netUpdate = true;
        }

        /// <summary>
        /// 强化污魇箭的10倍结算 - 造成 10 * 武器伤害
        /// </summary>
        public void TriggerEnhancedSettlement(NPC npc)
        {
            if (DecayInfo == null)
                return;

            // 10倍武器伤害，不乘以层数
            int damage = 10 * DecayInfo.WeaponDamage;

            // 造成伤害
            npc.SimpleStrikeNPC(damage, 0, false, 0, null, false, 0, true);

            // 强力爆发特效
            for (int i = 0; i < 30; i++)
            {
                float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
                float speed = Main.rand.NextFloat(4f, 10f);
                Vector2 velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed;

                Dust dust = Dust.NewDustDirect(
                    npc.Center - new Vector2(4, 4),
                    8,
                    8,
                    DustID.PurpleTorch,
                    velocity.X,
                    velocity.Y,
                    80,
                    default,
                    2.2f
                );
                dust.noGravity = true;
            }

            CombatText.NewText(npc.getRect(), new Color(220, 100, 255), $"溃烂净化! {damage}");

            // 清除溃烂
            DecayInfo = null;
            npc.netUpdate = true;
        }

        /// <summary>
        /// 检查是否有溃烂
        /// </summary>
        public bool HasDecay()
        {
            return DecayInfo != null && DecayInfo.Stacks > 0;
        }

        /// <summary>
        /// 获取当前溃烂层数
        /// </summary>
        public int GetDecayStacks()
        {
            return DecayInfo?.Stacks ?? 0;
        }

        public override void PostAI(NPC npc)
        {
            if (DecayInfo == null)
                return;

            // 更新计时器
            DecayInfo.Timer--;
            DecayInfo.DamageTimer++;

            // 计算伤害间隔: 25 / 层数 帧
            int damageInterval = Math.Max(5, 25 / DecayInfo.Stacks);

            // 持续伤害
            if (DecayInfo.DamageTimer >= damageInterval)
            {
                DecayInfo.DamageTimer = 0;

                // 造成1点伤害
                npc.SimpleStrikeNPC(1, 0, false, 0, null, false, 0, true);

                // 小粒子效果
                Dust dust = Dust.NewDustDirect(
                    npc.Center,
                    1,
                    1,
                    DustID.Corruption,
                    0,
                    -1f,
                    100,
                    default,
                    0.8f
                );
                dust.noGravity = true;
            }

            // 持续期间的视觉效果
            if (Main.rand.NextBool(10))
            {
                Dust dust = Dust.NewDustDirect(
                    npc.position,
                    npc.width,
                    npc.height,
                    DustID.Corruption,
                    0,
                    -0.5f,
                    150,
                    default,
                    0.6f + DecayInfo.Stacks * 0.1f
                );
                dust.noGravity = true;
            }

            // 时间结束，溃烂消失
            if (DecayInfo.Timer <= 0)
            {
                DecayInfo = null;
                npc.netUpdate = true;
            }
        }

        public override void ResetEffects(NPC npc)
        {
            // 保持溃烂状态，不在这里重置
        }
    }
    #endregion
}
