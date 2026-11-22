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

    private const int BossFrameCount = 10;
    private const float OrbitRadiusPx = 186f;
    private const float OrbitRadiusPulsePx = 20f;
    private const float OrbitAngularSpeed = 0.55f;
    private const float ScatterRadiusBonusPx = 138f;
    private const float FollowLerp = 0.085f;
    private const float RelayFollowLerp = 0.16f;
    private const float BodyScale = 0.34f;
    private const float BodyTint = 0.42f;

    private static readonly Color GhostTint = new(96, 52, 168);
    private static readonly Color RimTint = new(202, 158, 255);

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
        NPC.damage = 0;
        NPC.defDamage = 0;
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
        NPC.damage = 0;
        NPC.dontTakeDamage = !IsHitWindowOpen;
        NPC.chaseable = IsHitWindowOpen;

        float time = Main.GlobalTimeWrappedHourly;

        // ai[3] < 0 = 接力激光守角哨兵：目标改为场地四角，不再绕本体转
        if (ScatterTicksLeft < 0f)
        {
            Vector2 corner = NightmaresNucleus.GetRelayGuardCorner(boss, Order);
            NPC.Center = Vector2.Lerp(NPC.Center, corner, RelayFollowLerp);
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
            + new Vector2(0f, MathF.Sin(time * 2.1f + Order * 1.7f) * 24f);

        NPC.Center = Vector2.Lerp(NPC.Center, target, FollowLerp);
        NPC.velocity = Vector2.Zero;

        float pulse = 0.55f + 0.25f * MathF.Sin(time * 2.6f + Order * 2.1f);
        Lighting.AddLight(NPC.Center, 0.28f * pulse, 0.1f * pulse, 0.42f * pulse);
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

    public override bool? CanBeHitByProjectile(Projectile projectile) => IsHitWindowOpen;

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

        int transfer = Math.Max(1, (int)MathF.Round(damage * 0.3f));
        boss.life = Math.Max(0, boss.life - transfer);
        boss.netUpdate = true;
        if (boss.life <= 0)
            boss.checkDead();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!TryGetBoss(out _))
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
        Vector2 jitter = new(
            MathF.Sin(time * 7.3f + Order) * 2.6f,
            MathF.Cos(time * 5.1f + Order * 1.3f) * 2.6f);

        Vector2 pos = NPC.Center - screenPos + jitter;

        // 接力守角：当前开火的那一只要亮一圈，其余保持暗环（提示"下一个是谁"）
        bool relayGuard = ScatterTicksLeft < 0f;
        bool firing = relayGuard
            && TryGetNucleus(out _, out NightmaresNucleus nucleus)
            && nucleus.RelayFiringOrder == Order;

        SpriteBatch batch = Main.spriteBatch;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        batch.End();

        // 1) 影子团底晕（先画，垫在本体后面）
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        if (bloom is not null && !bloom.IsDisposed)
        {
            float haloScale = (BodyScale * body.Width * 0.95f) / bloom.Width;
            batch.Draw(bloom, pos, null, GhostTint * (0.22f * flicker), 0f, bloom.Size() * 0.5f,
                haloScale, SpriteEffects.None, 0f);
        }
        batch.End();

        // 2) 本体：纯色加法幽灵体
        DrawPhantomBody(body, pos, source, origin, flicker);

        // 3) 接力守角：开火者亮环，其余暗环
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        if (relayGuard && pixel is not null && !pixel.IsDisposed)
        {
            float pulse = firing ? 0.70f + 0.30f * MathF.Sin(time * 9f) : 0.30f;
            float guardRadius = firing ? 54f + 5f * MathF.Sin(time * 5.5f) : 46f;
            PrimitiveRings.DrawCircle(pixel, pos, guardRadius, (firing ? RimTint : GhostTint) * pulse, firing ? 3f : 1.5f);
        }

        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        return false;
    }

    /// <summary>虚影本体：纯色加法幽灵体（不吃 shader，保持轻量）。</summary>
    private void DrawPhantomBody(Texture2D body, Vector2 pos, Rectangle source, Vector2 origin, float flicker)
    {
        SpriteBatch batch = Main.spriteBatch;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        batch.Draw(body, pos, source, GhostTint * (BodyTint * flicker), 0f, origin, BodyScale, SpriteEffects.None, 0f);
        batch.End();
    }
}
