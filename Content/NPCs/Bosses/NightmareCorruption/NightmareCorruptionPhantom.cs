using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    public class NightmareCorruptionPhantom : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmareCorruption/NightmareOfCorruption";

        // 关联的主 NPC
        private NPC OriginNPC => Main.npc[(int)NPC.ai[0]];
        // 计时器（从主 NPC 同步）
        private int Timer => (int)OriginNPC.ai[3];
        // 幻影的序号
        private int Order => (OriginNPC.whoAmI + (int)NPC.ai[1]) % 4;

        // 当前第二阶段的状态（从主 NPC 同步）
        private NightmareOfCorruption.Phase2Action Phase2Action => (NightmareOfCorruption.Phase2Action)OriginNPC.ai[1];

        // 移动物理参数
        private const float DefaultMaxSpeed = 28.0f;
        private const float DefaultMaxAcceleration = 5.0f;
        private const float DefaultResistanceFactor = 2.0f;

        // 追随模式参数
        private const float FollowMaxSpeed = 14.0f;
        private const float FollowOriginAccelPower = 0.6f;
        private const float TeleportDistanceThreshold = 3400f;

        // 射击参数
        private const float SpitBulletSpeed = 18.0f;
        private const float EncircleBulletSpeed = 12.0f;

        // 透明度常量
        public const int BaseAlpha = 188;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = NightmareOfCorruption.FrameCount;
        }

        public override void FindFrame(int frameHeight)
        {
            ++NPC.frameCounter;
            if (NPC.frameCounter >= 10)
            {
                NPC.frameCounter = 0;
                NPC.frame.Y = (NPC.frame.Y + frameHeight) % (frameHeight * 4);
            }
        }

        public override void SetDefaults()
        {
            NPC.width = NightmareOfCorruption.Width;
            NPC.height = NightmareOfCorruption.Height;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.dontTakeDamage = true;
            NPC.alpha = BaseAlpha;
            NPC.value = 0f;
            NPC.damage = 0;
            NPC.lifeMax = 1;
            NPC.aiStyle = -1;
            NPC.boss = true;
        }

        private enum ConvergeSide
        {
            Left, Right,
        };

        private ConvergeSide _convergeSide;

        public override void AI()
        {
            if (!OriginNPC.active)
            {
                NPC.active = false;
                return;
            }
            // 距离过远则瞬移回本体身边
            else if ((OriginNPC.Center - NPC.Center).Length() > TeleportDistanceThreshold)
            {
                NPC.Center = OriginNPC.Center + Main.rand.NextVector2Circular(100.0f, 100.0f);
            }

            var target = NPCUtils.GetTargetPlayer(OriginNPC.target);
            if (target == null)
            {
                return;
            }

            switch (Phase2Action)
            {
                case NightmareOfCorruption.Phase2Action.Slamming:
                    // 确定汇聚方向
                    if (Timer == 1)
                    {
                        if (target.velocity.X > 0)
                        {
                            _convergeSide = ConvergeSide.Right;
                        }
                        else if (target.velocity.X < 0)
                        {
                            _convergeSide = ConvergeSide.Left;
                        }
                        else
                        {
                            _convergeSide = target.direction == 1 ? ConvergeSide.Right : ConvergeSide.Left;
                        }
                    }
                    // 移动到汇聚点
                    else if (Timer < 30)
                    {
                        var dest = target.Center;
                        dest.X += _convergeSide == ConvergeSide.Left ? -400 : 400;
                        var offset = 140.0f * new Vector2((float)Math.Cos(Order * MathHelper.PiOver2), (float)Math.Sin(Order * MathHelper.PiOver2));
                        dest += offset;
                        GetToPosition(dest);
                    }
                    // 射击
                    else if (Timer == 30)
                    {
                        for (int i = 0; i < 3; ++i)
                        {
                            var toTarget = target.Center - NPC.Center;
                            var spit = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center, ModContent.NPCType<NightmareSpit>());
                            spit.velocity = toTarget.SafeNormalize(Vector2.UnitX).RotateRandom(0.04f) * SpitBulletSpeed;
                            NPCUtils.ForceSyncNPC(spit.whoAmI);
                        }
                    }
                    // 射击后跟随
                    else
                    {
                        FollowOrigin();
                    }
                    break;

                case NightmareOfCorruption.Phase2Action.Encircling:
                    // 射击
                    if (Timer == 89)
                    {
                        var direction = (target.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                        var spit = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center, ModContent.NPCType<NightmareSpit>());
                        spit.velocity = direction * EncircleBulletSpeed;
                        NPCUtils.ForceSyncNPC(spit.whoAmI);
                        NPCUtils.PlaySound(this, NightmareOfCorruption.ShootSound);
                    }
                    // 环绕跟随
                    else
                    {
                        var dest = target.Center;
                        var offset = new Vector2(600, 300);
                        var factor = new[]
                        {
                            (1, -1),
                            (-1, -1),
                            (-1, 1),
                            (1, 1)
                        };

                        offset.X *= factor[Order].Item1;
                        offset.Y *= factor[Order].Item2;
                        dest += offset;

                        GetToPosition(dest, 46.0f);

                        // 生成特效 Projectile
                        if (Timer == 49)
                        {
                            var g = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center,
                                Vector2.Zero, ModContent.ProjectileType<NightmareCorruptionPhantomGhost>(), 0, 0, 0, NPC.whoAmI);
                            g.netUpdate = true;
                        }
                    }
                    break;

                case NightmareOfCorruption.Phase2Action.Sniping:
                    {
                        if (Timer == 89 || Timer == 69)
                        {
                            var direction = (target.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                            var spit = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center, ModContent.NPCType<NightmareSpit>());
                            spit.velocity = direction * 13.0f; // 直接使用数值，避免引用 NightmareOfCorruption 的私有常量，或者应该在那边public
                            NPCUtils.ForceSyncNPC(spit.whoAmI);
                        }
                        else
                        {
                            var dest = OriginNPC.Center;
                            var offset = new Vector2(200, 200);
                            var factor = new[]
                            {
                                (1, -1),
                                (-1, -1),
                                (-1, 1),
                                (1, 1)
                            };
                            offset.X *= factor[Order].Item1;
                            offset.Y *= factor[Order].Item2;
                            dest += offset;
                            GetToPosition(dest, 36.0f);
                        }
                        break;
                    }

                case NightmareOfCorruption.Phase2Action.Marching:
                    {
                        var dest = OriginNPC.Center;
                        var offset = new Vector2(200, 200);
                        dest += offset * Vector2.UnitX.RotatedBy(Order * MathHelper.PiOver2 + Math.Pow(Timer / 15.0f, 2.0f));
                        GetToPosition(dest, 36.0f);
                        break;
                    }
                default:
                    {
                        FollowOrigin();
                        break;
                    }
            }
        }

        private void FollowOrigin()
        {
            var toDest = OriginNPC.Center - NPC.Center;
            var direction = toDest.SafeNormalize(Vector2.Zero);
            var dist = toDest.Length();
            var accToOrigin = direction * Math.Min(3.5f, (float)Math.Pow(dist, FollowOriginAccelPower));

            NPC.velocity += accToOrigin;
            NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * Math.Min(NPC.velocity.Length(), FollowMaxSpeed);
        }

        /// <summary>
        /// 平滑移动到目标位置
        /// </summary>
        /// <param name="targetPos">目标位置</param>
        /// <param name="maxSpeed">最大速度</param>
        /// <param name="maxAcceleration">最大加速度</param>
        /// <param name="resFactor">阻力因子</param>
        private void GetToPosition(Vector2 targetPos, float maxSpeed = DefaultMaxSpeed, float maxAcceleration = DefaultMaxAcceleration, float resFactor = DefaultResistanceFactor)
        {
            var toDest = targetPos - NPC.Center;
            var dist = toDest.Length();

            var direction = toDest.SafeNormalize(Vector2.Zero);
            float accLen = maxAcceleration;

            // 当接近目标时减小加速度 (实现类似弹簧的阻尼效果)
            float dampening = Math.Min(Math.Max(dist - maxAcceleration * maxAcceleration, 0.0f) / maxAcceleration * maxAcceleration, maxAcceleration);

            var accToDest = direction * accLen;

            // 计算基于速度的阻力，防止过冲
            var resFromVel = -NPC.velocity.SafeNormalize(Vector2.Zero) *
                (float)Math.Min(Math.Pow(NPC.velocity.Length() / maxSpeed, resFactor) * dampening, NPC.velocity.Length());

            var acc = accToDest + resFromVel;
            NPC.velocity += acc;
            NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * Math.Min(NPC.velocity.Length(), maxSpeed);
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.NonPremultiplied,
                SamplerState.AnisotropicClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.GameViewMatrix.TransformationMatrix);

            float brightness = 1.0f;
            if (Phase2Action == NightmareOfCorruption.Phase2Action.Encircling)
            {
                var dist = Math.Abs(Timer - 89) / 12.0f;
                brightness = (float)Math.Exp(-dist) + 1;
            }

            Luxcinder.BrightnessShader.Parameters["uBrightness"].SetValue(brightness);
            Luxcinder.BrightnessShader.Parameters["uOpacity"].SetValue(NPC.Opacity * brightness);
            Luxcinder.BrightnessShader.CurrentTechnique.Passes["BrightnessPass"].Apply();

            var texture = ModContent.Request<Texture2D>(Texture).Value;

            spriteBatch.Draw(texture, NPC.position - screenPos, NPC.frame, drawColor);

            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.AnisotropicClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.GameViewMatrix.TransformationMatrix);
            return false;
        }
    }
}
