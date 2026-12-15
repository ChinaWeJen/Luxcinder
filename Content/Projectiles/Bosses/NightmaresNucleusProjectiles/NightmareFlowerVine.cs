using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    /// <summary>
    /// 花圃被动 · 花藤（V2 设计案：半区花血 ≥1% 时，随机一朵花 40f 预警后朝玩家射藤）。
    /// <para>
    /// 时间轴：40f 预警（细瞄准线 + 花心蓄能）→ 14f 抽长 → 5f 停驻 → 12f 收回。
    /// 命中不走 Projectile 矩形碰撞（斜线用矩形判定会很糟糕），自己沿藤身做点到线段距离判定，
    /// 服务器结算、按玩家无敌帧自然去重。斑点/藤身全部程序化绘制，无新贴图。
    /// </para>
    /// </summary>
    public class NightmareFlowerVine : ModProjectile, INightmaresNucleusOwnedProjectile
    {
        public const int TelegraphTicks = 40;
        /// <summary>核心藤蔓（本体发射）用的预警时长：30f。</summary>
        public const int CoreTelegraphTicks = 30;
        private const int ExtendTicks = 14;
        private const int HoldTicks = 5;
        private const int RetractTicks = 12;

        // ── 本体藤蔓（核心模式）独立节奏：扫角 15° → 45°，角速度与伸出速度各 ×0.5 ──
        /// <summary>伸出时长：14f → 28f（伸出速度减半）。</summary>
        public const int CoreExtendTicks = 28;
        /// <summary>整段扫掠时长：45° ÷ (15°/14f × 0.5) = 84f（角速度减半，伸出结束后继续转）。</summary>
        public const int CoreSweepTicks = 84;
        public const int CoreHoldTicks = 5;
        public const int CoreRetractTicks = 12;

        private int ExtendDuration => CoreMode ? CoreExtendTicks : ExtendTicks;
        private int SweepDuration => CoreMode ? CoreSweepTicks : ExtendTicks;
        private int HoldDuration => CoreMode ? CoreHoldTicks : HoldTicks;
        private int RetractDuration => CoreMode ? CoreRetractTicks : RetractTicks;

        private const float HitRadius = 13f;
        private const float ReachPadding = 96f;

        /// <summary>
        /// 本体藤蔓模式：ai[0] = 基准角度，ai[1] = 扫过角度（有符号，正 = 顺时针），
        /// localAI[1] = 固定长度。花藤仍走"追踪玩家 → 40f 锁定"的老路。
        /// </summary>
        private bool CoreMode => Projectile.ai[1] != 0f;

        private int TelegraphDuration => CoreMode ? CoreTelegraphTicks : TelegraphTicks;

        private static readonly Color BaseColor = new(96, 52, 168);
        private static readonly Color LeafColor = new(120, 210, 150);
        private static readonly Color TipColor = new(178, 255, 196);
        // shader 藤身的顶点 tint（shader 自己也会走一遍根紫→叶绿，顶点色只做轻微偏移）
        private static readonly Color TintRoot = new(198, 170, 255);
        private static readonly Color TintTip = new(226, 255, 222);

        /// <summary>复用控制点数组，避免每帧 new。</summary>
        private readonly Vector2[] _vinePoints = new Vector2[10];

        // 全程自绘（PreDraw 返回 false），贴图只当 tML 的锚点
        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public int SourceBossId => (int)Projectile.ai[2] - 1;

        public void BindToBoss(int bossId)
        {
            Projectile.ai[2] = bossId + 1;
            Projectile.netUpdate = true;
        }

        /// <summary>藤长与当前长度不属于 ai，需要单独同步（本体藤蔓的长度由 Boss 一次性写入）。</summary>
        public override void SendExtraAI(System.IO.BinaryWriter writer)
        {
            writer.Write(Projectile.localAI[1]);
        }

        public override void ReceiveExtraAI(System.IO.BinaryReader reader)
        {
            Projectile.localAI[1] = reader.ReadSingle();
        }

        private int Timer => (int)Projectile.localAI[0];
        private float MaxLength => Projectile.localAI[1];
        private float CurrentLength => Projectile.localAI[2];

        private static int TotalTicks => TelegraphTicks + ExtendTicks + HoldTicks + RetractTicks;

        /// <summary>本体藤蔓：由 Boss 在生成时一次性写入角度/扫角/长度。</summary>
        public void BindCoreVine(int bossId, float baseAngle, float sweepRadians, float maxLength)
        {
            Projectile.ai[0] = baseAngle;
            Projectile.ai[1] = sweepRadians;
            Projectile.ai[2] = bossId + 1;
            Projectile.localAI[1] = maxLength;

            // 本体藤蔓要画在本体图层后面（走 DrawBehind 的物块之后缓存）
            Projectile.hide = true;

            Vector2 dir = baseAngle.ToRotationVector2();
            Projectile.velocity = dir;
            Projectile.rotation = baseAngle;
            Projectile.timeLeft = CoreTelegraphTicks + CoreSweepTicks + CoreHoldTicks + CoreRetractTicks + 10;
            Projectile.netUpdate = true;
        }

        public override void DrawBehind(int index, System.Collections.Generic.List<int> behindNPCsAndTiles,
            System.Collections.Generic.List<int> behindNPCs, System.Collections.Generic.List<int> behindProjectiles,
            System.Collections.Generic.List<int> overPlayers, System.Collections.Generic.List<int> overWiresUI)
        {
            // 只有本体藤蔓换层；花藤保持默认（画在花前面）
            if (CoreMode)
                behindNPCsAndTiles.Add(index);
        }

        public override void SetDefaults()
        {
            Projectile.width = 24;
            Projectile.height = 24;
            // 伤害全部手动结算，关掉原版矩形碰撞，避免斜藤出现"隔空命中"
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.aiStyle = -1;
            Projectile.timeLeft = TotalTicks + 10;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            Projectile.localAI[0]++;
            int timer = Timer;

            if (!HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            if (timer < TelegraphDuration)
            {
                if (CoreMode)
                {
                    // 本体藤蔓：预警期方向固定，不追玩家
                    Projectile.rotation = Projectile.ai[0];
                    Projectile.velocity = Projectile.ai[0].ToRotationVector2();
                }
                else
                {
                    UpdateTelegraph();
                }

                EmitChargeDust(timer);
                return;
            }

            if (timer == TelegraphDuration)
            {
                if (CoreMode)
                    LockCoreAim();
                else
                    LockAim();
            }

            if (CoreMode)
            {
                // 抽长期间整排藤沿 sweep 方向旋转（正 = 顺时针），伸出结束后继续转到 CoreSweepTicks
                int sinceFire = timer - TelegraphDuration;
                float spinT = MathHelper.Clamp(sinceFire / (float)SweepDuration, 0f, 1f);
                float eased = 1f - MathF.Pow(1f - spinT, 2.2f);
                float angle = Projectile.ai[0] + Projectile.ai[1] * eased;
                Projectile.rotation = angle;
                Projectile.velocity = angle.ToRotationVector2();
            }

            Projectile.localAI[2] = EvaluateLength(timer);

            if (Main.netMode != NetmodeID.MultiplayerClient && IsDamageActive(timer))
                DamagePlayers();

            if (timer >= TelegraphDuration + SweepDuration + HoldDuration + RetractDuration)
                Projectile.Kill();
        }

        /// <summary>预警期：每帧把瞄准方向更新到目标身上（只用于表现，真正锁定在 40f）。</summary>
        private void UpdateTelegraph()
        {
            Player target = FindTarget();
            if (target is null)
                return;

            Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
            Projectile.rotation = dir.ToRotation();
        }

        /// <summary>40f 到点：锁死方向与长度，之后不再追踪玩家。</summary>
        private void LockAim()
        {
            Player target = FindTarget();
            Vector2 dir = target is null
                ? (Projectile.rotation.ToRotationVector2().LengthSquared() > 0.01f
                    ? Projectile.rotation.ToRotationVector2()
                    : Vector2.UnitY)
                : (target.Center + target.velocity * 6f - Projectile.Center).SafeNormalize(Vector2.UnitY);

            Projectile.velocity = dir;
            Projectile.rotation = dir.ToRotation();
            Projectile.localAI[1] = target is null
                ? 520f
                : Vector2.Distance(Projectile.Center, target.Center) + ReachPadding;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                // 临时诊断：确认藤的起点/方向/长度是否正常（观感排障用，定位完删）
                Mod.Logger.Info(
                    $"[FlowerVine] origin=({Projectile.Center.X:0},{Projectile.Center.Y:0}) " +
                    $"dir=({dir.X:0.00},{dir.Y:0.00}) maxLen={Projectile.localAI[1]:0} " +
                    $"target=({target?.Center.X ?? 0:0},{target?.Center.Y ?? 0:0})");
            }
        }

        /// <summary>本体藤蔓 30f 到点：方向与长度在生成时已固定，这里只做一次自检。</summary>
        private void LockCoreAim()
        {
            Projectile.rotation = Projectile.ai[0];
            Projectile.velocity = Projectile.ai[0].ToRotationVector2();
            Projectile.netUpdate = true;
        }

        private float EvaluateLength(int timer)
        {
            int sinceFire = timer - TelegraphDuration;
            if (sinceFire < 0)
                return 0f;

            if (sinceFire < ExtendDuration)
            {
                float t = sinceFire / (float)ExtendDuration;
                float eased = 1f - MathF.Pow(1f - t, 3f);
                return MaxLength * eased;
            }

            if (sinceFire < SweepDuration + HoldDuration)
                return MaxLength;

            float rt = (sinceFire - SweepDuration - HoldDuration) / (float)RetractDuration;
            return MaxLength * (1f - MathHelper.Clamp(rt, 0f, 1f));
        }

        private bool IsDamageActive(int timer)
        {
            int sinceFire = timer - TelegraphDuration;
            return sinceFire >= 0 && sinceFire < SweepDuration + HoldDuration;
        }

        private Vector2 AimDirection => Projectile.velocity.LengthSquared() > 0.0001f
            ? Projectile.velocity.SafeNormalize(Vector2.UnitY)
            : Projectile.rotation.ToRotationVector2();

        /// <summary>藤身采样点（t=0 花心，t=1 尖端）；摆动只作用于表现，判定走直线。</summary>
        private Vector2 VinePoint(float t, float time)
        {
            Vector2 dir = AimDirection;
            Vector2 perp = new(-dir.Y, dir.X);
            float sway = MathF.Sin(t * 8.5f - time * 5.5f) * 9f * t;
            return Projectile.Center + dir * (CurrentLength * t) + perp * sway;
        }

        private void DamagePlayers()
        {
            int bossId = SourceBossId;
            if (bossId < 0 || bossId >= Main.maxNPCs)
                return;

            NPC boss = Main.npc[bossId];
            if (!boss.active || boss.type != ModContent.NPCType<NightmaresNucleus>())
                return;

            Vector2 start = Projectile.Center;
            Vector2 end = start + AimDirection * CurrentLength;
            if (Vector2.DistanceSquared(start, end) < 64f)
                return;

            PlayerDeathReason reason = PlayerDeathReason.ByNPC(bossId);
            int damage = NightmaresNucleus.FlowerVineDamage;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player player = Main.player[i];
                if (player is null || !player.active || player.dead || player.ghost)
                    continue;

                Vector2 closest = ClosestPointOnSegment(player.Center, start, end);
                float reach = HitRadius + Math.Max(player.width, player.height) * 0.34f;
                if (Vector2.DistanceSquared(closest, player.Center) > reach * reach)
                    continue;

                int hitDirection = player.Center.X < Projectile.Center.X ? -1 : 1;
                player.Hurt(reason, damage, hitDirection);
            }
        }

        private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.LengthSquared();
            if (lengthSq <= 0.0001f)
                return a;

            float t = MathHelper.Clamp(Vector2.Dot(point - a, ab) / lengthSq, 0f, 1f);
            return a + ab * t;
        }

        private Player FindTarget()
        {
            int index = Player.FindClosest(Projectile.Center, 1, 1);
            if (index < 0 || index >= Main.maxPlayers)
                return null;

            Player candidate = Main.player[index];
            return candidate is { active: true, dead: false } ? candidate : null;
        }

        private void EmitChargeDust(int timer)
        {
            if (Main.dedServ || !Main.rand.NextBool(3))
                return;

            float progress = MathHelper.Clamp(timer / (float)TelegraphDuration, 0f, 1f);
            Vector2 dir = AimDirection;
            Vector2 spawn = Projectile.Center + dir * Main.rand.NextFloat(6f, 26f) + Main.rand.NextVector2Circular(12f, 12f);

            Dust dust = Dust.NewDustPerfect(spawn, DustID.PurpleTorch,
                dir * Main.rand.NextFloat(0.4f, 1.6f), 120, default,
                MathHelper.Lerp(0.7f, 1.3f, progress));
            dust.noGravity = true;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;

            int timer = Timer;
            float time = Main.GlobalTimeWrappedHourly;
            Vector2 origin = Projectile.Center - Main.screenPosition;
            Vector2 dir = AimDirection;

            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;

            if (timer < TelegraphDuration)
            {
                Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
                if (CoreMode && strip is { IsDisposed: false })
                {
                    // 本体藤蔓：扇形危险区 + 充能粗线 + 尖端落点标记
                    spriteBatch.End();
                    spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                        DepthStencilState.None, Main.Rasterizer, null, view);
                    DrawCoreTelegraph(spriteBatch, bloom, strip, origin, timer, time);
                    spriteBatch.End();
                    spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                        DepthStencilState.None, Main.Rasterizer, null, view);
                    return false;
                }

                if (strip is not { IsDisposed: false } && bloom is not { IsDisposed: false })
                    return false;

                spriteBatch.End();
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, view);
                DrawTelegraph(spriteBatch, bloom, origin, dir, timer, time);
                spriteBatch.End();
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                    DepthStencilState.None, Main.Rasterizer, null, view);
            }
            else
            {
                // 藤身全部由 NightmareVine.fx 生成（LuxPrimitiveTrail 只负责几何）
                DrawVineShader(bloom, time);
            }

            return false;
        }

        /// <summary>
        /// 本体藤蔓预警（30f）：一根会扫过 15° 的危险区，用"扇形填充 + 充能粗线 + 落点光"表达，
        /// 不再用细珠链（细线在花丛/雾里根本看不清）。
        /// </summary>
        private void DrawCoreTelegraph(SpriteBatch spriteBatch, Texture2D bloom, Texture2D strip,
            Vector2 origin, int timer, float time)
        {
            float progress = MathHelper.Clamp(timer / (float)TelegraphDuration, 0f, 1f);
            float length = Projectile.localAI[1];
            float baseAngle = Projectile.ai[0];
            float sweep = Projectile.ai[1];

            // 1) 会扫过的扇形：从内半径开始铺，避免四根藤在核心处叠成一坨白
            const float innerRadius = 30f;
            float fanAlpha = 0.10f + 0.34f * progress;
            DrawFan(spriteBatch, strip, origin, baseAngle, baseAngle + sweep, innerRadius, length, fanAlpha);

            // 2) 主轴充能：越接近发射越粗越亮
            float width = MathHelper.Lerp(3.5f, 15f, progress * progress);
            DrawBar(spriteBatch, strip, origin, baseAngle, innerRadius, length, width,
                Color.Lerp(BaseColor, LeafColor, progress) * (0.28f + 0.55f * progress));
            DrawBar(spriteBatch, strip, origin, baseAngle, innerRadius, length, width * 0.34f,
                TipColor * (0.16f + 0.5f * progress));

            // 3) 落点光：告诉玩家藤会伸到哪里
            Vector2 tip = origin + baseAngle.ToRotationVector2() * length;
            float pulse = 0.75f + 0.25f * MathF.Sin(time * 14f);
            spriteBatch.Draw(bloom, tip, null, TipColor * ((0.20f + 0.55f * progress) * pulse), 0f,
                bloom.Size() * 0.5f, (14f + 30f * progress) / bloom.Width, SpriteEffects.None, 0f);
            spriteBatch.Draw(bloom, tip, null, Color.White * ((0.10f + 0.40f * progress) * pulse), 0f,
                bloom.Size() * 0.5f, (6f + 12f * progress) / bloom.Width, SpriteEffects.None, 0f);

            // 4) 核心蓄能环（四根共用同一个起点，只在第一根上画一次由 alpha 抖动掩盖重叠）
            float ringRadius = MathHelper.Lerp(40f, 18f, progress);
            const int ringSteps = 22;
            for (int i = 0; i < ringSteps; i++)
            {
                Vector2 p = origin + (MathHelper.TwoPi * i / ringSteps).ToRotationVector2() * ringRadius;
                spriteBatch.Draw(bloom, p, null, BaseColor * (0.12f + 0.45f * progress), 0f,
                    bloom.Size() * 0.5f, 0.045f, SpriteEffects.None, 0f);
            }
        }

        /// <summary>扇面：软带切片（软带横截面自带羽化，重叠后是连续填充）。</summary>
        private static void DrawFan(SpriteBatch spriteBatch, Texture2D strip, Vector2 origin,
            float fromAngle, float toAngle, float innerRadius, float outerRadius, float alpha)
        {
            float span = toAngle - fromAngle;
            if (alpha <= 0.004f || MathF.Abs(span) < 0.001f)
                return;

            int slices = Math.Max(3, (int)(MathF.Abs(span) / 0.0175f));   // ≈1° 一片
            float step = span / slices;
            float barLength = MathF.Max(4f, outerRadius - innerRadius);
            float sliceWidth = MathF.Abs(step) * outerRadius * 1.5f;
            Vector2 texOrigin = new(0f, strip.Height * 0.5f);
            Vector2 scale = new(barLength / strip.Width, sliceWidth / strip.Height);

            for (int i = 0; i < slices; i++)
            {
                float angle = fromAngle + step * (i + 0.5f);
                Vector2 start = origin + angle.ToRotationVector2() * innerRadius;
                spriteBatch.Draw(strip, start, null, BaseColor * alpha, angle, texOrigin, scale,
                    SpriteEffects.None, 0f);
            }
        }

        /// <summary>一根沿 angle 的软带（充能线用）。</summary>
        private static void DrawBar(SpriteBatch spriteBatch, Texture2D strip, Vector2 origin,
            float angle, float innerRadius, float outerRadius, float width, Color color)
        {
            float barLength = MathF.Max(4f, outerRadius - innerRadius);
            Vector2 start = origin + angle.ToRotationVector2() * innerRadius;
            Vector2 texOrigin = new(0f, strip.Height * 0.5f);
            Vector2 scale = new(barLength / strip.Width, width / strip.Height);
            spriteBatch.Draw(strip, start, null, color, angle, texOrigin, scale, SpriteEffects.None, 0f);
        }

        /// <summary>
        /// 花藤预警（40f）：和本体藤蔓同一套可读性表达——「充能光带 + 落点光 + 花心蓄能环」。
        /// 光带走 <see cref="ProceduralNoises.SoftStripPremultiplied"/>（柔边软带，斜着也不会被拉成一片），
        /// 长度取"到玩家距离 + ReachPadding"，方向每帧跟随玩家，和发射瞬间锁定的方向一致。
        /// </summary>
        private void DrawTelegraph(SpriteBatch spriteBatch, Texture2D bloom,
            Vector2 origin, Vector2 dir, int timer, float time)
        {
            float progress = MathHelper.Clamp(timer / (float)TelegraphDuration, 0f, 1f);

            Player target = FindTarget();
            float lineLength = target is null
                ? 0f
                : Vector2.Distance(Projectile.Center, target.Center) + ReachPadding;

            Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
            bool stripReady = strip is { IsDisposed: false };
            if (stripReady && lineLength > 24f)
            {
                float angle = dir.ToRotation();
                const float innerRadius = 10f;

                // 1) 危险区光带：越接近发射越宽越亮
                float width = MathHelper.Lerp(4f, 14f, progress * progress);
                DrawBar(spriteBatch, strip, origin, angle, innerRadius, lineLength, width,
                    Color.Lerp(BaseColor, LeafColor, progress) * (0.16f + 0.36f * progress));

                // 2) 中轴亮线：给出精确的命中线
                DrawBar(spriteBatch, strip, origin, angle, innerRadius, lineLength, width * 0.32f,
                    TipColor * (0.10f + 0.34f * progress));

                // 3) 落点光：藤会伸到哪，一眼能看出来
                if (bloom is { IsDisposed: false })
                {
                    Vector2 tip = origin + dir * lineLength;
                    float pulse = 0.72f + 0.28f * MathF.Sin(time * 14f);
                    spriteBatch.Draw(bloom, tip, null, TipColor * ((0.18f + 0.50f * progress) * pulse), 0f,
                        bloom.Size() * 0.5f, (10f + 24f * progress) / bloom.Width, SpriteEffects.None, 0f);
                }
            }

            if (bloom is not { IsDisposed: false })
                return;

            // 4) 花心蓄能：柔光填充 + 一圈珠链环（收缩 = 即将发射）
            float fillRadius = MathHelper.Lerp(6f, 20f, progress);
            spriteBatch.Draw(bloom, origin, null, BaseColor * (0.34f + 0.50f * progress), 0f,
                bloom.Size() * 0.5f, fillRadius * 2f / bloom.Width, SpriteEffects.None, 0f);

            float ringRadius = MathHelper.Lerp(38f, 14f, progress);
            const int RingSteps = 24;
            for (int i = 0; i < RingSteps; i++)
            {
                Vector2 p = origin + (MathHelper.TwoPi * i / RingSteps).ToRotationVector2() * ringRadius;
                spriteBatch.Draw(bloom, p, null, TipColor * (0.12f + 0.38f * progress), 0f,
                    bloom.Size() * 0.5f, 0.045f, SpriteEffects.None, 0f);
            }
        }

        /// <summary>
        /// 藤身 = 完全 shader 程序化（NightmareVine.fx）：噪声驱动纤维 / 叶脉 / 尖刺 / 尖端白热。
        /// <see cref="LuxPrimitiveTrail"/> 只负责沿藤路径生成带状几何，UV 的 u = 沿藤进度。
        /// </summary>
        private void DrawVineShader(Texture2D bloom, float time)
        {
            float length = CurrentLength;
            if (length < 4f)
                return;

            Effect effect = LuxShader.NightmareVine;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed)
            {
                // shader 缺失时退回旧的柔光珠链，至少不会整条藤隐形
                DrawVineFallback(bloom, time);
                return;
            }

            const int ControlPoints = 10;
            Vector2[] points = _vinePoints;
            for (int i = 0; i < ControlPoints; i++)
                points[i] = VinePoint(i / (ControlPoints - 1f), time);

            Main.spriteBatch.End();

            // 外圈柔光 + 藤身本体：同一 Effect，合并成一次 draw call
            LuxTrailBridge.Begin(effect, noise, time);

            LuxTrailBridge.Draw(points, -Main.screenPosition,
                t => MathHelper.Lerp(22f, 6f, t),
                t => Color.Lerp(BaseColor, LeafColor, t) * (0.20f * MathHelper.Lerp(0.45f, 1f, t)),
                effect, noise, time, 26, true);

            LuxTrailBridge.Draw(points, -Main.screenPosition,
                t => MathHelper.Lerp(8.5f, 1.9f, t),
                t => Color.Lerp(TintRoot, TintTip, t),
                effect, noise, time, 26, true);

            LuxTrailBridge.End();

            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }

        /// <summary>旧版柔光珠链：只在 shader 缺失时兜底。</summary>
        private void DrawVineFallback(Texture2D bloom, float time)
        {
            float length = CurrentLength;
            if (length < 4f || bloom is null || bloom.IsDisposed)
                return;

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            int steps = Math.Max(2, (int)(length / 8f));
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 p = VinePoint(t, time) - Main.screenPosition;
                float brightness = MathHelper.Lerp(0.35f, 1f, t);
                Color color = Color.Lerp(BaseColor, LeafColor, t) * brightness;

                Main.spriteBatch.Draw(bloom, p, null, color * 0.80f, 0f,
                    bloom.Size() * 0.5f, 0.055f, SpriteEffects.None, 0f);
            }

            Vector2 tip = VinePoint(1f, time) - Main.screenPosition;
            Main.spriteBatch.Draw(bloom, tip, null, TipColor * 0.55f, 0f,
                bloom.Size() * 0.5f, 0.30f, SpriteEffects.None, 0f);

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }

        private bool HasActiveSourceBoss()
        {
            int bossId = SourceBossId;
            if (bossId < 0 || bossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[bossId];
            return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
        }
    }
}
