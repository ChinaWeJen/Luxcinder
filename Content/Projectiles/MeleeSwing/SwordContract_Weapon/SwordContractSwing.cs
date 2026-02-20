using System;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.MeleeSwing.SwordContract_Weapon
{
    //弹幕用法：改Shoot和下面需要改的参数，以及可以自己加拖尾

    #region 前置Shoot,用于使其指向鼠标
    //public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
    //        int type, int damage, float knockback)
    //{
    //    if (Main.myPlayer != player.whoAmI)
    //        return false;

    //    for (int i = 0; i < Main.maxProjectiles; i++)
    //    {
    //        Projectile p = Main.projectile[i];
    //        if (p.active && p.owner == player.whoAmI && p.type == type)
    //            p.Kill();
    //    }

    //    Vector2 aim = Main.MouseWorld - player.MountedCenter;
    //    if (aim.LengthSquared() < 0.001f)
    //        aim = new Vector2(player.direction, 0f);

    //    float baseRot = aim.ToRotation();
    //    float lockedDir = player.direction;
    //    if (Math.Abs(aim.X) > 0.1f)
    //        lockedDir = aim.X >= 0f ? 1f : -1f;

    //    player.ChangeDir(lockedDir > 0f ? 1 : -1);
    //    int durationFrames = Math.Max(1, player.itemAnimationMax);
    //    Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback, player.whoAmI, baseRot, lockedDir * durationFrames);
    //    return false;
    //}
    #endregion 前置Shoot,用于使其指向鼠标 
    //要使用的基础Shoot

    //弹幕里的示例拖尾有四个部分
    public class SwordContractSwing : ModProjectile
    {
        //挥砍弹幕，（应该）只需要调整以下七个参数，要调整粗细需要先调整scale再调整这七个参数
        //椭圆弧挥砍：玩家中心与鼠标连线为轴，长轴在轴上，从起始边缘挥砍到结束边缘，对同一敌人造成一次伤害
        private const float SemiMajorAxis = 96f; // 左右长轴半径
        private const float SemiMinorAxis = 48f; // 上下短轴半径
        private const float StartAngleDeg = 255f; // 起始边缘（270-x)°：从右开始逆时针旋转计 注：长宽比大于1时，x在游戏中会偏大，小于1时会偏小
        private const float EndAngleDeg = 105f;    // 结束边缘（90+x）°

        private const int MaxBladeSegments = 25; // 用贴图排成一列（最大段数）建议半长轴长度/贴图边长
        private const float SegmentSpacing = 4f; // 两个贴图间间隔，用贴图宽度
        private const float BladeHitWidth = 4f; // 碰撞宽度

        #region 拖尾参数
        private const int TrailCacheLength = 12; //记录帧数
        private const int TrailSubdivisions = 8; // 每两帧之间插值次数（越大越顺滑，但更耗性能）
        private const float TrailAlongFadeStart = 0.35f; // 沿刀身(0=玩家端,1=刀尖端)的透明起点，该点之前完全透明
        private const float TrailAlongFadeExponent = 1.75f; // 越大越“更靠近刀尖才变深”，越小越“线性”
        private readonly Vector2[] _trailAnchors = new Vector2[TrailCacheLength];
        private readonly Vector2[] _trailTips = new Vector2[TrailCacheLength];
        private int _trailHead = -1;
        private Color baseTrailColor = Color.Black;
        #endregion 拖尾参数

        public override string Texture => "Luxcinder/Content/Projectiles/MeleeSwing/SwordContract_Weapon/SwordContractSwing";

        public override void SetDefaults()
        {
            Projectile.width = 4;
            Projectile.height = 4;
            Projectile.aiStyle = -1;

            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.ownerHitCheck = true;
            Projectile.DamageType = DamageClass.Melee;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 9999; // 使整段挥砍期内同一NPC只受击一次

            Projectile.timeLeft = 3600;
        }

        #region 拖尾记录
        private void PushTrailFrame(Vector2 anchor, Vector2 tip)
        {
            if (_trailHead < 0)
            {
                for (int i = 0; i < TrailCacheLength; i++)
                {
                    _trailAnchors[i] = anchor;
                    _trailTips[i] = tip;
                }
                _trailHead = 0;
                return;
            }

            _trailHead = (_trailHead + 1) % TrailCacheLength;
            _trailAnchors[_trailHead] = anchor;
            _trailTips[_trailHead] = tip;
        }
        #endregion 拖尾记录
        public override void AI()
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
            {
                Projectile.Kill();
                return;
            }

            int duration = (int)MathF.Abs(Projectile.ai[1]);
            if (duration <= 0)
                duration = 24;

            float lockedDir = Projectile.ai[1] >= 0f ? 1f : -1f;

            if (Projectile.localAI[1] == 0f)
            {
                Projectile.localAI[1] = 1f;
                Projectile.localNPCHitCooldown = duration + 2;
            }

            player.heldProj = Projectile.whoAmI;

            Vector2 anchor = player.MountedCenter;
            player.ChangeDir(lockedDir > 0f ? 1 : -1);

            float age = Projectile.localAI[0]++;
            if (age >= duration)
            {
                Projectile.Kill();
                return;
            }

            float baseRot = Projectile.ai[0];
            float start = MathHelper.ToRadians(StartAngleDeg);
            float end = MathHelper.ToRadians(EndAngleDeg) + MathHelper.TwoPi; // 加一圈：从上走到下，走“前侧”半圈
            if ((float)Math.Cos(baseRot) >= 0f)
            {
                start = MathHelper.ToRadians(StartAngleDeg);
                end = MathHelper.ToRadians(EndAngleDeg) + MathHelper.TwoPi;
            }
            else // 从上往下斩击
            {
                end = MathHelper.ToRadians(StartAngleDeg);
                start = MathHelper.ToRadians(EndAngleDeg) + MathHelper.TwoPi;
            }

            float denom = Math.Max(1f, duration - 1f);
            float t = age / denom;
            float theta = MathHelper.Lerp(start, end, t);

            Vector2 offsetLocal = new Vector2(
                SemiMajorAxis * MathF.Cos(theta),
                SemiMinorAxis * MathF.Sin(theta)
            );
            Vector2 offset = offsetLocal.RotatedBy(baseRot);

            Vector2 tip = anchor + offset;
            Vector2 bladeDir = tip - anchor;
            if (bladeDir.LengthSquared() < 0.001f)
                bladeDir = new Vector2(player.direction, 0f);

            Projectile.Center = tip;
            Projectile.rotation = bladeDir.ToRotation();
            Projectile.velocity = Vector2.Zero;

            #region 拖尾记录函数
            PushTrailFrame(anchor, Projectile.Center);
            #endregion 拖尾记录函数
        }

        //OnHitNPC传递
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            var player = Main.player[Projectile.owner];
            if (player.HeldItem?.ModItem is SwordContract item)
                item.OnHitNPC(player, target, hit, damageDone);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = ModContent.Request<Texture2D>(Texture).Value;
            Texture2D tailTex = ModContent.Request<Texture2D>("Luxcinder/Content/Projectiles/BasicMeleeSwing/Base").Value;
            Vector2 origin = tex.Size() / 2f;

            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
                return false;

            Vector2 anchor = player.MountedCenter;
            Vector2 axis = Projectile.rotation.ToRotationVector2();
            float bladeLength = Vector2.Distance(anchor, Projectile.Center);

            #region 拖尾绘制
            if (_trailHead >= 0)
            {
                int totalTrailSteps = Math.Max(1, (TrailCacheLength - 1) * (TrailSubdivisions + 1));
                int stepIndex = 0;

                for (int j = TrailCacheLength - 1; j > 0; j--)
                {
                    int idxOld = (_trailHead - j + TrailCacheLength) % TrailCacheLength;
                    int idxNew = (_trailHead - (j - 1) + TrailCacheLength) % TrailCacheLength;

                    Vector2 anchor0 = _trailAnchors[idxOld];
                    Vector2 tip0 = _trailTips[idxOld];

                    Vector2 anchor1 = _trailAnchors[idxNew];
                    Vector2 tip1 = _trailTips[idxNew];

                    for (int s = 0; s <= TrailSubdivisions; s++)
                    {
                        float t = (s + 1f) / (TrailSubdivisions + 1f);
                        Vector2 trailAnchor = Vector2.Lerp(anchor0, anchor1, t);
                        Vector2 trailTip = Vector2.Lerp(tip0, tip1, t);

                        float progress = (++stepIndex) / (float)totalTrailSteps;
                        float alpha = MathHelper.Clamp(progress, 0f, 1f);
                        alpha *= alpha;
                        float timeAlpha = 0.55f * alpha;

                        Vector2 bladeVec = trailTip - trailAnchor;
                        float trailBladeLength = bladeVec.Length();
                        if (trailBladeLength < 0.001f)
                            continue;

                        Vector2 trailAxis = bladeVec / trailBladeLength;
                        float trailRot = trailAxis.ToRotation();
                        int trailSegments = (int)MathF.Ceiling(trailBladeLength / SegmentSpacing) + 1;
                        if (trailSegments < 1)
                            trailSegments = 1;
                        if (trailSegments > MaxBladeSegments)
                            trailSegments = MaxBladeSegments;

                        float trailScale = 1.05f + 0.10f * alpha;
                        float invTrailLen = 1f / trailBladeLength;

                        float maxAlong = (trailSegments - 1) * SegmentSpacing;
                        bool needsTipStamp = maxAlong < trailBladeLength - 0.01f;

                        for (int i = 0; i < trailSegments; i++)
                        {
                            float along = i * SegmentSpacing;
                            if (along > trailBladeLength)
                                break;

                            float alongT = along * invTrailLen;
                            float alongAlpha;
                            if (alongT <= TrailAlongFadeStart)
                            {
                                alongAlpha = 0f;
                            }
                            else
                            {
                                alongAlpha = (alongT - TrailAlongFadeStart) / MathF.Max(0.0001f, 1f - TrailAlongFadeStart);
                                alongAlpha = MathF.Pow(MathHelper.Clamp(alongAlpha, 0f, 1f), TrailAlongFadeExponent);
                            }

                            float segmentAlpha = timeAlpha * alongAlpha;
                            if (segmentAlpha <= 0.001f)
                                continue;

                            Vector2 worldPos = trailAnchor + trailAxis * along;
                            Vector2 drawPos = worldPos - Main.screenPosition;
                            Main.EntitySpriteDraw(tailTex, drawPos, null, baseTrailColor * segmentAlpha, trailRot, origin, trailScale, SpriteEffects.None, 0);
                        }

                        if (needsTipStamp)
                        {
                            float alongT = 1f;
                            float alongAlpha = alongT <= TrailAlongFadeStart
                                ? 0f
                                : MathF.Pow(MathHelper.Clamp((alongT - TrailAlongFadeStart) / MathF.Max(0.0001f, 1f - TrailAlongFadeStart), 0f, 1f), TrailAlongFadeExponent);

                            float segmentAlpha = timeAlpha * alongAlpha;
                            if (segmentAlpha > 0.001f)
                            {
                                Vector2 drawPos = trailTip - Main.screenPosition;
                                Main.EntitySpriteDraw(tailTex, drawPos, null, baseTrailColor * segmentAlpha, trailRot, origin, trailScale, SpriteEffects.None, 0);
                            }
                        }
                    }
                }
            }
            #endregion 拖尾绘制

            int segments = (int)MathF.Ceiling(bladeLength / SegmentSpacing) + 1;
            if (segments < 1)
                segments = 1;
            if (segments > MaxBladeSegments)
                segments = MaxBladeSegments;

            float maxAlongNow = (segments - 1) * SegmentSpacing;
            bool needsTipStampNow = maxAlongNow < bladeLength - 0.01f;

            for (int i = 0; i < segments; i++)
            {
                float along = i * SegmentSpacing;
                if (along > bladeLength)
                    break;

                Vector2 worldPos = anchor + axis * along;
                Vector2 drawPos = worldPos - Main.screenPosition;

                Main.EntitySpriteDraw(tex, drawPos, null, lightColor, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            }

            if (needsTipStampNow)
            {
                Vector2 drawPos = Projectile.Center - Main.screenPosition;
                Main.EntitySpriteDraw(tex, drawPos, null, lightColor, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            }

            return false;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
                return false;

            Vector2 start = player.MountedCenter;
            Vector2 end = Projectile.Center;

            float collisionPoint = 0f;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                start,
                end,
                BladeHitWidth,
                ref collisionPoint
            );
        }
    }
}
