using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCore
{
    public class NightmarePhantom : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmareCore/NightmareCore";

        // 关联的主 NPC
        private NPC _OriginNPC => Main.npc[(int)NPC.ai[0]];
        // 计时器（从主 NPC 同步）
        private int _Timer => (int)_OriginNPC.ai[3];
        // 幻影的序号
        private int _Order => (_OriginNPC.whoAmI + (int)NPC.ai[1]) % 4;

        private int _OwnTimer
        {
            get => (int)NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        // 当前第二阶段的状态（从主 NPC 同步）
        private NightmareCore.Phase2Action Phase2Action => (NightmareCore.Phase2Action)_OriginNPC.ai[1];

        // 移动物理参数
        private const float DefaultMaxSpeed = 28.0f;
        private const float DefaultMaxAcceleration = 5.0f;
        private const float DefaultResistanceFactor = 2.0f;

        // 追随模式参数
        private const float FollowMaxSpeed = 14.0f;
        private const float FollowOriginAccelPower = 0.6f;
        private const float TeleportDistanceThreshold = 3400f;

        // 射击参数
        private const float SpitBulletSpeed = 10.0f;
        private const float ChasingBulletSpeed = 18.0f;
        private const float EncircleBulletSpeed = 12.0f;

        // 透明度常量
        public const int BaseAlpha = 188;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = NightmareCore.FrameCount;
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
            NPC.width = NightmareCore.Width;
            NPC.height = NightmareCore.Height;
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

        private bool isChasing;

        public override void AI()
        {
            if (!_OriginNPC.active)
            {
                NPC.active = false;
                return;
            }
            // 距离过远则瞬移回本体身边
            else if ((_OriginNPC.Center - NPC.Center).Length() > TeleportDistanceThreshold)
            {
                NPC.Center = _OriginNPC.Center + Main.rand.NextVector2Circular(100.0f, 100.0f);
            }

            var target = NPCUtils.GetTargetPlayer(_OriginNPC.target);
            if (target == null)
            {
                return;
            }

            switch (Phase2Action)
            {
                case NightmareCore.Phase2Action.Chasing:
                case NightmareCore.Phase2Action.AdjustingSlam:
                case NightmareCore.Phase2Action.BeforeSlam:
                case NightmareCore.Phase2Action.Slamming:
                    // 确定汇聚方向
                    if ((
                        Phase2Action == NightmareCore.Phase2Action.AdjustingSlam && _Timer < 15) ||
                        (Phase2Action == NightmareCore.Phase2Action.Chasing && _Timer < 30))
                    {
                        isChasing = Phase2Action == NightmareCore.Phase2Action.Chasing;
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
                        _OwnTimer = 0;
                    }
                    else
                    {
                        ++_OwnTimer;
                        if (_OwnTimer < 60)
                        {
                            var dest = target.Center;
                            dest.X += _convergeSide == ConvergeSide.Left ? -500 : 500;
                            var offset = 100.0f * new Vector2((float)Math.Cos(_Order * MathHelper.PiOver2), (float)Math.Sin(_Order * MathHelper.PiOver2));
                            dest += offset;
                            GetToPosition(dest, 50.0f, 8.0f, 4.0f);
                        }
                        else if (_OwnTimer == 60)
                        {
                            for (int i = 0; i < 3; ++i)
                            {
                                var toTarget = target.Center - NPC.Center;
                                var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, toTarget.SafeNormalize(Vector2.UnitX).RotateRandom(0.04f) * (isChasing ? ChasingBulletSpeed : SpitBulletSpeed), ModContent.ProjectileType<NightmareSpit>(), NightmareCore.SpitDamage, 0.5f);
                                projtl.netUpdate = true;
                            }
                        }
                        // 射击后跟随
                        else
                        {
                            FollowOrigin();
                        }
                    }

                    break;
                case NightmareCore.Phase2Action.Encircling:
                    var orderToPosition = new[]
                    {
                        (1, -1),
                        (-1, -1),
                        (-1, 1),
                        (1, 1)
                    };
                    // 射击
                    if (_Timer == 89)
                    {
                        var direction = (target.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                        var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, direction * EncircleBulletSpeed, ModContent.ProjectileType<NightmareSpit>(), NightmareCore.SpitDamage, 0.5f);
                        projtl.netUpdate = true;

                        // 大师模式额外技能：囚笼
                        if (Main.masterMode)
                        {
                            var positionInteger = orderToPosition[_Order];
                            var position = (new Vector2((float)positionInteger.Item1, (float)positionInteger.Item2))
                                .SafeNormalize(Vector2.Zero);
                            Vector2[] directions =
                            {
                                -position.RotatedBy(0.69),
                                -position.RotatedBy(-0.69)
                            };
                            foreach (var dir in directions)
                            {
                                var projt = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, dir * EncircleBulletSpeed, ModContent.ProjectileType<NightmareSpit>(), NightmareCore.SpitDamage, 0.5f);
                                projt.netUpdate = true;
                            }
                        }

                        NPCUtils.PlaySound(this, NightmareCore.ShootSound);
                    }
                    // 环绕跟随
                    else
                    {
                        var dest = target.Center;
                        var offset = new Vector2(600, 300);

                        offset.X *= orderToPosition[_Order].Item1;
                        offset.Y *= orderToPosition[_Order].Item2;
                        dest += offset;

                        GetToPosition(dest, 46.0f);

                        // 生成特效 Projectile
                        if (_Timer == 49)
                        {
                            var g = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center,
                                Vector2.Zero, ModContent.ProjectileType<NightmarePhantomAfterimage>(), 0, 0, 0, NPC.whoAmI);
                            g.netUpdate = true;
                        }
                    }
                    break;

                case NightmareCore.Phase2Action.Sniping:
                    {
                        if (_Timer == 89 || _Timer == 69)
                        {
                            var direction = (target.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                            var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, direction * 13.0f, ModContent.ProjectileType<NightmareSpit>(), NightmareCore.SpitDamage, 0.5f);
                            projtl.netUpdate = true;
                        }
                        else
                        {
                            var dest = _OriginNPC.Center;
                            var offset = new Vector2(200, 200);
                            var factor = new[]
                            {
                                (1, -1),
                                (-1, -1),
                                (-1, 1),
                                (1, 1)
                            };
                            offset.X *= factor[_Order].Item1;
                            offset.Y *= factor[_Order].Item2;
                            dest += offset;
                            GetToPosition(dest, 36.0f);
                        }
                        break;
                    }

                case NightmareCore.Phase2Action.Marching:
                    {
                        var dest = _OriginNPC.Center;
                        var offset = new Vector2(200, 200);
                        dest += offset * Vector2.UnitX.RotatedBy(_Order * MathHelper.PiOver2 + Math.Pow(_Timer / 15.0f, 2.0f));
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
            var toDest = _OriginNPC.Center - NPC.Center;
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

            // 射击提示
            float brightness = 1.0f;
            if (Phase2Action == NightmareCore.Phase2Action.Encircling)
            {
                var dist = Math.Abs(_Timer - 89) / 12.0f;
                brightness = (float)Math.Exp(-dist) + 1;
            }
            else if (Phase2Action is
                NightmareCore.Phase2Action.AdjustingSlam or
                NightmareCore.Phase2Action.BeforeSlam or
                NightmareCore.Phase2Action.Slamming)
            {
                var dist = Math.Abs(_OwnTimer - 60) / 12.0f;
                brightness = (float)Math.Exp(-dist) + 1;
            }
            else if (Phase2Action == NightmareCore.Phase2Action.Sniping)
            {
                var dist = Math.Min(Math.Abs(_Timer - 89) / 12.0f, Math.Abs(_Timer - 69) / 12.0f);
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
