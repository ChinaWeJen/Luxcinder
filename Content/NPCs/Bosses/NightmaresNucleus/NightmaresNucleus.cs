using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmareCore;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;
using Terraria.GameContent.ItemDropRules;
using Microsoft.Xna.Framework.Graphics;
using System.Reflection;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus
{
    [AutoloadBossHead]
    public class NightmaresNucleus : ModNPC
    {
        public override string BossHeadTexture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmaresNucleusHead";

        private const int FrameCount = 10;
        private const int FrameWidth = 206;
        private const int FrameHeight = 474;
        private const int FrameTicks = 10;
        private const float DrawOffsetX = 0f; // 主体贴图绘制偏移（X）：正值向右，负值向左
        private const float DrawOffsetY = 0f; // 主体贴图绘制偏移（Y）：正值向下，负值向上
        private const float UnderLayerOffsetX = 0f; // 眼底贴图绘制偏移（X）：正值向右，负值向左
        private const float UnderLayerOffsetY = 0f; // 眼底贴图绘制偏移（Y）：正值向下，负值向上
        private const float UnderLayerScale = 1f;
        private const string UnderLayerTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/UndersideOfTheEye";
        private const string EyeBallTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/EyeBall";
        private const string PupilTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Pupil";
        private const float EyeBallBaseOffsetX = 0f; // 眼球基准位置偏移（X）：正值向右，负值向左
        private const float EyeBallBaseOffsetY = 0f; // 眼球基准位置偏移（Y）：正值向下，负值向上
        private const float PupilBaseOffsetX = 0f; // 瞳孔基准位置偏移（X）：正值向右，负值向左
        private const float PupilBaseOffsetY = 0f; // 瞳孔基准位置偏移（Y）：正值向下，负值向上
        private const float EyeBallTrackRadius = 10f;
        private const float PupilTrackRadius = 16f;
        private const float EyeBallFollowSpeed = 0.08f;
        private const float PupilFollowSpeed = 0.12f;
        private const float EyeBallCenteringSpeed = 0.025f;
        private const float PupilCenteringSpeed = 0.04f;
        private const float EyeBallHitKick = 3f;
        private const float PupilHitKick = 5f;
        private const float HitKickDamageScale = 60f; // 伤害越大，击退越明显（每60点伤害增加1倍）
        private const float HitKickMinScale = 0.5f;
        private const float HitKickMaxScale = 2.5f;
        private const int LaserCooldownTicks = 360; // 6 seconds
        private const int LaserDurationTicks = 250; // 4.17 seconds
        private const int LaserTelegraphTicks = 60; // 1 second
        private const int TwoFrontsDelayTicks = 120; // 2 seconds
        private const float TwoFrontsRotateSpeedMultiplier = 0.45f;
        private const float TwoFrontsMinGapDegrees = 45f;
        private const float TwoFrontsStartSpreadDegrees = 115f; // total 230 degrees
        private const float TwoFrontsJointRotateDegrees = 180f;
        private const int TwoFrontsJointHoldTicks = 120; // 2 seconds
        private const int LaserAttackFrameCount = 11;
        private const int LaserAttackFrameTicks = 5; // 中等稍快
        private const string LaserAttackTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmareCoreLaserAttack";
        private const float LaserOriginOffsetY = 0.18f; // Laser spawn offset (relative to NPC height)
        private const int HeartbeatCycleTicks = 180;
        private const int HeartbeatPrimaryTicks = 18;
        private const int HeartbeatSecondaryStart = 32;
        private const int HeartbeatSecondaryTicks = 10;
        private const float HeartbeatAmplitude = 4f; // 心跳上下位移幅度（Y）：正值向下，负值向上
        private const float HeartbeatSecondaryAmplitude = 2f; // 次级跳动幅度（Y）：正值向下，负值向上
        private const float HitCircleOffsetX = 0f; // 受击圆心偏移（X）：正值向右，负值向左（基于主体贴图位置）
        private const float HitCircleOffsetY = -73f; // 受击圆心偏移（Y）：正值向下，负值向上（基于主体贴图位置）
        private const float HitCircleRadius = 92.7f; // 直径≈眼底贴图宽度的90%（以 scale=1 计）

        private int _breathTimer;
        private int _laserAnimCounter;
        private bool _laserInitialized;
        private bool _isAnchored;
        private bool _usedBreath;
        private bool _usedThreeCut;
        private bool _usedTwoFronts;
        private bool _summonedGrasp;
        private bool _threeCutSpawned;
        private float _threeCutAngle;
        private float _twoFrontsBaseAngle;
        private float _twoFrontsFirstStartAngle;
        private float _twoFrontsSecondStartAngle;
        private float _twoFrontsFirstJointStartAngle;
        private float _twoFrontsSecondJointStartAngle;
        private float _twoFrontsApproachRotateDegrees;
        private int _twoFrontsApproachTicks;
        private int _twoFrontsJointRotateTicks;
        private int _twoFrontsTotalTicks;
        private bool _twoFrontsApproachSpawned;
        private bool _twoFrontsJointTelegraphSpawned;
        private bool _twoFrontsJointSpawned;
        private int _twoFrontsFirstBeamId = -1;
        private int _twoFrontsSecondBeamId = -1;
        private float _twoFrontsDirectionSign;
        private Vector2 _lastHitKickDir = Vector2.Zero;
        private int _laserOutroTicks;

        private int LaserTimer
        {
            get => (int)NPC.ai[3];
            set => NPC.ai[3] = value;
        }

        private enum LaserPhaseState
        {
            Cooldown,
            ThreeCut,
            TwoFrontsDelay,
            TwoFronts
        }

        private int LaserPhase
        {
            get => (int)NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        private bool IsLaserActive => LaserPhase == (int)LaserPhaseState.ThreeCut || LaserPhase == (int)LaserPhaseState.TwoFronts;
        private bool IsLaserVisualActive => IsLaserActive || _laserOutroTicks > 0;

        private const int BreathIntervalTicks = 220; // 3 seconds
        private const float BreathSpeed = 7.2f;
        public const float BreathSpawnOffsetX = 0f; // 弹幕生成位置偏移（X）：正值向右，负值向左
        public const float BreathSpawnOffsetY = -52f; // 弹幕生成位置偏移（Y）：正值向下，负值向上
        private static int BreathDamage => (int)(NPCUtils.CalculateProjectileDamage(90, 160, 240) * 0.25f);

        private Vector2 AnchorPosition
        {
            get => new Vector2(NPC.ai[0], NPC.ai[1]);
            set
            {
                NPC.ai[0] = value.X;
                NPC.ai[1] = value.Y;
            }
        }

        private Vector2 EyeBallOffset
        {
            get => new Vector2(NPC.localAI[0], NPC.localAI[1]);
            set
            {
                NPC.localAI[0] = value.X;
                NPC.localAI[1] = value.Y;
            }
        }

        private Vector2 PupilOffset
        {
            get => new Vector2(NPC.localAI[2], NPC.localAI[3]);
            set
            {
                NPC.localAI[2] = value.X;
                NPC.localAI[3] = value.Y;
            }
        }

        private bool IntersectsHitCircle(Rectangle other)
        {
            Vector2 center = NPC.Center + new Vector2(DrawOffsetX, DrawOffsetY) + new Vector2(HitCircleOffsetX, HitCircleOffsetY);
            float closestX = MathHelper.Clamp(center.X, other.Left, other.Right);
            float closestY = MathHelper.Clamp(center.Y, other.Top, other.Bottom);
            float dx = center.X - closestX;
            float dy = center.Y - closestY;
            float radius = HitCircleRadius * NPC.scale;
            return (dx * dx + dy * dy) <= (radius * radius);
        }

        private float GetHeartbeatOffsetY()
        {
            int t = (int)(Main.GameUpdateCount % HeartbeatCycleTicks);
            float offset = 0f;

            if (t < HeartbeatPrimaryTicks)
            {
                float p = t / (float)HeartbeatPrimaryTicks;
                offset += (float)Math.Sin(p * Math.PI) * HeartbeatAmplitude;
            }

            if (t >= HeartbeatSecondaryStart && t < HeartbeatSecondaryStart + HeartbeatSecondaryTicks)
            {
                float p = (t - HeartbeatSecondaryStart) / (float)HeartbeatSecondaryTicks;
                offset += (float)Math.Sin(p * Math.PI) * HeartbeatSecondaryAmplitude;
            }

            return offset;
        }

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.SkeletronHead);

            NPC.width = FrameWidth;
            NPC.height = FrameHeight;
            NPC.aiStyle = -1;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.knockBackResist = 0f;
            NPC.netAlways = true;

            NPC.damage = 28;
            NPC.lifeMax = 11000;

            NPC.HitSound = global::Luxcinder.Content.NPCs.Bosses.NightmareCore.NightmareCore.HitSound;
            NPC.DeathSound = global::Luxcinder.Content.NPCs.Bosses.NightmareCore.NightmareCore.DeathSound;
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/Blood/FoulAbyssEcho");
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
            {
                NPC.damage = 180;
                NPC.lifeMax = 20000 * (int)(1 + balance * Math.Log2(numPlayers));
            }
            else if (Main.expertMode)
            {
                NPC.damage = 120;
                NPC.lifeMax = 17500 * (int)(1 + balance * Math.Log2(numPlayers));
            }
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<Lostancientpendant>(), chanceDenominator: 1, minimumDropped: 1, maximumDropped: 1));
            npcLoot.Add(ItemDropRule.ByCondition(new Conditions.IsExpert(), ModContent.ItemType<Nightmare>()));
        }

        public override void AI()
        {
            if (!_isAnchored)
            {
                AnchorPosition = NPC.Center;
                _isAnchored = true;
                NPC.netUpdate = true;
            }

            UpdateLaserAttack();

            if (IsLaserVisualActive)
                _laserAnimCounter++;
            else
                _laserAnimCounter = 0;

            NPC.Center = AnchorPosition;
            NPC.velocity = Vector2.Zero;
            NPC.rotation = 0f;
            NPC.direction = 1;
            NPC.spriteDirection = 1;

            UpdateEyeTracking();
            TryShootBreath();
        }

        public override void HitEffect(NPC.HitInfo hit)
        {
            Vector2 knockDir = _lastHitKickDir;
            if (knockDir.LengthSquared() < 1e-4f)
            {
                knockDir = hit.HitDirection == 0 ? -Vector2.UnitX : new Vector2(-hit.HitDirection, 0f);
            }
            float scale = 1f + hit.Damage / HitKickDamageScale;
            scale = MathHelper.Clamp(scale, HitKickMinScale, HitKickMaxScale);
            EyeBallOffset += knockDir * EyeBallHitKick * scale;
            PupilOffset += knockDir * PupilHitKick * scale;
            _lastHitKickDir = Vector2.Zero;
        }

        public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            if (player == null || !player.active)
                return;

            Vector2 dir = (NPC.Center - player.Center).SafeNormalize(Vector2.UnitX);
            _lastHitKickDir = dir;
        }

        public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (projectile == null || !projectile.active)
                return;

            Vector2 dir = (NPC.Center - projectile.Center).SafeNormalize(Vector2.Zero);
            if (dir.LengthSquared() < 1e-4f)
            {
                dir = projectile.velocity.SafeNormalize(Vector2.UnitX);
            }
            _lastHitKickDir = dir;
        }

        private void UpdateEyeTracking()
        {
            NPCUtils.TargetIfRequired(this);
            var target = NPCUtils.GetTargetPlayer(NPC.target);
            Vector2 desiredEyeOffset = Vector2.Zero;
            Vector2 desiredPupilOffset = Vector2.Zero;

            bool tracking = !IsLaserVisualActive && target != null && target.active && !target.dead;
            if (tracking)
            {
                Vector2 eyeBaseWorld = NPC.Center + new Vector2(DrawOffsetX + EyeBallBaseOffsetX, DrawOffsetY + EyeBallBaseOffsetY);
                Vector2 dir = (target.Center - eyeBaseWorld).SafeNormalize(Vector2.Zero);
                desiredEyeOffset = dir * EyeBallTrackRadius;
                desiredPupilOffset = dir * PupilTrackRadius;
            }

            float eyeLerp = tracking ? EyeBallFollowSpeed : EyeBallCenteringSpeed;
            float pupilLerp = tracking ? PupilFollowSpeed : PupilCenteringSpeed;
            EyeBallOffset = Vector2.Lerp(EyeBallOffset, desiredEyeOffset, eyeLerp);
            PupilOffset = Vector2.Lerp(PupilOffset, desiredPupilOffset, pupilLerp);
        }

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            if (projectile == null || !projectile.active)
                return null;

            return IntersectsHitCircle(projectile.Hitbox) ? null : false;
        }

        private static readonly string[] PlayerMeleeRectMemberNames =
        {
            "itemRectangle",
            "ItemRectangle",
            "itemRect",
            "ItemRect",
            "itemHitbox",
            "ItemHitbox"
        };

        private static bool TryGetPlayerMeleeHitbox(Player player, out Rectangle hitbox)
        {
            Type t = typeof(Player);
            foreach (string name in PlayerMeleeRectMemberNames)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null && f.FieldType == typeof(Rectangle))
                {
                    object v = f.GetValue(player);
                    if (v is Rectangle r)
                    {
                        hitbox = r;
                        return true;
                    }
                    continue;
                }

                PropertyInfo p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null && p.PropertyType == typeof(Rectangle) && p.GetIndexParameters().Length == 0)
                {
                    object v = p.GetValue(player);
                    if (v is Rectangle r)
                    {
                        hitbox = r;
                        return true;
                    }
                }
            }

            hitbox = default;
            return false;
        }

        public override bool? CanBeHitByItem(Player player, Item item)
        {
            Rectangle hitbox = player.Hitbox;
            if (TryGetPlayerMeleeHitbox(player, out Rectangle meleeHitbox))
                hitbox = meleeHitbox;

            return IntersectsHitCircle(hitbox) ? null : false;
        }

        private void TryShootBreath()
        {
            if (IsLaserVisualActive)
                return;

            NPCUtils.TargetIfRequired(this);
            if (!NPC.HasValidTarget)
                return;

            _breathTimer++;
            if (_breathTimer < BreathIntervalTicks)
                return;

            _breathTimer = 0;

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            var target = NPCUtils.GetTargetPlayer(NPC.target);
            if (target == null)
                return;

            Vector2 spawnPos = NPC.Center + new Vector2(BreathSpawnOffsetX, BreathSpawnOffsetY);
            Vector2 dir = (target.Center - spawnPos).SafeNormalize(Vector2.UnitY);
            Vector2 velocity = dir * BreathSpeed;
            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                spawnPos,
                velocity,
                ModContent.ProjectileType<NightmaresBreath>(),
                BreathDamage,
                0f);
            proj.netUpdate = true;
            _usedBreath = true;
            TrySummonGrasp();
        }

        private void UpdateLaserAttack()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (!_laserInitialized)
            {
                _laserInitialized = true;
                LaserPhase = (int)LaserPhaseState.Cooldown;
                LaserTimer = 0;
                NPC.netUpdate = true;
            }

            if (!IsLaserActive && _laserOutroTicks > 0)
                _laserOutroTicks--;

            switch ((LaserPhaseState)LaserPhase)
            {
                case LaserPhaseState.Cooldown:
                    LaserTimer++;
                    if (LaserTimer >= LaserCooldownTicks)
                        StartThreeCut();
                    break;
                case LaserPhaseState.ThreeCut:
                    LaserTimer++;
                    if (!_threeCutSpawned && LaserTimer >= LaserTelegraphTicks)
                        SpawnThreeCutBeams();
                    if (LaserTimer >= LaserTelegraphTicks + LaserDurationTicks)
                        EndThreeCut();
                    break;
                case LaserPhaseState.TwoFrontsDelay:
                    LaserTimer++;
                    if (LaserTimer >= TwoFrontsDelayTicks)
                        StartTwoFronts();
                    break;
                case LaserPhaseState.TwoFronts:
                    UpdateTwoFrontsSequence();
                    LaserTimer++;
                    if (LaserTimer >= _twoFrontsTotalTicks)
                        EndTwoFronts();
                    break;
            }
        }

        private void StartThreeCut()
        {
            LaserPhase = (int)LaserPhaseState.ThreeCut;
            LaserTimer = 0;
            _breathTimer = 0;
            _threeCutSpawned = false;
            NPC.netUpdate = true;

            NPCUtils.TargetIfRequired(this);
            var target = NPCUtils.GetTargetPlayer(NPC.target);
            if (target == null)
            {
                _threeCutSpawned = true;
                return;
            }

            Vector2 origin = GetLaserOrigin();
            Vector2 toTarget = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            float targetAngle = toTarget.ToRotation();
            float quantizedAngle = QuantizeToCardinal(targetAngle);
            _threeCutAngle = quantizedAngle;
            SpawnThreeCutTelegraph(origin, _threeCutAngle);
        }

        private void SpawnThreeCutTelegraph(Vector2 origin, float middleAngle)
        {
            SpawnLaserTelegraph(origin, middleAngle - MathHelper.PiOver2);
            SpawnLaserTelegraph(origin, middleAngle);
            SpawnLaserTelegraph(origin, middleAngle + MathHelper.PiOver2);
        }

        private void SpawnThreeCutBeams()
        {
            Vector2 origin = GetLaserOrigin();
            SpawnLaserRingVfx(origin);
            SpawnLaserBeam(origin, _threeCutAngle, 0);
            SpawnLaserBeam(origin, _threeCutAngle, 1);
            SpawnLaserBeam(origin, _threeCutAngle, 2);
            _threeCutSpawned = true;
            _usedThreeCut = true;
            TrySummonGrasp();
        }

        private void EndThreeCut()
        {
            LaserPhase = (int)LaserPhaseState.TwoFrontsDelay;
            LaserTimer = 0;
            StartLaserOutro();
            NPC.netUpdate = true;
        }

        private void SpawnLaserTelegraph(Vector2 origin, float angle)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                Vector2.Zero,
                ModContent.ProjectileType<NightmareLaserTelegraph>(),
                0,
                0f);
            proj.ai[0] = angle;
            proj.timeLeft = LaserTelegraphTicks + 1;
            proj.netUpdate = true;
        }

        private void SpawnTwoFrontsTelegraph(Vector2 origin, float firstAngle, float secondAngle)
        {
            SpawnLaserTelegraph(origin, firstAngle);
            SpawnLaserTelegraph(origin, secondAngle);
        }

        private void StartTwoFronts()
        {
            LaserPhase = (int)LaserPhaseState.TwoFronts;
            LaserTimer = 0;
            _breathTimer = 0;
            NPC.netUpdate = true;

            Vector2 origin = GetLaserOrigin();
            NPCUtils.TargetIfRequired(this);
            var target = NPCUtils.GetTargetPlayer(NPC.target);
            Vector2 toTarget = target != null ? (target.Center - origin).SafeNormalize(Vector2.UnitX) : Vector2.UnitX;
            float spread = MathHelper.ToRadians(TwoFrontsStartSpreadDegrees);
            float playerAngle = toTarget.ToRotation();
            float baseAngle = playerAngle;
            float firstStart = baseAngle + spread;
            float secondStart = baseAngle - spread;
            if (!IsAngleWithinSmallerArc(firstStart, secondStart, playerAngle))
            {
                baseAngle = MathHelper.WrapAngle(baseAngle + MathHelper.Pi);
                firstStart = baseAngle + spread;
                secondStart = baseAngle - spread;
            }

            _twoFrontsBaseAngle = baseAngle;
            _twoFrontsFirstStartAngle = firstStart;
            _twoFrontsSecondStartAngle = secondStart;
            _twoFrontsDirectionSign = GetTwoFrontsDirectionSign(_twoFrontsFirstStartAngle, _twoFrontsSecondStartAngle, playerAngle);
            SetupTwoFrontsApproach();
            _twoFrontsJointRotateTicks = NightmareLaserBeam.GetRotationTicks(TwoFrontsJointRotateDegrees, TwoFrontsRotateSpeedMultiplier);
            _twoFrontsTotalTicks = LaserTelegraphTicks + _twoFrontsApproachTicks + LaserTelegraphTicks + _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks;

            ClearTwoFrontsBeams();
            _twoFrontsApproachSpawned = false;
            _twoFrontsJointTelegraphSpawned = false;
            _twoFrontsJointSpawned = false;
            SpawnTwoFrontsTelegraph(origin, _twoFrontsFirstStartAngle, _twoFrontsSecondStartAngle);
            _usedTwoFronts = true;
            TrySummonGrasp();
        }

        private void SetupTwoFrontsApproach()
        {
            float gapRad = MathHelper.ToRadians(TwoFrontsMinGapDegrees);
            float delta0 = MathHelper.WrapAngle(_twoFrontsFirstStartAngle - _twoFrontsSecondStartAngle);
            float dirSign = _twoFrontsDirectionSign;
            float deltaToPos = GetDirectedAngleDelta(delta0, gapRad, dirSign);
            float deltaToNeg = GetDirectedAngleDelta(delta0, -gapRad, dirSign);
            float relativeDelta = Math.Min(deltaToPos, deltaToNeg);
            float perBeamRad = relativeDelta * 0.5f;

            _twoFrontsApproachRotateDegrees = MathHelper.ToDegrees(perBeamRad);
            _twoFrontsApproachTicks = NightmareLaserBeam.GetRotationTicks(_twoFrontsApproachRotateDegrees, TwoFrontsRotateSpeedMultiplier);
            _twoFrontsFirstJointStartAngle = _twoFrontsFirstStartAngle + dirSign * perBeamRad;
            _twoFrontsSecondJointStartAngle = _twoFrontsSecondStartAngle - dirSign * perBeamRad;
        }

        private void UpdateTwoFrontsSequence()
        {
            int t = LaserTimer;
            int approachStart = LaserTelegraphTicks;
            int jointTelegraphStart = LaserTelegraphTicks + _twoFrontsApproachTicks;
            int jointStart = jointTelegraphStart + LaserTelegraphTicks;

            if (!_twoFrontsApproachSpawned && t >= approachStart)
            {
                Vector2 origin = GetLaserOrigin();
                SpawnLaserRingVfx(origin);
                ClearTwoFrontsBeams();
                float firstRotate = _twoFrontsDirectionSign * _twoFrontsApproachRotateDegrees;
                float secondRotate = -_twoFrontsDirectionSign * _twoFrontsApproachRotateDegrees;
                _twoFrontsFirstBeamId = SpawnRotatingLaser(origin, _twoFrontsFirstStartAngle, firstRotate, _twoFrontsApproachTicks + 1);
                _twoFrontsSecondBeamId = SpawnRotatingLaser(origin, _twoFrontsSecondStartAngle, secondRotate, _twoFrontsApproachTicks + 1);
                _twoFrontsApproachSpawned = true;
            }

            if (!_twoFrontsJointTelegraphSpawned && t >= jointTelegraphStart)
            {
                Vector2 origin = GetLaserOrigin();
                ClearTwoFrontsBeams();
                SpawnTwoFrontsTelegraph(origin, _twoFrontsFirstJointStartAngle, _twoFrontsSecondJointStartAngle);
                _twoFrontsJointTelegraphSpawned = true;
            }

            if (!_twoFrontsJointSpawned && t >= jointStart)
            {
                Vector2 origin = GetLaserOrigin();
                SpawnLaserRingVfx(origin);
                ClearTwoFrontsBeams();
                float jointRotate = _twoFrontsDirectionSign * TwoFrontsJointRotateDegrees;
                int timeLeft = _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks + 1;
                _twoFrontsFirstBeamId = SpawnRotatingLaser(origin, _twoFrontsFirstJointStartAngle, jointRotate, timeLeft);
                _twoFrontsSecondBeamId = SpawnRotatingLaser(origin, _twoFrontsSecondJointStartAngle, jointRotate, timeLeft);
                _twoFrontsJointSpawned = true;
            }
        }

        private void EndTwoFronts()
        {
            ClearTwoFrontsBeams();
            LaserPhase = (int)LaserPhaseState.Cooldown;
            LaserTimer = 0;
            StartLaserOutro();
            NPC.netUpdate = true;
        }

        private void ClearTwoFrontsBeams()
        {
            ClearLaserById(_twoFrontsFirstBeamId);
            ClearLaserById(_twoFrontsSecondBeamId);
            _twoFrontsFirstBeamId = -1;
            _twoFrontsSecondBeamId = -1;
        }

        private static void ClearLaserById(int projectileId)
        {
            if (projectileId < 0 || projectileId >= Main.maxProjectiles)
                return;

            Projectile proj = Main.projectile[projectileId];
            if (proj != null && proj.active)
                proj.Kill();
        }

        private void StartLaserOutro()
        {
            int cycleTicks = LaserAttackFrameCount * LaserAttackFrameTicks;
            int mod = _laserAnimCounter % cycleTicks;
            _laserOutroTicks = mod == 0 ? 0 : cycleTicks - mod;
        }

        private Vector2 GetLaserOrigin()
        {
            return NPC.Center + new Vector2(-5f, NPC.height * LaserOriginOffsetY);
        }

        private static float GetDirectedAngleDelta(float fromAngle, float toAngle, float dirSign)
        {
            float delta = MathHelper.WrapAngle(toAngle - fromAngle);
            if (dirSign > 0f)
            {
                if (delta < 0f)
                    delta += MathHelper.TwoPi;
                return delta;
            }

            if (delta > 0f)
                delta -= MathHelper.TwoPi;
            return -delta;
        }

        private static bool IsAngleWithinSmallerArc(float firstAngle, float secondAngle, float targetAngle)
        {
            float ccw = MathHelper.WrapAngle(firstAngle - secondAngle);
            if (ccw < 0f)
                ccw += MathHelper.TwoPi;

            if (ccw <= MathHelper.Pi)
                return IsAngleWithinArcCCW(secondAngle, firstAngle, targetAngle);

            return IsAngleWithinArcCCW(firstAngle, secondAngle, targetAngle);
        }

        private static bool IsAngleWithinArcCCW(float startAngle, float endAngle, float targetAngle)
        {
            float arc = GetArcCCW(startAngle, endAngle);

            float toTarget = MathHelper.WrapAngle(targetAngle - startAngle);
            if (toTarget < 0f)
                toTarget += MathHelper.TwoPi;

            return toTarget <= arc;
        }

        private static float GetArcCCW(float startAngle, float endAngle)
        {
            float arc = MathHelper.WrapAngle(endAngle - startAngle);
            if (arc < 0f)
                arc += MathHelper.TwoPi;
            return arc;
        }

        private static float GetTwoFrontsDirectionSign(float firstAngle, float secondAngle, float playerAngle)
        {
            if (IsPlayerInClosingArc(firstAngle, secondAngle, playerAngle, -1f))
                return -1f;
            if (IsPlayerInClosingArc(firstAngle, secondAngle, playerAngle, 1f))
                return 1f;
            return -1f;
        }

        private static bool IsPlayerInClosingArc(float firstAngle, float secondAngle, float playerAngle, float dirSign)
        {
            float step = MathHelper.ToRadians(1f);
            float firstStep = firstAngle + dirSign * step;
            float secondStep = secondAngle - dirSign * step;

            float arcFromSecond = GetArcCCW(secondAngle, firstAngle);
            float arcFromSecondStep = GetArcCCW(secondStep, firstStep);
            bool arcFromSecondShrinks = arcFromSecondStep < arcFromSecond;

            if (arcFromSecondShrinks)
                return IsAngleWithinArcCCW(secondAngle, firstAngle, playerAngle);

            return IsAngleWithinArcCCW(firstAngle, secondAngle, playerAngle);
        }

        private void SpawnLaserRingVfx(Vector2 center)
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            int dustCount = 48;
            float radius = NPC.width * 0.5f * NPC.scale;
            for (int i = 0; i < dustCount; i++)
            {
                float angle = MathHelper.TwoPi * (i / (float)dustCount);
                Vector2 unit = angle.ToRotationVector2();
                float jitter = Main.rand.NextFloat(-3f, 3f);
                Vector2 pos = center + unit * (radius + jitter);
                Vector2 vel = unit * Main.rand.NextFloat(0.4f, 1.4f);
                Dust d = Dust.NewDustPerfect(pos, DustID.PurpleTorch, vel, 140, default, 1.25f);
                d.noGravity = true;
            }
        }

        private void TrySummonGrasp()
        {
            if (_summonedGrasp || !_usedBreath || !_usedThreeCut || !_usedTwoFronts)
                return;

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            var grasp = NPC.NewNPCDirect(NPC.GetSource_FromAI(), GetLaserOrigin(),
                ModContent.NPCType<NightmaresNucleusGrasp>());
            grasp.ai[0] = NPC.whoAmI;
            grasp.netUpdate = true;
            _summonedGrasp = true;
        }

        private static float QuantizeToCardinal(float angle)
        {
            float best = 0f;
            float min = float.MaxValue;
            float[] options = { 0f, MathHelper.PiOver2, MathHelper.Pi, MathHelper.Pi + MathHelper.PiOver2 };
            foreach (float opt in options)
            {
                float d = Math.Abs(MathHelper.WrapAngle(angle - opt));
                if (d < min)
                {
                    min = d;
                    best = opt;
                }
            }
            return best;
        }

        private void SpawnLaserBeam(Vector2 origin, float targetAngle, int beamType)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                Vector2.Zero,
                ModContent.ProjectileType<NightmareLaserBeam>(),
                BreathDamage,
                0f);
            proj.ai[0] = targetAngle;
            proj.ai[1] = beamType;
            proj.timeLeft = LaserDurationTicks;
            proj.netUpdate = true;
        }

        private int SpawnRotatingLaser(Vector2 origin, float startAngle, float rotateDegrees, int timeLeft)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return -1;

            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                Vector2.Zero,
                ModContent.ProjectileType<NightmareLaserBeam>(),
                BreathDamage,
                0f);
            proj.ai[0] = startAngle;
            proj.ai[1] = rotateDegrees;
            proj.ai[2] = TwoFrontsRotateSpeedMultiplier;
            proj.timeLeft = Math.Max(2, timeLeft);
            proj.netUpdate = true;
            return proj.whoAmI;
        }

        private void SpawnStaticLaser(Vector2 origin, float angle, int timeLeft)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                Vector2.Zero,
                ModContent.ProjectileType<NightmareLaserBeam>(),
                BreathDamage,
                0f);
            proj.ai[0] = angle;
            proj.ai[1] = NightmareLaserBeam.StaticBeamType;
            proj.timeLeft = Math.Max(2, timeLeft);
            proj.netUpdate = true;
        }

        public override void FindFrame(int frameHeight)
        {
            if (NPC.frame.Width != FrameWidth || NPC.frame.Height != FrameHeight)
            {
                NPC.frame = new Rectangle(0, 0, FrameWidth, FrameHeight);
            }

            NPC.frameCounter++;
            if (NPC.frameCounter >= FrameTicks)
            {
                NPC.frameCounter = 0;
                int frame = NPC.frame.X / FrameWidth;
                frame = (frame + 1) % FrameCount;
                NPC.frame = new Rectangle(frame * FrameWidth, 0, FrameWidth, FrameHeight);
            }
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmareLaserBeam.DrawManualLasers();
            bool laserVisualActive = IsLaserVisualActive;
            Texture2D texture = laserVisualActive
                ? ModContent.Request<Texture2D>(LaserAttackTexturePath).Value
                : TextureAssets.Npc[Type].Value;
            SpriteEffects effects = NPC.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Rectangle sourceRect;
            Vector2 origin;
            if (laserVisualActive)
            {
                int frameWidth = texture.Width / LaserAttackFrameCount;
                int frame = (_laserAnimCounter / LaserAttackFrameTicks) % LaserAttackFrameCount;
                sourceRect = new Rectangle(frameWidth * frame, 0, frameWidth, texture.Height);
                origin = new Vector2(frameWidth, texture.Height) * 0.5f;
            }
            else
            {
                sourceRect = NPC.frame;
                origin = new Vector2(NPC.frame.Width, NPC.frame.Height) * 0.5f;
            }
            float heartbeatOffsetY = GetHeartbeatOffsetY();
            Vector2 drawPos = NPC.Center - screenPos + new Vector2(DrawOffsetX, DrawOffsetY + heartbeatOffsetY);
            Texture2D underTexture = ModContent.Request<Texture2D>(UnderLayerTexturePath).Value;
            Vector2 underOrigin = new Vector2(underTexture.Width, underTexture.Height) * 0.5f;
            Vector2 underPos = NPC.Center - screenPos + new Vector2(UnderLayerOffsetX, UnderLayerOffsetY + heartbeatOffsetY);
            Texture2D eyeBallTexture = ModContent.Request<Texture2D>(EyeBallTexturePath).Value;
            Vector2 eyeBallOrigin = new Vector2(eyeBallTexture.Width, eyeBallTexture.Height) * 0.5f;
            Vector2 eyeBallPos = NPC.Center - screenPos + new Vector2(DrawOffsetX + EyeBallBaseOffsetX, DrawOffsetY + EyeBallBaseOffsetY + heartbeatOffsetY) + EyeBallOffset;
            Texture2D pupilTexture = ModContent.Request<Texture2D>(PupilTexturePath).Value;
            Vector2 pupilOrigin = new Vector2(pupilTexture.Width, pupilTexture.Height) * 0.5f;
            Vector2 pupilPos = NPC.Center - screenPos + new Vector2(DrawOffsetX + PupilBaseOffsetX, DrawOffsetY + PupilBaseOffsetY + heartbeatOffsetY) + PupilOffset;
            spriteBatch.Draw(underTexture, underPos, null, NPC.GetAlpha(drawColor), NPC.rotation, underOrigin, UnderLayerScale * NPC.scale, effects, 0f);
            spriteBatch.Draw(eyeBallTexture, eyeBallPos, null, NPC.GetAlpha(drawColor), NPC.rotation, eyeBallOrigin, NPC.scale, effects, 0f);
            spriteBatch.Draw(pupilTexture, pupilPos, null, NPC.GetAlpha(drawColor), NPC.rotation, pupilOrigin, NPC.scale, effects, 0f);
            spriteBatch.Draw(texture, drawPos, sourceRect, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, effects, 0f);
            return false;
        }

        public override void OnKill()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            LuxcinderWorld.downedNightmaresNucleus = true;

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }
    }
}
