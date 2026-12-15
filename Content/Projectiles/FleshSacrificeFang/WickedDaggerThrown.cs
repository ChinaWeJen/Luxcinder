using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;using Luxcinder.Content.Buffs;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Players;
using Luxcinder.Systems.Vowrose;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

/// <summary>
/// 邪恶血匕左键（2026-12-12 DxP 改版）：投掷血匕。
/// 命中敌人造成伤害并施加裂伤，然后<b>钉在敌人身上</b>（每个敌人最多 5 把）。
/// 钉住的匕首不造成持续伤害，但 5 把齐全时右键癫狂突袭命中会触发处决（见 <see cref="WickedBloodDaggerPlayer.TryPounceStrike"/>）。
/// </summary>
public sealed class WickedDaggerThrown : ModProjectile
{
    /// <summary>同一个敌人最多钉几把（满 5 把触发处决）。</summary>
    public const int MaxStuckPerNpc = 5;

    /// <summary>钉住后存活帧数（20 秒；2026-12-12 DxP 要求延长扎在敌人身上的时间）。</summary>
    private const int StuckLifetime = 1200;

    /// <summary>没命中就消失的飞行帧数。</summary>
    private const int FlyLifetime = 120;

    // 贴图里的握点（和 WickedDaggerThrust 同一套坐标）
    private const float HiltX = 16f;
    private const float HiltY = 47f;

    public override string Texture =>
        "Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/WickedBloodDagger";

    /// <summary>钉住的敌人 whoAmI（-1 = 还在飞）。</summary>
    public int StuckNpcIndex => (int)Projectile.ai[0] - 1;

    public bool IsStuck => Projectile.ai[0] > 0f;

    /// <summary>被鼠标中键召回中（ai[0] = -1）。</summary>
    public bool IsReturning => Projectile.ai[0] < 0f;

    private readonly List<Vector2> _smoothPoints = new();

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = FlyLifetime;
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void OnSpawn(IEntitySource source)
    {
        // 出生播种拖尾，否则前几帧会从世界原点甩过来
        for (int i = 0; i < Projectile.oldPos.Length; i++)
            Projectile.oldPos[i] = Projectile.position;

        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Projectile.spriteDirection = aim.X >= 0f ? 1 : -1;
        Projectile.rotation = SpriteRotation(aim.ToRotation(), Projectile.spriteDirection);
    }

    public override void AI()
    {
        if (IsReturning)
        {
            UpdateReturning();
            return;
        }

        if (IsStuck)
        {
            UpdateStuck();
            return;
        }

        if (Projectile.velocity.LengthSquared() < 0.01f)
        {
            Projectile.Kill();
            return;
        }

        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Projectile.spriteDirection = aim.X >= 0f ? 1 : -1;
        Projectile.rotation = SpriteRotation(aim.ToRotation(), Projectile.spriteDirection);

        if (Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustDirect(Projectile.Center - new Vector2(3f), 6, 6, DustID.Blood,
                -Projectile.velocity.X * 0.08f, -Projectile.velocity.Y * 0.08f, 120, default, 1f);
            dust.noGravity = true;
        }
    }

    private void UpdateStuck()
    {
        int index = StuckNpcIndex;
        NPC target = index >= 0 && index < Main.maxNPCs ? Main.npc[index] : null;

        Projectile.velocity = Vector2.Zero;
        Projectile.damage = 0;

        if (target is null || !target.active || target.life <= 0)
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center = target.Center + new Vector2(Projectile.ai[1], Projectile.ai[2]);
    }

    /// <summary>鼠标中键召回：刀尖朝玩家、直线飞回（不转圈）。</summary>
    private void UpdateReturning()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        Projectile.tileCollide = false;

        Vector2 toOwner = owner.MountedCenter - Projectile.Center;
        if (toOwner.Length() < 24f)
        {
            Projectile.Kill();
            return;
        }

        Vector2 direction = toOwner.SafeNormalize(Vector2.UnitX);
        Projectile.spriteDirection = direction.X >= 0f ? 1 : -1;
        // 刀尖始终对着玩家，回来路上不旋转
        Projectile.rotation = SpriteRotation(direction.ToRotation(), Projectile.spriteDirection);
        Projectile.velocity = direction * 22f;

        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustDirect(Projectile.Center - new Vector2(3f), 6, 6, DustID.Blood,
                0f, 0f, 120, default, 1f);
            dust.noGravity = true;
        }
    }

    /// <summary>把该玩家钉在所有敌人身上的血匕全部召回，返回召回数量。</summary>
    public static int RecallAll(int owner)
    {
        int type = ModContent.ProjectileType<WickedDaggerThrown>();
        int count = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != type || p.owner != owner)
                continue;
            if (p.ModProjectile is not WickedDaggerThrown dagger || !dagger.IsStuck)
                continue;

            // 回程划伤：恢复一半面板伤害，并清掉贴住时的命中免疫（同一敌人回程还能再划一下）
            p.ai[0] = -1f;
            p.damage = Math.Max(1, (int)(p.localAI[1] * 0.5f));
            Array.Clear(p.localNPCImmunity, 0, p.localNPCImmunity.Length);
            p.netUpdate = true;
            count++;
        }

        return count;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsReturning)
            return; // 回程只划伤，不再钉

        if (IsStuck)
            return;

        target.AddBuff(ModContent.BuffType<WickedBleed>(), 240);

        // 已经插满 5 把：这一把只结算伤害，不再钉
        if (CountStuck(target.whoAmI) >= MaxStuckPerNpc)
            return;

        Stick(target);
    }

    private void Stick(NPC target)
    {
        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);

        // 普通敌人：沿矩形碰撞箱算表面；
        // 只把「眼睛圆」当受击区的 Boss（噩梦核心等）走 IVowroseBullseyeAnchor，
        // 否则会按 206×474 的躯干矩形插到半空里。
        Vector2 anchorCenter = target.Center;
        float halfExtent;
        float spread;

        if (target.ModNPC is IVowroseBullseyeAnchor anchor && anchor.BullseyeAnchorRadius > 6f)
        {
            anchorCenter = anchor.BullseyeAnchorCenter;
            halfExtent = anchor.BullseyeAnchorRadius;
            spread = anchor.BullseyeAnchorRadius;
        }
        else
        {
            halfExtent = MathF.Abs(aim.X) * target.width * 0.5f + MathF.Abs(aim.Y) * target.height * 0.5f;
            spread = target.height;
        }

        // 刀柄停在命中表面、刃身扎进去，再沿垂直方向随机散开
        Vector2 perp = aim.RotatedBy(MathHelper.PiOver2);
        Vector2 surfaceCenter = anchorCenter - aim * (halfExtent + 2f);
        Vector2 offset = surfaceCenter - target.Center
            + perp * Main.rand.NextFloat(-0.45f, 0.45f) * spread;

        Projectile.ai[0] = target.whoAmI + 1f;
        Projectile.ai[1] = offset.X;
        Projectile.ai[2] = offset.Y;
        Projectile.Center = target.Center + offset;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        // 记下原始伤害，中键召回时用它算回程划伤
        Projectile.localAI[1] = Projectile.damage;
        Projectile.damage = 0;
        Projectile.timeLeft = StuckLifetime;
        Projectile.netUpdate = true;

        SoundEngine.PlaySound(SoundID.NPCHit13 with { Volume = 0.35f, Pitch = 0.2f }, Projectile.Center);

        for (int i = 0; i < 6; i++)
        {
            Dust dust = Dust.NewDustDirect(Projectile.Center - new Vector2(4f), 8, 8, DustID.Blood,
                Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f), 120, default, 1.1f);
            dust.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Item[ModContent.ItemType<WickedBloodDagger>()].Value;
        if (texture is null || texture.IsDisposed)
            return false;

        bool flip = Projectile.spriteDirection < 0;
        SpriteEffects effects = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 origin = flip ? new Vector2(texture.Width - HiltX, HiltY) : new Vector2(HiltX, HiltY);

        // 血色拖尾：用匕首自己的贴图叠残影（飞行 / 召回时都有；钉住后不动就不画）
        if (!IsStuck && Projectile.oldPos[1] != Vector2.Zero)
        {
            // Prefer the ribbon trail (BloodSlashTrail); the sprite trail stays as a fallback.
            if (!DrawRibbonTrail())
                DrawSpriteTrail(texture, effects, origin);
        }

        Vector2 drawPos = Projectile.Center - Main.screenPosition;
        Color body = Color.Lerp(lightColor, Color.White, 0.25f) * Projectile.Opacity;

        Main.EntitySpriteDraw(texture, drawPos, null,
            new Color(220, 35, 45) * (0.30f * Projectile.Opacity),
            Projectile.rotation, origin, 0.55f * 1.12f, effects, 0);
        Main.EntitySpriteDraw(texture, drawPos, null, body,
            Projectile.rotation, origin, 0.55f, effects, 0);

        return false;
    }

    /// <summary>
    /// Ribbon trail drawn with BloodSlashTrail through LuxPrimitiveTrail: width tapers from
    /// 1.6px at the tail to 8.5px near the blade, brightness stays on the head, so the
    /// additive pass does not clip the whole streak into one white line.
    /// </summary>
    private bool DrawRibbonTrail()
    {
        Effect effect = LuxShader.BloodSlashTrail ?? LuxShader.RingTrail;
        if (effect is null || effect.IsDisposed)
            return false;

        Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
        if (noise is null || noise.IsDisposed)
            return false;

        float age = FlyLifetime - Projectile.timeLeft;
        float appear = Utils.GetLerpValue(0f, 7f, age, true);
        float fade = Projectile.Opacity * appear;
        if (fade <= 0.02f)
            return true;

        Vector2 halfSize = Projectile.Size * 0.5f;
        List<Vector2> points = new(Projectile.oldPos.Length + 1);

        for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
        {
            Vector2 old = Projectile.oldPos[i];
            if (old == Vector2.Zero)
                continue;

            points.Add(old + halfSize);
        }

        points.Add(Projectile.Center);
        if (points.Count < 3)
            return true;

        TrailSmoothing.Resample(points, _smoothPoints, 40, 2f);
        if (_smoothPoints.Count <= 2)
            return true;

        var trail = new LuxPrimitiveTrail(
            completion =>
            {
                float width = MathHelper.Lerp(1.6f, 8.5f, completion);
                return width * (1f - MathHelper.SmoothStep(0.92f, 1f, completion) * 0.45f);
            },
            completion =>
            {
                Color color = Color.Lerp(new Color(82, 0, 8), new Color(238, 52, 44), completion);
                color.A = (byte)(255f * fade * MathF.Pow(completion, 1.25f));
                return color;
            },
            effect, 40, false);

        SpriteBatch spriteBatch = Main.spriteBatch;
        spriteBatch.End();
        trail.Draw(_smoothPoints, -Main.screenPosition, noise,
            (float)Main.GlobalTimeWrappedHourly + Projectile.whoAmI * 0.37f);
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend,
            Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer,
            null, Main.GameViewMatrix.TransformationMatrix);

        return true;
    }
    /// <summary>
    /// Sprite afterimage trail: stacks translucent dagger copies along oldPos (fallback).
    /// </summary>
    private void DrawSpriteTrail(Texture2D texture, SpriteEffects effects, Vector2 origin)
    {
        const float baseScale = 0.55f;
        Color tint = new Color(200, 40, 45);

        int count = Projectile.oldPos.Length;
        for (int i = 1; i < count; i++)
        {
            Vector2 oldPos = Projectile.oldPos[i];
            if (oldPos == Vector2.Zero)
                continue;

            float progress = i / (float)(count - 1);
            float alpha = (1f - progress) * 0.45f * Projectile.Opacity;
            if (alpha <= 0.01f)
                continue;

            Vector2 position = oldPos + Projectile.Size * 0.5f - Main.screenPosition;
            float scale = baseScale * MathHelper.Lerp(1f, 0.7f, progress);
            Main.EntitySpriteDraw(texture, position, null, tint * alpha,
                Projectile.oldRot[i], origin, scale, effects, 0);
        }
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 6; i++)
        {
            Dust dust = Dust.NewDustDirect(Projectile.Center - new Vector2(4f), 8, 8, DustID.Blood,
                Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f), 120, default, 1f);
            dust.noGravity = true;
        }
    }

    /// <summary>敌人身上当前钉着的血匕数量。</summary>
    public static int CountStuck(int npcIndex)
    {
        int type = ModContent.ProjectileType<WickedDaggerThrown>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == type && p.ModProjectile is WickedDaggerThrown dagger
                && dagger.IsStuck && dagger.StuckNpcIndex == npcIndex)
                count++;
        }

        return count;
    }

    /// <summary>处决时把钉在该敌人身上的血匕全部回收（销毁）。</summary>
    public static int ConsumeStuck(int npcIndex)
    {
        int type = ModContent.ProjectileType<WickedDaggerThrown>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == type && p.ModProjectile is WickedDaggerThrown dagger
                && dagger.IsStuck && dagger.StuckNpcIndex == npcIndex)
            {
                p.Kill();
                count++;
            }
        }

        return count;
    }

    /// <summary>贴图刀身在 45°，和 WickedDaggerThrust 同一套补偿。</summary>
    private static float SpriteRotation(float aimAngle, int direction) =>
        aimAngle + (direction >= 0 ? MathHelper.PiOver4 : MathHelper.Pi - MathHelper.PiOver4);
}
