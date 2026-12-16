using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore.Weapon
{
    /// <summary>
    /// 苦恨鞭「回响」（2026-12-12，按原版暗黑收割 ScytheWhipProj 复刻）：
    /// 召唤物命中带 EchoTag 的敌人时生成，向 400 像素内最近的未命中敌人跳跃，
    /// 最多命中 3 个目标；每个目标只结算一次，50 点穿甲。
    /// 视觉复用 malice 恶念弹的紫色拖尾 + 环状扩散。
    /// </summary>
    public class BitterEcho : ModProjectile
    {
        /// <summary>索敌半径（原版 916 为 400）。</summary>
        public const float MaxDetectRadius = 400f;

        /// <summary>单次更新位移速度（原版 916 为 10，配 extraUpdates = 2）。</summary>
        public const float Speed = 10f;

        /// <summary>最多命中数（原版 916 penetrate = 3）。</summary>
        public const int MaxTargets = 3;

        private bool _spawnedImpact;

        // PreDraw 每帧复用，避免每帧 new 数组。
        private readonly Vector2[] _arcPoints = new Vector2[14];
        private readonly Vector2[] _cracklePoints = new Vector2[6];

        public override string Texture => "Luxcinder/Content/Projectiles/Malice/MaliceSplitBullet";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 12;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.aiStyle = -1;

            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.penetrate = MaxTargets;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.ownerHitCheck = false;
            Projectile.ArmorPenetration = 50;

            // 原版 916：每只敌人只吃一次回响，避免贴脸时重复结算。
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;

            Projectile.extraUpdates = 2;
            Projectile.timeLeft = 120;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            for (int i = 0; i < Projectile.oldPos.Length; i++)
            {
                Projectile.oldPos[i] = Projectile.position;
            }

            base.OnSpawn(source);
        }

        public override void AI()
        {
            // 第一帧再放环：此时 Center 已经落在触发点上。
            if (!_spawnedImpact)
            {
                _spawnedImpact = true;
                if (!Main.dedServ)
                {
                    new MaliceHitImpactParticle(Projectile.Center).Spawn();
                }
            }

            // ai[0] = 目标 whoAmI + 1，0 表示没目标。
            int target = (int)Projectile.ai[0] - 1;
            if (target != -1 && (!Main.npc[target].CanBeChasedBy(Projectile) || Projectile.localNPCImmunity[target] != 0))
            {
                Projectile.ai[0] = 0f;
                target = -1;
            }

            if (target == -1)
            {
                NPC found = FindTargetWithinRange(MaxDetectRadius);
                if (found != null)
                {
                    target = found.whoAmI;
                    Projectile.ai[0] = target + 1;
                    Projectile.netUpdate = true;
                }
            }

            if (target == -1)
            {
                Projectile.Kill();
                return;
            }

            NPC npc = Main.npc[target];
            Vector2 direction = Projectile.DirectionTo(npc.Center);
            if (!direction.HasNaNs())
            {
                Projectile.velocity = direction * Speed;
                Projectile.rotation = Projectile.velocity.ToRotation();
            }

            Lighting.AddLight(Projectile.Center, new Vector3(0.33f, 0.10f, 0.55f));

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.PurpleTorch);
                dust.noGravity = true;
                dust.scale = 1.15f;
                dust.velocity *= 0.4f;
            }
        }

        public override bool? CanHitNPC(NPC target)
        {
            // 同一敌人 1 秒内最多承受一次回响，避免被多个召唤物/多道回响持续刷伤害。
            if (!target.GetGlobalNPC<EchoTagGlobalNPC>().CanTakeEchoDamage)
            {
                return false;
            }

            return null;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            target.GetGlobalNPC<EchoTagGlobalNPC>().MarkEchoDamageTaken();

            if (!Main.dedServ)
            {
                new MaliceHitImpactParticle(target.Center).Spawn();

                // 命中瞬间的电光碎屑：往四周炸开一圈紫色电火花。
                for (int i = 0; i < 10; i++)
                {
                    Dust dust = Dust.NewDustPerfect(
                        target.Center,
                        DustID.PurpleTorch,
                        Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 5f),
                        120,
                        default,
                        1.4f);
                    dust.noGravity = true;
                }
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            SpriteBatch spriteBatch = Main.spriteBatch;
            Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
            float time = (float)Main.time;

            // 每 2 tick 换一次电弧形状：太快像噪声，太慢像静止。
            int seed = Projectile.whoAmI * 7919 + (int)(Main.GameUpdateCount / 2);

            spriteBatch.End();
            try
            {
                Effect trailEffect = LuxShader.MaliceTrail;
                if (trailEffect is not null && !trailEffect.IsDisposed)
                {
                    LuxPrimitiveTrail trail = new(
                        completionRatio => MathHelper.SmoothStep(10f, 1f, completionRatio),
                        completionRatio => Color.Lerp(new Color(200, 120, 255), new Color(70, 10, 130),
                            MathHelper.Clamp(completionRatio * 1.2f, 0f, 1f)) * Projectile.Opacity,
                        trailEffect);

                    trail.Draw(Projectile.oldPos, Projectile.Size * 0.5f - Main.screenPosition, noise,
                        time * 0.5f + Projectile.whoAmI * 0.37f);
                }

                DrawLightningArcs(noise, time, seed);
            }
            finally
            {
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                    DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            }

            Texture2D bodyTex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = bodyTex.Size() / 2f;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 12f + Projectile.whoAmI);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            Main.EntitySpriteDraw(bodyTex, drawPos, null,
                new Color(170, 80, 255) * (0.40f + 0.35f * pulse) * Projectile.Opacity,
                Projectile.rotation, origin, 2.2f + 0.5f * pulse, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(bodyTex, drawPos, null,
                new Color(235, 205, 255) * Projectile.Opacity,
                Projectile.rotation, origin, 1.25f, SpriteEffects.None, 0);
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            return false;
        }

        /// <summary>
        /// 回响弹与当前目标之间的锯齿电弧（暗黑收割式），外加弹体周围的短促放电。
        /// 走裸 primitive（<see cref="LuxPrimitiveTrail"/> + MuzzleSpark），与 malice 环同一套管线。
        /// </summary>
        private void DrawLightningArcs(Texture2D noise, float time, int seed)
        {
            Effect sparkEffect = LuxShader.MuzzleSpark;
            if (sparkEffect is null || sparkEffect.IsDisposed)
            {
                return;
            }

            int target = (int)Projectile.ai[0] - 1;
            if (target >= 0 && target < Main.maxNPCs && Main.npc[target].active)
            {
                Vector2 from = Projectile.Center;
                Vector2 to = Main.npc[target].Center;
                float distance = Vector2.Distance(from, to);

                if (distance > 6f)
                {
                    float amplitude = MathHelper.Clamp(distance * 0.06f, 3f, 14f);
                    BuildArc(from, to, seed, _arcPoints, amplitude);

                    LuxPrimitiveTrail glow = new(
                        _ => 7.5f,
                        completionRatio => new Color(120, 40, 220) * (0.30f * (1f - completionRatio * 0.5f)),
                        sparkEffect, 10, false);
                    glow.Draw(_arcPoints, -Main.screenPosition, noise, time * 0.8f + seed * 0.13f);

                    LuxPrimitiveTrail core = new(
                        completionRatio => MathHelper.Lerp(3.2f, 0.9f, completionRatio),
                        completionRatio => Color.Lerp(new Color(240, 215, 255), new Color(170, 80, 255),
                            completionRatio) * (0.95f - completionRatio * 0.3f),
                        sparkEffect, 10, false);
                    core.Draw(_arcPoints, -Main.screenPosition, noise, time * 1.1f + seed * 0.29f);
                }
            }

            // 弹体周围的短电弧，让回响弹本身看起来在放电。
            Vector2 center = Projectile.Center;
            for (int k = 0; k < 2; k++)
            {
                float angle = Hash01(seed, 300 + k) * MathHelper.TwoPi;
                Vector2 direction = angle.ToRotationVector2();
                Vector2 start = center + direction * 3f;
                Vector2 end = center + direction * (9f + Hash01(seed, 400 + k) * 9f);
                BuildArc(start, end, seed + 31 * (k + 1), _cracklePoints, 3.5f);

                LuxPrimitiveTrail crackle = new(
                    _ => 1.8f,
                    _ => new Color(205, 150, 255) * 0.85f,
                    sparkEffect, 6, false);
                crackle.Draw(_cracklePoints, -Main.screenPosition, noise, time * 1.4f + k * 0.7f);
            }
        }

        /// <summary>把 from→to 建成一条两端收拢的锯齿折线，中点垂直偏移由 <paramref name="amplitude"/> 控制。</summary>
        private static void BuildArc(Vector2 from, Vector2 to, int seed, Vector2[] buffer, float amplitude)
        {
            int count = buffer.Length;
            Vector2 direction = (to - from).SafeNormalize(Vector2.UnitX);
            Vector2 normal = new(-direction.Y, direction.X);

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : i / (float)(count - 1);
                float taper = MathF.Sin(t * MathF.PI);
                float offset = (Hash01(seed, i) - 0.5f) * 2f * amplitude * taper;
                buffer[i] = Vector2.Lerp(from, to, t) + normal * offset;
            }
        }

        /// <summary>确定性伪随机，保证同 seed 同形状，避免每帧完全乱跳。</summary>
        private static float Hash01(int seed, int index)
        {
            uint hash = (uint)(seed * 374761393 + index * 668265263);
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            hash ^= hash >> 16;
            return (hash & 0xFFFFFF) / 16777215f;
        }

        private NPC FindTargetWithinRange(float maxRange)
        {
            NPC result = null;
            float bestDistance = maxRange;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage)
                {
                    continue;
                }

                if (!npc.CanBeChasedBy(Projectile) || Projectile.localNPCImmunity[i] != 0)
                {
                    continue;
                }

                if (!npc.GetGlobalNPC<EchoTagGlobalNPC>().CanTakeEchoDamage)
                {
                    continue;
                }

                float distance = Vector2.Distance(npc.Center, Projectile.Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    result = npc;
                }
            }

            return result;
        }
    }

    public class EchoTagGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        /// <summary>
        /// 回响伤害占召唤物面板伤害的比例（DxP 2026-12-12：25%）。
        /// </summary>
        public const float EchoDamageRatio = 0.25f;

        /// <summary>单次回响伤害上限。</summary>
        public const int EchoDamageCap = 50;

        /// <summary>同一敌人两次回响之间的内置冷却（1 秒，防止持续吃 AoE）。按敌人各自计算。</summary>
        private const int EchoCooldownFrames = 60;

        /// <summary>带印记敌人触发回响的冷却。</summary>
        private int bitterEchoCooldown;

        /// <summary>被回响命中的敌人承受回响的冷却。</summary>
        private int echoVictimCooldown;

        /// <summary>该敌人当前是否可以承受一次回响伤害。</summary>
        public bool CanTakeEchoDamage => echoVictimCooldown <= 0;

        /// <summary>记录该敌人刚承受过一次回响伤害。</summary>
        public void MarkEchoDamageTaken() => echoVictimCooldown = EchoCooldownFrames;

        public override void PostAI(NPC npc)
        {
            if (bitterEchoCooldown > 0)
            {
                bitterEchoCooldown--;
            }

            if (echoVictimCooldown > 0)
            {
                echoVictimCooldown--;
            }
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                return;
            }

            if (!npc.HasBuff(ModContent.BuffType<EchoTag>()))
            {
                return;
            }

            if (!projectile.friendly || projectile.hostile)
            {
                return;
            }

            int bitterEchoType = ModContent.ProjectileType<BitterEcho>();
            if (projectile.type == bitterEchoType)
            {
                return;
            }

            if (!IsPlayerSummonProjectile(projectile, out Player player))
            {
                return;
            }

            if (bitterEchoCooldown > 0)
            {
                return;
            }

            bitterEchoCooldown = EchoCooldownFrames;

            int echoDamage = GetEchoDamage(projectile);

            // 原版 916 生成时会把来源敌人设为永久免疫，回响不再重复结算触发者。
            int echoIndex = Projectile.NewProjectile(
                projectile.GetSource_FromThis(),
                npc.Center,
                Vector2.Zero,
                bitterEchoType,
                echoDamage,
                2f,
                player.whoAmI
            );

            if (echoIndex >= 0 && echoIndex < Main.maxProjectiles)
            {
                Main.projectile[echoIndex].localNPCImmunity[npc.whoAmI] = -1;
            }
        }

        /// <summary>
        /// 回响伤害 = 触发召唤物的面板伤害 × <see cref="EchoDamageRatio"/>
        /// （取整，至少 1，最高 <see cref="EchoDamageCap"/>）。
        /// </summary>
        private static int GetEchoDamage(Projectile summonProjectile)
        {
            int damage = (int)MathF.Round(summonProjectile.damage * EchoDamageRatio);
            return Math.Clamp(damage, 1, EchoDamageCap);
        }

        private static bool IsPlayerSummonProjectile(Projectile projectile, out Player player)
        {
            player = null;

            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
            {
                return false;
            }

            player = Main.player[projectile.owner];
            if (!player.active)
            {
                return false;
            }

            // “召唤物”通常包含：本体(minion/sentry)以及它们发射的子弹(MinionShot/SentryShot)。
            if (projectile.minion || projectile.sentry)
            {
                return true;
            }

            if (ProjectileID.Sets.MinionShot[projectile.type] || ProjectileID.Sets.SentryShot[projectile.type])
            {
                return true;
            }

            return false;
        }
    }
}
