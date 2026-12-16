using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ID;
using Terraria.Audio;
using Luxcinder.Content.Items.Weapons;
using Luxcinder.Assets.Register;
using Terraria.DataStructures;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceMotherBullet : ModProjectile
    {
        public const float Speed = 12f;
        /// <summary>母弹每飞 8 格（128px）吐一枚追踪弹（按位移算，跟弹速无关）；有目标才吐，数量无上限。</summary>
        public const float SplitDistance = 8f * 16f;
        /// <summary>附着在敌人身上的时长（3 秒）。</summary>
        public const int AttachDuration = 180;
        /// <summary>附着期间每隔多少帧吐一枚追踪弹（照灾厄幻想符札的"粘住后放魂"）。</summary>
        public const int AttachReleaseInterval = 20;
        /// <summary>附着期间吐出的追踪弹伤害比例（符札是 30%）。</summary>
        public const float AttachedSplitDamageRatio = 0.30f;
        public const float ExplosionDamageRatio = 1.25f;
        public const float ExplosionRadius = 160f;
        public const float SplitDamageRatio = 0.25f;

        public const int StateFlight = 0;
        public const int StateAttached = 1;
        public const int StateRolled = 2;

        public int State { get => (int)Projectile.ai[0]; set => Projectile.ai[0] = value; }
        public int AttachedNPC { get => (int)Projectile.ai[1]; set => Projectile.ai[1] = value; }
        /// <summary>飞行时 = 累计位移（凑满 <see cref="SplitDistance"/> 就吐一枚追踪弹）；附着时 = 剩余帧。</summary>
        public float Timer { get => Projectile.ai[2]; set => Projectile.ai[2] = value; }
        public float WeaponDamage { get => Projectile.localAI[1]; set => Projectile.localAI[1] = value; }

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 16;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 300;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
        }

        public override void OnSpawn(IEntitySource source)
        {
            for (int i = 0; i < Projectile.oldPos.Length; i++)
                Projectile.oldPos[i] = Projectile.position;
        }

        public override void AI()
        {
            switch (State)
            {
                case StateFlight:
                    AI_Flight();
                    break;
                case StateAttached:
                    AI_Attached();
                    break;
            }
        }

        private void AI_Flight()
        {
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * Speed;
            Projectile.rotation = Projectile.velocity.ToRotation();

            // 2026-12-12 DxP：每飞 8 格吐一枚、无上限；没有目标时不产弹。
            Timer += Projectile.velocity.Length();
            while (Timer >= SplitDistance)
            {
                Timer -= SplitDistance;
                SpawnSplitBullet();
            }

            if (Main.rand.NextBool(3))
            {
                Dust dust = Dust.NewDustDirect(Projectile.Center - new Vector2(2, 2), 4, 4,
                    DustID.PurpleTorch, Projectile.velocity.X * 0.1f, Projectile.velocity.Y * 0.1f, 120, default, 0.8f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        /// <summary>飞行中吐追踪弹：没有目标就不产（返回 false，不消耗分裂名额）。</summary>
        private bool SpawnSplitBullet()
        {
            if (Main.myPlayer != Projectile.owner)
                return false;

            int targetIndex = PickGhostTarget();
            if (targetIndex < 0)
                return false;

            int splitDamage = Math.Max(1, (int)(WeaponDamage * SplitDamageRatio));

            Vector2 pathDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 spawnPos = Projectile.Center;

            Projectile.NewProjectile(Projectile.GetSource_FromThis(), spawnPos,
                pathDir * MaliceSplitBullet.Speed, ModContent.ProjectileType<MaliceSplitBullet>(),
                splitDamage, 0f, Projectile.owner, 0f, 0f, targetIndex + 1f);

            return true;
        }

        private void AI_Attached()
        {
            NPC target = null;
            if (AttachedNPC >= 0 && AttachedNPC < Main.maxNPCs)
                target = Main.npc[AttachedNPC];

            if (target == null || !target.active)
            {
                Explode();
                return;
            }

            Projectile.Center = target.Center + new Vector2(0f, -target.height * 0.25f);
            Projectile.velocity = Vector2.Zero;
            Projectile.damage = 0;

            // 附着期间每 20 帧吐一枚追踪弹（localAI[0] 在附着阶段当产弹计时器用）
            if (++Projectile.localAI[0] >= AttachReleaseInterval)
            {
                Projectile.localAI[0] = 0f;
                SpawnAttachedSplit();
            }

            Timer--;
            if (Timer <= 0f)
            {
                Explode();
            }
        }

        /// <summary>
        /// 附着时吐出的追踪弹：照抄灾厄幻想符札的"魂球"生成逻辑。
        /// 1000px 内选目标（优先能直连、>50px；都空着才收备选），随机取一个；
        /// 初速随机方向，生成时把目标塞进追踪弹的 ai[2] 让它优先追这一个。
        /// 没有任何目标就不产（符札那边是放一个空壳，这里直接跳过）。
        /// </summary>
        private void SpawnAttachedSplit()
        {
            if (Main.myPlayer != Projectile.owner)
                return;

            int targetIndex = PickGhostTarget();
            if (targetIndex < 0)
                return;

            int damage = Math.Max(1, (int)(WeaponDamage * AttachedSplitDamageRatio));
            Vector2 dir = Main.rand.NextVector2Unit();

            Projectile split = Projectile.NewProjectileDirect(Projectile.GetSource_FromThis(), Projectile.Center,
                dir * MaliceSplitBullet.Speed, ModContent.ProjectileType<MaliceSplitBullet>(),
                damage, 0f, Projectile.owner, 0f, 0f, targetIndex + 1f);

            if (split is { active: true })
                split.netUpdate = true;

            for (int i = 0; i < 4; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center,
                    DustID.PurpleTorch, Main.rand.NextVector2Circular(2f, 2f), 100, default, 1.2f);
                dust.noGravity = true;
            }
        }

        /// <summary>幻想符札式选目标：直连池优先，其次备选池，都没有返回 -1。</summary>
        private int PickGhostTarget()
        {
            const float Range = 1000f;

            Span<int> visible = stackalloc int[Main.maxNPCs];
            Span<int> fallback = stackalloc int[Main.maxNPCs];
            int visibleCount = 0;
            int fallbackCount = 0;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || !npc.CanBeChasedBy(Projectile))
                    continue;

                float distance = Vector2.Distance(npc.Center, Projectile.Center);
                if (distance >= Range)
                    continue;

                if (Collision.CanHit(Projectile.position, Projectile.width, Projectile.height,
                        npc.position, npc.width, npc.height) && distance > 50f)
                    visible[visibleCount++] = i;
                else if (visibleCount == 0)
                    fallback[fallbackCount++] = i;
            }

            if (visibleCount > 0)
                return visible[Main.rand.Next(visibleCount)];
            if (fallbackCount > 0)
                return fallback[Main.rand.Next(fallbackCount)];
            return -1;
        }

        private void Explode()
        {
            if (Main.myPlayer == Projectile.owner)
            {
                int damage = Math.Max(1, (int)(WeaponDamage * ExplosionDamageRatio));
                float radiusSq = ExplosionRadius * ExplosionRadius;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC target = Main.npc[i];
                    if (!target.active || target.friendly || target.dontTakeDamage)
                        continue;
                    if (Vector2.DistanceSquared(target.Center, Projectile.Center) <= radiusSq)
                    {
                        target.SimpleStrikeNPC(damage, 2, false, 0, null, false, 0, true);
                        target.netUpdate = true;
                    }
                }
            }

            SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);

            for (int i = 0; i < 18; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                    Main.rand.NextVector2CircularEdge(1f, 1f) * 6f, 100, default, 2f);
                dust.noGravity = true;
            }

            Projectile.Kill();
        }

        public override void PostDraw(Color lightColor)
        {
            if (State != StateFlight)
                return;

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.PointWrap,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);

            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, new Color(89, 20, 178), 1f, 0.9f, 1f, 40f);
            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, new Color(150, 60, 255), 0.6f, 0.9f, 1f, 40f);
            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, Color.White, 0.35f, 0.9f, 1f, 40f);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (State != StateFlight)
                return;

            Vector2 hitDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            if (Main.myPlayer == Projectile.owner)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, Vector2.Zero,
                    ModContent.ProjectileType<MaliceHitStar>(), 0, 0f, Projectile.owner, hitDir.X, hitDir.Y);

                MalicePlayer mp = Main.player[Projectile.owner].GetModPlayer<MalicePlayer>();
                mp.maliceCount++;
                mp.TryStartAutoReload(target.Center);
            }

            State = StateAttached;
            AttachedNPC = target.whoAmI;
            Timer = AttachDuration;
            Projectile.localAI[0] = 0f; // 附着阶段改用这个当产弹计时器
            Projectile.velocity = Vector2.Zero;
            Projectile.timeLeft = 300;
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (State == StateFlight)
            {
                SpawnRollVisual(oldVelocity);
                State = StateRolled;
                Projectile.Kill();
            }
            return false;
        }

        public override void OnKill(int timeLeft)
        {
            if (State == StateFlight)
            {
                SpawnRollVisual(Projectile.velocity);
            }
        }

        private void SpawnRollVisual(Vector2 velocity)
        {
            if (Main.myPlayer != Projectile.owner)
                return;

            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, velocity,
                ModContent.ProjectileType<MaliceMotherBulletRoll>(), 0, 0f, Projectile.owner);
        }
    }
}
