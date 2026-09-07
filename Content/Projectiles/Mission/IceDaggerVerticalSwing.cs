using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Core.Primitives.Trail;
using Luxcinder.Functions.Utilities.Drawing;

namespace Luxcinder.Content.Projectiles.Mission
{
    // 循环挥砍弹幕
    // 1-2：贴图纯砍（120°弧线，easeInOut）
    // 3：切回 IceDaggerDynamic蓄力姿态 + 射冰锥

    // ai[0] = 鼠标角度
    // ai[1] = 朝向(lockedDir=±1)* 持续时间(duration)
    // ai[2] = 模式（内部用，0=挥砍，1=蓄力）
    public class IceDaggerVerticalSwing : ModProjectile
    {
        // === 常量 ===
        private const int SwingPhaseDuration = 12;   // 挥砍阶段帧数（与 useTime 对齐，0.20s/刀）
        private const int ChargePhaseDuration = 48;  // 蓄力阶段帧数
        private const int ChargeFrameCount = 9;      // 蓄力帧数（帧6-14，索引5-13）
        private const int FrameHeight = 128;         // 动态贴图帧高
        private const float SwingRange = MathHelper.Pi * 2f / 3f; // 120°弧度
        private const float BladeLength = 40f;       // 刀身长度（碰撞用）
        private const int TrailLength = 20;          // 拖尾历史帧数

        // 拖尾：两张原贴图残影参数（可调）
        private static readonly int[] TrailSampleIdx = { 3, 6 };   // 取历史第3、6帧
        private static readonly float[] TrailSampleAlpha = { 0.55f, 0.25f };

        // 物品图剑柄锚点（可调）：IceDagger.png 32x38，刀柄像素 (6,37)，刀尖 (30,5)
        private static readonly Vector2 SwingGrip = new Vector2(6, 37);
        // 贴图固有刀向角（度）：grip(6,37)→tip(30,5)，atan2(-32,24)≈ -53.13°
        private const float GripToTipAngle = -53.13f;
        // 水平翻转后刀向角补偿（度）：翻转后 a0→a1=-126.87°，差 73.74°
        private const float FlipCompensate = 73.74f;
        // 右侧对称微调 ±1.1°（上砍/下劈镜像对称），仅右侧生效
        private const float RightBias = 1.1f;

        // 蓄力帧锚点（从原 GripPoints[5..13] 提取，仅蓄力阶段用）—— 基准右向，左向在绘制时世界前向 -3px
        private static readonly Vector2[] ChargeGripPoints =
        {
            new Vector2(44, 62), // 帧6
            new Vector2(47, 61), // 帧7
            new Vector2(37, 65), // 帧8
            new Vector2(25, 65), // 帧9
            new Vector2(52, 65), // 帧10
            new Vector2(62, 65), // 帧11
            new Vector2(44, 64), // 帧12
            new Vector2(41, 65), // 帧13
            new Vector2(41, 59), // 帧14
        };
        private const float ChargeForward = 7f; // 蓄力握持世界前向偏移（右+7 左+7 同步）

        // === 纹理 ===
        public override string Texture => "Luxcinder/Content/Items/Mission/IceDagger";
        private Texture2D _chargeTex;

        // === 状态 ===
        private int _phase;            // 0=挥砍, 1=蓄力
        private int _swingCount = 0;   // 挥砍计数（0/1/2 循环，第3下进入蓄力）
        private bool _firedBolt = false;
        private Vector2 _aimDir;       // 锁定的鼠标方向
        private int _lockedDir;        // 锁定朝向 ±1
        private Vector2[] _oldPos = new Vector2[TrailLength];
        private float[] _oldRot = new float[TrailLength];
        private Vector2 _lastCenter;
        private float _lastRot;

        // 刀锋拖尾 Particle_DaggerArc（仅挥砍期）
        private const int DaggerArcCache = 12;
        private const int DaggerArcSubdiv = 4;
        private Vector2[] _trailAnchors = new Vector2[DaggerArcCache];
        private Vector2[] _trailTips = new Vector2[DaggerArcCache];
        private int _trailHead = -1;
        private int _trailCount = 0;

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
            Projectile.localNPCHitCooldown = 9999;

            DrawHeldProjInFrontOfHeldItemAndArms = false;

            Projectile.timeLeft = 3600;
        }

        public override void SetStaticDefaults()
        {}
            

        public override void AI()
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
            {
                Projectile.Kill();
                return;
            }

           
            if (Projectile.localAI[1] == 0f)
            {
                Projectile.localAI[1] = 1f;
                _chargeTex = ModContent.Request<Texture2D>("Luxcinder/Content/Dynamic/WeaponsDynamic/IceDaggerDynamic").Value;
                _aimDir = new Vector2(MathF.Cos(Projectile.ai[0]), MathF.Sin(Projectile.ai[0]));
                _lockedDir = Projectile.ai[1] >= 0f ? 1 : -1;
                
                _swingCount = (int)Projectile.ai[2];
                if (_swingCount >= 2)
                    _phase = 1;
            }

            player.heldProj = Projectile.whoAmI;
            player.ChangeDir(_lockedDir);

            int age = (int)Projectile.localAI[0]++;

            
            RecordTrail(player);

            if (_phase == 0)
            {
                
                SwingPhase(player, age);
            }
            else
            {
                
                ClearTrail();
                ChargePhase(player, age);
            }

          
            player.itemTime = 2;
            player.itemAnimation = 2;
            player.heldProj = Projectile.whoAmI;
        }

        private void SwingPhase(Player player, int age)
        {
            if (age >= SwingPhaseDuration)
            {
               
                player.itemAnimation = 0;
                player.itemTime = 0;
                player.heldProj = -1;
                Projectile.Kill();
                return;
            }

          
            float t = age / (float)(SwingPhaseDuration - 1);
            float eased = EaseInOutQuad(t);

          
            float bladeRot;
            if (_swingCount == 0)
            {
                
                bladeRot = MathHelper.Lerp(-SwingRange / 2f, SwingRange / 2f, eased);
            }
            else
            {
                
                bladeRot = MathHelper.Lerp(SwingRange / 2f, -SwingRange / 2f, eased);
            }

            
            float mouseAngle = _aimDir.ToRotation();
            float swingOffset = bladeRot * _lockedDir;
            float bladeAngle = mouseAngle + swingOffset;

           
            float ArmRotationOffset = MathHelper.ToRadians(-130f);
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                bladeAngle + ArmRotationOffset);

            Vector2 handPos = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, player.compositeFrontArm.rotation);
            handPos.Y += player.gfxOffY;

            Projectile.Center = handPos;
            Projectile.velocity = bladeAngle.ToRotationVector2();
            Projectile.rotation = bladeAngle;

          
            Vector2 anchor = Projectile.Center;
            Vector2 tip = anchor + bladeAngle.ToRotationVector2() * BladeLength;
            PushTrailFrame(anchor, tip);
        }
        
        private void ChargePhase(Player player, int age)
        {
            if (age >= ChargePhaseDuration)
            {
               
                player.itemAnimation = 0;
                player.itemTime = 0;
                player.heldProj = -1;
                Projectile.Kill();
                return;
            }

          
            float chargeT = age / (float)(ChargePhaseDuration - 1);
            int frameIdx = 5 + (int)MathF.Round(chargeT * (ChargeFrameCount - 1));
            frameIdx = (int)MathHelper.Clamp(frameIdx, 5, 13);
            Projectile.frame = frameIdx;

           
            Vector2 toMouse = _aimDir;
            float armAngle = toMouse.ToRotation();
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                armAngle + MathHelper.PiOver2 * -_lockedDir + (_lockedDir < 0 ? MathHelper.Pi : 0));

            Vector2 handPos = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.None, player.compositeFrontArm.rotation);
            handPos.Y += player.gfxOffY;

            Projectile.Center = handPos;
            Projectile.velocity = Vector2.Zero;
            Projectile.rotation = toMouse.ToRotation();

           
            if (!_firedBolt && age >= ChargePhaseDuration - 3)
            {
                _firedBolt = true;
                FireBolt(player, toMouse);
            }
        }

        private void FireBolt(Player player, Vector2 dir)
        {
            var source = player.GetSource_ItemUse(player.HeldItem);
            int damage = player.HeldItem?.damage ?? 19;
            float knockback = player.HeldItem?.knockBack ?? 4.5f;
            int boltDamage = Math.Max(1, (int)MathF.Round(damage * 0.6f));

            Vector2 boltVel = dir.SafeNormalize(Vector2.UnitX) * 8f;
            Projectile.NewProjectile(
                source,
                player.Center + boltVel.SafeNormalize(Vector2.UnitX) * 14f,
                boltVel,
                ModContent.ProjectileType<IceDaggerBolt>(),
                boltDamage,
                knockback * 0.6f,
                player.whoAmI,
                0.5f);
        }

        private void RecordTrail(Player player)
        {
             for (int i = TrailLength - 1; i > 0; i--)
            {
                _oldPos[i] = _oldPos[i - 1];
                _oldRot[i] = _oldRot[i - 1];
            }
            _oldPos[0] = Projectile.Center - player.Center;
            _oldRot[0] = Projectile.rotation;
        }

        private void PushTrailFrame(Vector2 anchor, Vector2 tip)
        {
            _trailHead = (_trailHead + 1) % DaggerArcCache;
            _trailAnchors[_trailHead] = anchor;
            _trailTips[_trailHead] = tip;
            if (_trailCount < DaggerArcCache) _trailCount++;
        }

        private void ClearTrail()
        {
            _trailHead = -1;
            _trailCount = 0;
            for (int i = 0; i < DaggerArcCache; i++) { _trailAnchors[i] = Vector2.Zero; _trailTips[i] = Vector2.Zero; }
        }


        public override bool? CanDamage()
        {
      
            return _phase == 0 ? (bool?)null : false;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
                return false;


            Vector2 center = player.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 40f;
            float radius = BladeLength * Projectile.scale;

            float collisionPoint = 0f;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                player.MountedCenter,
                center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * radius,
                8f,
                ref collisionPoint
            );
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (_chargeTex == null) return false;

            Texture2D bladeTex;
            Rectangle source;
            Vector2 origin;
            SpriteEffects effects;
            float spriteRot;

            if (_phase == 0)
            {
                
                bladeTex = TextureAssets.Projectile[Type].Value;
                source = bladeTex.Frame(1, 1);

                bool dirFlip = _lockedDir < 0;
                bool slashFlip = (_swingCount == 1);
                bool totalFlip = dirFlip ^ slashFlip;

                effects = totalFlip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                origin = totalFlip
                    ? new Vector2(bladeTex.Width - SwingGrip.X, SwingGrip.Y)
                    : SwingGrip;

                float bias = 0f;
                if (!dirFlip) bias = slashFlip ? MathHelper.ToRadians(-RightBias) : MathHelper.ToRadians(RightBias);
                float total = Projectile.rotation - MathHelper.ToRadians(GripToTipAngle)
                    + (totalFlip ? MathHelper.ToRadians(FlipCompensate) : 0f) + bias;
                spriteRot = total;

                
                DrawTwoTextureTrail(Main.player[Projectile.owner], bladeTex, source, origin, effects, totalFlip);
            }
            else
            {
               
                bladeTex = _chargeTex;
                int frameH = Math.Max(1, bladeTex.Height / 14);
                source = new Rectangle(0, Projectile.frame * frameH, bladeTex.Width, frameH);
                effects = _lockedDir > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
                Vector2 grip = ChargeGripPoints[(int)MathHelper.Clamp(Projectile.frame - 5, 0, ChargeFrameCount - 1)];
                
                origin = _lockedDir > 0
                    ? new Vector2(grip.X + ChargeForward - 6f, grip.Y)
                    : new Vector2(bladeTex.Width - grip.X + ChargeForward, grip.Y);
                float add = _lockedDir < 0 ? MathHelper.Pi : 0f;
                spriteRot = Projectile.rotation + add;
            }

            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Color drawColor = Lighting.GetColor(Projectile.Center.ToTileCoordinates());

            Main.EntitySpriteDraw(bladeTex, drawPos, source, drawColor,
                spriteRot, origin, Projectile.scale, effects, 0);

            return false;
        }

        private void DrawTwoTextureTrail(Player player, Texture2D bladeTex, Rectangle source, Vector2 origin, SpriteEffects effects, bool totalFlip)
        {
            
            MiscShaderData shader = GameShaders.Misc["FinalFractal"];
            shader.UseShaderSpecificData(new Vector4(2f, 0f, 0f, 2f));
            shader.UseImage0("Images/Extra_201");
            shader.UseImage1("Images/Extra_193");
            shader.Apply(null);

            for (int k = 0; k < TrailSampleIdx.Length; k++)
            {
                int idx = TrailSampleIdx[k];
                if (idx >= TrailLength || _oldPos[idx] == Vector2.Zero) continue;

                
                float histRot = _oldRot[idx] - MathHelper.ToRadians(GripToTipAngle)
                    + (totalFlip ? MathHelper.ToRadians(FlipCompensate) : 0f);
                Vector2 world = player.Center + _oldPos[idx];
                Color c = new Color(100, 180, 255) * TrailSampleAlpha[k];
                c.A = (byte)(c.A * TrailSampleAlpha[k]);

                Main.EntitySpriteDraw(bladeTex, world - Main.screenPosition, source, c,
                    histRot, origin, Projectile.scale, effects, 0);
            }

            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
        }

        private void DrawDaggerArcTrail()
        {
            if (_trailCount < 2) return;
            Texture2D tex = LuxTexture.Particle_DaggerArc.Value;
           
            LuxShader.StandardFlowShader.Parameters["LaserTextureSize"].SetValue(new Vector2(tex.Width, tex.Height));
            LuxShader.StandardFlowShader.Parameters["targetSize"].SetValue(new Vector2(BladeLength, tex.Height));
            LuxShader.StandardFlowShader.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly * -55f);
            LuxShader.StandardFlowShader.Parameters["uColor"].SetValue(new Vector4(0.22f, 0.52f, 1f, 0.85f));
            LuxShader.StandardFlowShader.Parameters["uFadeoutLength"].SetValue(0.25f);
            LuxShader.StandardFlowShader.Parameters["uFadeinLength"].SetValue(0.08f);
            LuxShader.StandardFlowShader.CurrentTechnique.Passes[0].Apply();

            int totalSteps = (_trailCount - 1) * (DaggerArcSubdiv + 1);
            int stepIndex = 0;
            var dates = new System.Collections.Generic.List<TrailDrawDate>();
            for (int j = _trailCount - 1; j > 0; j--)
            {
                int idx0 = (_trailHead - j + DaggerArcCache) % DaggerArcCache;
                int idx1 = (_trailHead - j + 1 + DaggerArcCache) % DaggerArcCache;
                Vector2 a0 = _trailAnchors[idx0];
                Vector2 a1 = _trailAnchors[idx1];
                Vector2 t0 = _trailTips[idx0];
                Vector2 t1 = _trailTips[idx1];
                if (a0 == Vector2.Zero || t0 == Vector2.Zero) continue;
                for (int s = 0; s <= DaggerArcSubdiv; s++)
                {
                    float t = (s + 1f) / (DaggerArcSubdiv + 1f);
                    Vector2 anchor = Vector2.Lerp(a0, a1, t);
                    Vector2 tip = Vector2.Lerp(t0, t1, t);
                    float progress = ++stepIndex / (float)totalSteps;
                    float alpha = (float)Math.Pow(MathHelper.Clamp(progress, 0f, 1f), 2f);
                    float timeAlpha = 0.55f * alpha;
                    if (timeAlpha <= 0.01f) continue;
                    Vector2 bladeVec = tip - anchor;
                    float len = bladeVec.Length();
                    if (len < 1f) continue;
                    float rot = bladeVec.ToRotation();
                    // 沿刀身淡出由 shader 处理，此处仅时间淡
                    Color col = Color.White * timeAlpha;
                    Vector2 mid = (anchor + tip) * 0.5f;
                    dates.Add(new TrailDrawDate(mid, col, new Vector2(0, 12f * Projectile.scale), rot));
                }
            }
            if (dates.Count > 1)
            {
                var drawSetting = new DrawSetting(tex, true, false);
                TrailRender.DrawTrail(dates.ToArray(), drawSetting);
            }
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
        }

        
        private static float EaseInOutQuad(float t)
        {
            return t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2f) / 2f;
        }

        
        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            modifiers.FinalDamage *= 1.5f;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            var player = Main.player[Projectile.owner];
            if (player.HeldItem?.ModItem is IceDagger item)
                item.OnHitNPC(player, target, hit, damageDone);
        }
    }
}