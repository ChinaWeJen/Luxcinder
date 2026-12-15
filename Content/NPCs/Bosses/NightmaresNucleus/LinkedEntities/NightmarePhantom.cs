using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

/// <summary>
/// 梦魇核心 V2 · 虚影（新案：仅二阶段）：
/// 4 只常驻本体周围，**全程不可被攻击**、无接触伤害、与本体共享血条（纯表现分身）。
/// <para>
/// ai[0] = 本体 whoAmI；ai[1] = 序号 0~3；ai[2] = 预留（旧受击窗字段，已停用）；
/// ai[3] = 「散开」剩余帧（腐影轰击开场由本体写入；&lt;0 = 接力守角哨兵）。
/// </para>
/// </summary>
public sealed class NightmarePhantom : ModNPC
{
    /// <summary>「本体 + 4 虚影散开」的开场外扩帧数。</summary>
    internal const int ScatterTicks = 26;

    /// <summary>ai[3] 哨兵：-2 = 二阶段本体激光期间临时散到四个象限；-1 = 接力守角。</summary>
    internal const float EclipseAnchor = -2f;

    /// <summary>临时散开时虚影离本体中心的距离（像素）。</summary>
    internal const float EclipseQuadrantRadius = 420f;

    /// <summary>ai[3] = -3：二阶段象限激光期间飞向四个角落。</summary>
    internal const float EclipseCornerAnchor = -3f;

    private const int BossFrameCount = 10;
    private const float OrbitRadiusPx = 0f;       // 叠在本体身上
    private const float OrbitRadiusPulsePx = 4f;
    private const float OrbitAngularSpeed = 0.55f;
    private const float ScatterRadiusBonusPx = 138f;
    private const float FollowLerp = 0.085f;
    private const float RelayFollowLerp = 0.16f;
    private const float BodyScale = 1.5f;         // 与放大后的本体同尺寸
    private const float GuardBodyScale = 0.55f;   // 四角守角哨兵仍用较小尺寸
    private const float BodyTint = 0.462f;         // 身体基础亮度（太低会只剩眼睛）

    /// <summary>接触伤害：散开（ScatterTicksLeft &gt; 0）与守角/象限复位途中关闭。</summary>
    private static int ContactDamage => Main.masterMode ? 100 : Main.expertMode ? 70 : 50;

    /// <summary>复位途中免接触伤害判定半径：回到本体轨道附近才恢复接触伤害。</summary>
    private const float ReturnNoContactRadiusSq = 96f * 96f;

    /// <summary>散开/守角锚点结束后飞回本体轨道（复位）的途中不造成接触伤害。</summary>
    private bool IsResettingToOrbit(NPC boss)
        => ScatterTicksLeft == 0f && Vector2.DistanceSquared(NPC.Center, boss.Center) > ReturnNoContactRadiusSq;

    private static readonly Color GhostTint = new(96, 52, 168);
    private static readonly Color RimTint = new(202, 158, 255);

    private const string EyeBallTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/EyeBall";
    private const string PupilTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Pupil";
    private const string EyeSocketTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/UndersideOfTheEye";

    /// <summary>四只虚影对应 CMYK 四色（加法混合下 K 用近黑深紫，靠眼睛/亮边保持可见）。</summary>
    private static readonly Color[][] CmykLayerTints =
    {
        // C：青
        new[] { new Color(40, 200, 235), new Color(105, 235, 255), new Color(20, 110, 160) },
        // M：品红
        new[] { new Color(235, 50, 210), new Color(255, 125, 235), new Color(150, 25, 130) },
        // Y：黄
        new[] { new Color(235, 210, 60), new Color(255, 240, 130), new Color(150, 120, 20) },
        // K：黑（深紫，纯黑在加法下不可见）
        new[] { new Color(62, 54, 84), new Color(128, 112, 160), new Color(30, 24, 42) }
    };

    /// <summary>各层权重（总和 ≈1，避免加法过曝）。</summary>
    private static readonly float[] BodyLayerWeights = { 0.50f, 0.28f, 0.22f };

    private Color[] LayerTints => CmykLayerTints[Order % CmykLayerTints.Length];

    private Vector2 _jitterOffset;
    private Vector2 _jitterTarget;
    private int _jitterTimer;

    private static Texture2D _eyeBallTexture;
    private static Texture2D _pupilTexture;
    private static Texture2D _eyeSocketTexture;

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmaresNucleus";

    private int BossId => (int)NPC.ai[0];

    private int Order => Math.Clamp((int)NPC.ai[1], 0, 3);

    /// <summary>散开剩余帧，由本体在腐影轰击开场写入。</summary>
    private float ScatterTicksLeft
    {
        get => NPC.ai[3];
        set => NPC.ai[3] = value;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    public override void SetDefaults()
    {
        NPC.width = 78;
        NPC.height = 118;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.knockBackResist = 0f;
        // 虚影有碰撞伤害；散开期间由 AI 临时关闭。
        NPC.damage = 50;
        NPC.defDamage = 50;
        NPC.defense = 0;
        NPC.lifeMax = 1;
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.boss = false;
        NPC.chaseable = false;
        NPC.netAlways = true;
        NPC.npcSlots = 0f;
        NPC.value = 0f;
        NPC.HitSound = null;
        NPC.DeathSound = null;
    }

    public override void AI()
    {
        if (!TryGetBoss(out NPC boss))
        {
            // 本体没了（死亡/脱战/被清场）：虚影静默消失，不掉落不播报
            NPC.active = false;
            return;
        }

        if (ScatterTicksLeft > 0f)
            ScatterTicksLeft -= 1f;

        // 纯表现分身：无血无防、不可被选中；血条数值直接镜像本体（"共享血量"只是设定层面的对齐）
        NPC.lifeMax = boss.lifeMax;
        NPC.life = boss.life;
        NPC.width = boss.width;
        NPC.height = boss.height;
        bool contactActive = ScatterTicksLeft < 0f
            || (ScatterTicksLeft == 0f && !IsResettingToOrbit(boss));
        NPC.damage = contactActive ? ContactDamage : 0;
        NPC.dontTakeDamage = !IsHitWindowOpen;
        NPC.chaseable = IsHitWindowOpen;

        float time = Main.GlobalTimeWrappedHourly;

        // ai[3] < 0：接力守角（-1）或二阶段激光期间临时四象限散开（-2）
        if (ScatterTicksLeft < 0f)
        {
            Vector2 anchor = ScatterTicksLeft == EclipseAnchor
                ? GetEclipseQuadrantTarget(boss)
                : NightmaresNucleus.GetRelayGuardCorner(boss, Order);

            NPC.Center = Vector2.Lerp(NPC.Center, anchor, RelayFollowLerp);
            NPC.velocity = Vector2.Zero;

            float guardPulse = 0.55f + 0.25f * MathF.Sin(time * 2.6f + Order * 2.1f);
            Lighting.AddLight(NPC.Center, 0.32f * guardPulse, 0.12f * guardPulse, 0.48f * guardPulse);
            return;
        }

        float angle = time * OrbitAngularSpeed + Order * MathHelper.PiOver2 + BossId * 0.37f;
        float scatter = ScatterTicksLeft > 0f
            ? MathF.Sin(ScatterTicksLeft / ScatterTicks * MathHelper.Pi)
            : 0f;
        float radius = OrbitRadiusPx
            + MathF.Sin(time * 1.3f + Order) * OrbitRadiusPulsePx
            + scatter * ScatterRadiusBonusPx;

        Vector2 target = boss.Center
            + angle.ToRotationVector2() * radius
            + new Vector2(0f, MathF.Sin(time * 2.1f + Order * 1.7f) * 10f);

        NPC.Center = Vector2.Lerp(NPC.Center, target, FollowLerp);
        NPC.velocity = Vector2.Zero;

        float pulse = 0.55f + 0.25f * MathF.Sin(time * 2.6f + Order * 2.1f);
        Lighting.AddLight(NPC.Center, 0.28f * pulse, 0.1f * pulse, 0.42f * pulse);
    }

    /// <summary>二阶段本体激光期间：四只虚影临时到本体周围四个象限。</summary>
    private Vector2 GetEclipseQuadrantTarget(NPC boss)
    {
        float angle = Order switch
        {
            0 => -MathHelper.Pi * 0.75f,   // 左上
            1 => -MathHelper.PiOver4,      // 右上
            2 => MathHelper.PiOver4,       // 右下
            _ => MathHelper.Pi * 0.75f     // 左下
        };

        return boss.Center + angle.ToRotationVector2() * EclipseQuadrantRadius;
    }

    private bool TryGetBoss(out NPC boss)
    {
        boss = null;
        int id = BossId;
        if (id < 0 || id >= Main.maxNPCs)
            return false;

        NPC candidate = Main.npc[id];
        if (candidate is null || !candidate.active || candidate.type != ModContent.NPCType<NightmaresNucleus>())
            return false;

        boss = candidate;
        return true;
    }

    private bool TryGetNucleus(out NPC boss, out NightmaresNucleus nucleus)
    {
        nucleus = null;
        if (!TryGetBoss(out boss))
            return false;

        nucleus = boss.ModNPC as NightmaresNucleus;
        return nucleus is not null;
    }

    public override bool CheckDead() => false;

    /// <summary>受击窗是否开启（ai[2] 存结束帧）。</summary>
    public bool IsHitWindowOpen => NPC.ai[2] > Main.GameUpdateCount;

    /// <summary>开启 5 秒受击窗（由本体在攻击结束后调用）。</summary>
    public void OpenHitWindow(int ticks)
    {
        NPC.ai[2] = Main.GameUpdateCount + Math.Max(1, ticks);
        NPC.netUpdate = true;
    }

    public override bool? CanBeHitByProjectile(Projectile projectile)
    {
        if (!IsHitWindowOpen)
            return false;

        // 重要：tML 的 CombinedHooks.CanHitNPCWithProj 会把这里返回的非 null 值直接当成
        // 「允许命中」，从而**绕过原版 hostile/friendly 过滤**。如果直接返回 true，
        // 虚影在守角时会被自己的接力激光（hostile）反复命中。
        // 所以只放行玩家来源的友好弹幕，敌对/中立弹幕一律拒绝。
        if (projectile is null || projectile.hostile || !projectile.friendly || projectile.npcProj)
            return false;

        return null; // 交回原版逻辑（友好弹幕 → 可命中）
    }

    public override bool? CanBeHitByItem(Player player, Item item) => IsHitWindowOpen;

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        => ApplyPhantomDamage(damageDone);

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        => ApplyPhantomDamage(damageDone);

    /// <summary>虚影受击只承受 30% 伤害，并把这份伤害转给本体。</summary>
    private void ApplyPhantomDamage(int damage)
    {
        if (damage <= 0 || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!TryGetBoss(out NPC boss))
            return;

        // 本体处于无敌阶段（接力激光隐没、苏醒演出等）时，虚影也不该帮忙扣血
        if (boss.dontTakeDamage)
            return;

        int transfer = Math.Max(1, (int)MathF.Round(damage * 0.3f));
        if (boss.ModNPC is NightmaresNucleus nucleus)
        {
            nucleus.ApplyPhantomTransferDamage(transfer);
            boss.netUpdate = true;
            return;
        }

        boss.life = Math.Max(0, boss.life - transfer);
        boss.netUpdate = true;
        if (boss.life <= 0)
            boss.checkDead();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = 0;
        if (ScatterTicksLeft > 0f || NPC.Opacity <= 0.4f)
            return false;
        if (ScatterTicksLeft < 0f)
            return true;
        // 复位途中不造成接触伤害
        return !TryGetBoss(out NPC boss) || !IsResettingToOrbit(boss);
    }

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

    public override void DrawBehind(int index)
    {
        // 本体在常规 NPC 循环里可能后画（反向遍历），会盖住虚影；
        // 放进「NPC 之后」的投射物层，保证 4 只虚影叠在本体上面。
        Main.instance.DrawCacheNPCProjectiles.Add(index);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!TryGetBoss(out NPC boss))
            return false;

        Texture2D body = TextureAssets.Npc[ModContent.NPCType<NightmaresNucleus>()].Value;
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        Texture2D pixel = ProceduralNoises.PixelationNoise;
        if (body is null || body.IsDisposed)
            return false;

        int frameWidth = body.Width / BossFrameCount;
        if (frameWidth <= 0)
            return false;

        int frame = (int)((Main.GameUpdateCount / 9 + Order * 2) % BossFrameCount);
        Rectangle source = new(frame * frameWidth, 0, frameWidth, body.Height);
        Vector2 origin = new(frameWidth * 0.5f, body.Height * 0.5f);

        float time = Main.GlobalTimeWrappedHourly;
        float flicker = 0.72f + 0.28f * MathF.Sin(time * 11.7f + Order * 2.3f);

        // 血量越低，抖动越快/越大（本体血量比）
        float lifeRatio = boss.lifeMax > 0 ? boss.life / (float)boss.lifeMax : 1f;
        float rage = 1f - MathHelper.Clamp(lifeRatio, 0f, 1f);

        // 接力守角：当前开火的那一只要亮一圈，其余保持暗环（提示"下一个是谁"）
        bool eclipseQuadrant = ScatterTicksLeft == EclipseAnchor;
        bool eclipseCorner = ScatterTicksLeft == EclipseCornerAnchor;
        bool relayGuard = ScatterTicksLeft < 0f && !eclipseQuadrant && !eclipseCorner;

        // 常驻（环绕/散开）用无规律抖动；守角哨兵只保留轻微规律抖动，避免和角落位置打架
        Vector2 jitter;
        if (relayGuard || eclipseCorner)
        {
            jitter = new Vector2(
                MathF.Sin(time * 7.3f + Order) * 2.6f,
                MathF.Cos(time * 5.1f + Order * 1.3f) * 2.6f);
        }
        else
        {
            if (--_jitterTimer <= 0)
            {
                int minTimer = (int)MathHelper.Lerp(6f, 2f, rage);
                int maxTimer = (int)MathHelper.Lerp(11f, 4f, rage);
                if (maxTimer <= minTimer)
                    maxTimer = minTimer + 1;

                _jitterTimer = Main.rand.Next(minTimer, maxTimer);
                float amplitude = MathHelper.Lerp(8f, 16f, rage);
                _jitterTarget = Main.rand.NextVector2Circular(amplitude, amplitude);
            }

            _jitterOffset = Vector2.Lerp(_jitterOffset, _jitterTarget, MathHelper.Lerp(0.30f, 0.58f, rage));

            float highFrequency = MathHelper.Lerp(31f, 62f, rage);
            float highAmplitude = MathHelper.Lerp(2.5f, 5f, rage);
            jitter = _jitterOffset + new Vector2(
                MathF.Sin(time * highFrequency + Order * 1.7f) * highAmplitude,
                MathF.Cos(time * highFrequency * 1.16f + Order * 2.3f) * highAmplitude);
        }

        Vector2 pos = NPC.Center - screenPos + jitter;

        float drawScale = (relayGuard || eclipseCorner) ? GuardBodyScale : BodyScale;

        NightmaresNucleus nucleusForOrder = null;
        TryGetNucleus(out _, out nucleusForOrder);
        bool firing = relayGuard && nucleusForOrder != null && nucleusForOrder.RelayFiringOrder == Order;

        SpriteBatch batch = Main.spriteBatch;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        batch.End();

        // 1) 影子团底晕（先画，垫在本体后面）
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        if (bloom is not null && !bloom.IsDisposed)
        {
            float haloScale = (drawScale * body.Width * 0.95f) / bloom.Width;
            batch.Draw(bloom, pos, null, LayerTints[0] * (0.22f * flicker), 0f, bloom.Size() * 0.5f,
                haloScale, SpriteEffects.None, 0f);
        }
        batch.End();

        // 2) 本体：多层近似色加法幽灵体
        DrawPhantomBody(body, pos, source, origin, flicker, time, drawScale);

        // 3) 接力守角：开火者亮环，其余暗环
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        if (relayGuard && pixel is not null && !pixel.IsDisposed)
        {
            float pulse = firing ? 0.70f + 0.30f * MathF.Sin(time * 9f) : 0.30f;
            float guardRadius = firing ? 54f + 5f * MathF.Sin(time * 5.5f) : 46f;
            PrimitiveRings.DrawCircle(pixel, pos, guardRadius, (firing ? LayerTints[1] : LayerTints[2]) * pulse, firing ? 3f : 1.5f);
        }

        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);

        return false;
    }

    /// <summary>虚影本体：多层近似紫加法幽灵体 + 与身体同 alpha 的眼窝/眼球/瞳孔。</summary>
    private void DrawPhantomBody(Texture2D body, Vector2 pos, Rectangle source, Vector2 origin, float flicker, float time, float drawScale)
    {
        SpriteBatch batch = Main.spriteBatch;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);

        float bodyAlpha = BodyTint * flicker;

        DrawPhantomEyeLayers(batch, pos, bodyAlpha, drawScale);

        // 三层同色系各自轻微抖动：加法叠加后会产生不断变化的混色
        for (int i = 0; i < BodyLayerWeights.Length; i++)
        {
            Vector2 layerOffset = new(
                MathF.Sin(time * (11f + i * 7f) + Order * 2.1f + i * 1.7f) * (4f + i * 1.6f),
                MathF.Cos(time * (13f + i * 5f) + Order * 1.3f + i * 2.3f) * (4f + i * 1.6f));

            Color layerColor = LayerTints[i] * (bodyAlpha * BodyLayerWeights[i]);
            batch.Draw(body, pos + layerOffset, source, layerColor, 0f, origin, drawScale, SpriteEffects.None, 0f);
        }

        batch.End();
    }

    /// <summary>眼窝 → 眼球 → 瞳孔，顺序与本体一致（本体最后画，盖出眼洞）。</summary>
    private void DrawPhantomEyeLayers(SpriteBatch batch, Vector2 pos, float bodyAlpha, float drawScale)
    {
        if (_eyeSocketTexture is null || _eyeSocketTexture.IsDisposed)
            _eyeSocketTexture = ModContent.Request<Texture2D>(EyeSocketTexturePath).Value;
        if (_eyeBallTexture is null || _eyeBallTexture.IsDisposed)
            _eyeBallTexture = ModContent.Request<Texture2D>(EyeBallTexturePath).Value;
        if (_pupilTexture is null || _pupilTexture.IsDisposed)
            _pupilTexture = ModContent.Request<Texture2D>(PupilTexturePath).Value;

        Color socketColor = LayerTints[2] * bodyAlpha;
        Color eyeColor = LayerTints[1] * bodyAlpha;
        Color pupilColor = LayerTints[0] * bodyAlpha;

        batch.Draw(_eyeSocketTexture, pos, null, socketColor, 0f,
            _eyeSocketTexture.Size() * 0.5f, drawScale, SpriteEffects.None, 0f);
        batch.Draw(_eyeBallTexture, pos, null, eyeColor, 0f,
            _eyeBallTexture.Size() * 0.5f, drawScale, SpriteEffects.None, 0f);
        batch.Draw(_pupilTexture, pos, null, pupilColor, 0f,
            _pupilTexture.Size() * 0.5f, drawScale, SpriteEffects.None, 0f);
    }
}
