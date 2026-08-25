using Microsoft.Xna.Framework;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion.UI;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    /// <summary>
    /// 石蝎子
    /// </summary>
    [AutoloadBossHead]
    public partial class GolemScorpion : ModNPC
    {
        public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.GolemScorpion;

        // 用户更新的贴图为 41 帧（0~40），新增段落 25~40 对应“天降石碎”技能序列。
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/GolemScorpion/GolemScorpion";



        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = TotalFrameCount;
            NPCID.Sets.DangerDetectRange[Type] = 400;
            NPCID.Sets.ImmuneToAllBuffs[Type] = true; // 免疫任何负面 Buff（以及其它 Buff）：避免被异常控制/DoT 破坏节奏
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            // 出场演出：贴地生成，并“从地底慢慢升起 + 渐显”（比较慢）
            const float riseOffset = 72f; // 像素：起始位置在地表下方的距离（越大越像“从地底出来”）

            GolemScorpionIntroDialogueSystem.RequestIntro(NPC);
            _dialogueLineMask = 0;
            _phaseDialogueLastLifeRatio = GetLifeRatio();
            _phaseDialogueInitialized = true;

            // 演出阶段穿墙，允许从地底穿出
            NPC.noTileCollide = true;

            // 尝试把最终位置对齐到“地表/地面”上方（让演出更稳定，不依赖召唤点是否在空中）
            float targetY = NPC.position.Y;
            try
            {
                int tileX = Utils.Clamp((int)(NPC.Center.X / 16f), 10, Main.maxTilesX - 11);
                int tileY = Utils.Clamp((int)(NPC.Bottom.Y / 16f), 10, Main.maxTilesY - 11);

                int foundSolidY = -1;
                int scanEnd = System.Math.Min(tileY + 220, Main.maxTilesY - 11);
                for (int yy = tileY; yy <= scanEnd; yy++)
                {
                    if (WorldGen.SolidTile(tileX, yy))
                    {
                        foundSolidY = yy;
                        break;
                    }
                }

                if (foundSolidY != -1)
                {
                    float groundTopY = foundSolidY * 16f;
                    targetY = groundTopY - NPC.height;

                    // 若最终矩形仍与实心方块重叠，向上再抬一点，避免演出结束后卡进地面
                    for (int i = 0; i < 40 && Collision.SolidCollision(new Vector2(NPC.position.X, targetY), NPC.width, NPC.height); i++)
                    {
                        targetY -= 16f;
                    }
                }
            }
            catch
            {
                // 极端情况下（边界/异常）保持原始 targetY
            }

            float startY = targetY + riseOffset;

            // 记录起始与目标 Y 到 localAI，避免覆盖 ai 数组
            NPC.localAI[0] = startY;  // startY（地底）
            NPC.localAI[1] = targetY; // targetY（贴地）
            NPC.localAI[2] = 0f;      // OscillationPhase

            // 从地底开始
            NPC.position.Y = startY;

            CurrentState = AIState.Spawning;
            StateTimer = 0f;
            AttackCooldown = 0f;
            ComboCounter = 0;

            _heavySmashPhaseUnlocked = false;
            _orbitShardTargetCount = 0;
            _orbitShardMaintainTicks = 0;
            _rageHealUsed = false;
            _postHealMode = false;
            _baseDefense = NPC.defense;

            _giantBoulderCooldown = 0;
            _mountainScoopCooldown = 0;
            _mountainScoopWaveIndex = 0;
            _giantBoulderSpawnAttempts = 0;
            _giantBoulderLaunched = false;
            _attackPatternPhase = -1;
            _attackPatternIndex = 0;
            _jumpMotionPhase = 0;
            _jumpMotionTicks = 0;
            _overheadPressureTicks = 0;
            _overheadBarrageCooldown = 0;
            _overheadBarrageShotIndex = 0;
            _heavySmashBackHopDebrisFired = false;

            _skyShatterFired = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                _skyShatterCooldown = Main.rand.Next(3 * 60, 6 * 60 + 1);

            NPC.alpha = 255; // 完全透明
            NPC.velocity = Vector2.Zero;

            NPC.netUpdate = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 76;
            NPC.height = 136;
            DrawOffsetY = 34; // 为了适配贴图留白
            ApplyStatsForCurrentDifficulty(numPlayers: 1);
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/GolemScorpionMusic/MegalithGenesis");
            NPC.HitSound = StoneHitSound;
            NPC.DeathSound = SoundID.NPCDeath7;
            NPC.value = 0f;
            NPC.knockBackResist = 0f; // Boss：不吃击退更符合“克眼”定位
            NPC.aiStyle = -1;
            NPC.noGravity = true;       // 蝙蝠飞行，无重力
            NPC.noTileCollide = false;  // 不穿墙
            NPC.hide = true;

            NPC.boss = true;
        }

        // AncientDeepLightPortal 在激活后会通过 PostDrawTiles 重绘整座建筑。
        // 将 Boss 延后到 NPC/弹幕层绘制，既压住建筑，又不会覆盖玩家层。
        public override void DrawBehind(int index)
        {
            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            // 这里不依赖 balance/bossAdjustment（它们的具体含义在不同版本/配置可能变化），
            // 直接按游戏难度给出清晰的“目标属性”，再对联机做温和缩放，方便调参和复现。
            ApplyStatsForCurrentDifficulty(numPlayers);
        }

        private void ApplyStatsForCurrentDifficulty(int numPlayers)
        {
            int lifeMax;
            int damage;
            int defense;

            if (IsLegendaryLikeDifficulty())
            {
                lifeMax = LegendaryLifeMax;
                damage = LegendaryDamage;
                defense = LegendaryDefense;
            }
            else if (Main.masterMode)
            {
                lifeMax = MasterLifeMax;
                damage = MasterDamage;
                defense = MasterDefense;
            }
            else if (Main.expertMode)
            {
                lifeMax = ExpertLifeMax;
                damage = ExpertDamage;
                defense = ExpertDefense;
            }
            else
            {
                lifeMax = ClassicLifeMax;
                damage = ClassicDamage;
                defense = ClassicDefense;
            }

            // 联机血量缩放：温和一点，避免小 Boss 变成“沙包”。
            if (numPlayers > 1)
            {
                float mul = 1f + 0.25f * (numPlayers - 1);
                mul = MathHelper.Clamp(mul, 1f, 2.10f);
                lifeMax = (int)System.MathF.Round(lifeMax * mul);
            }

            NPC.lifeMax = lifeMax;
            NPC.defDamage = damage;
            NPC.damage = System.Math.Max(1, (int)System.MathF.Round(damage * ContactDamageMul));

            defense = (int)System.MathF.Round(defense * DefenseMul) + DefenseBonus;
            NPC.defense = System.Math.Max(0, defense);
            _baseDefense = NPC.defense;
        }

        private static bool IsLegendaryLikeDifficulty()
        {
            // Terraria 的“传奇”一般来自特殊种子（受虐/天顶）叠加大师难度。
            // 这里做一个宽松判断：只要是大师 +（受虐 或 天顶）就视为传奇。
            return Main.masterMode && (Main.getGoodWorld || Main.zenithWorld);
        }

        public override void AI()
        {
            // 确保有目标
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            // TargetClosest cannot produce a valid target after a team wipe or disconnect.
            // Never index Main.player until the target has been validated again.
            if (!NPC.HasValidTarget)
            {
                if (CurrentState == AIState.Dying)
                {
                    AI_Dying();
                    return;
                }

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.EncourageDespawn(30);
                return;
            }

            Player target = Main.player[NPC.target];

            if (CurrentState != AIState.MountainScoopRetreatJump &&
                CurrentState != AIState.MountainScoopWindup &&
                CurrentState != AIState.MountainScoopDig &&
                CurrentState != AIState.MountainScoopRecover)
            {
                _mountainScoopVisualWaveIndex = 0;
            }

            TryTriggerPhaseDialogueLines();

            if (Main.netMode != NetmodeID.Server)
                UpdateBossMusicFade();

            if (Main.netMode != NetmodeID.MultiplayerClient)
                TryInitPhase2();

            if (_baseDefense <= 0)
                _baseDefense = NPC.defense;

            if (Main.netMode != NetmodeID.MultiplayerClient)
                TryUnlockHeavySmashPhaseAndOrbitConfig();

            ApplyDefenseForCurrentPhase();

            if (Main.netMode != NetmodeID.MultiplayerClient)
                MaintainOrbitShards();

            if (Main.netMode != NetmodeID.Server)
                SpawnHeavySmashAuraDust();

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (_overheadBarrageCooldown > 0 && CurrentState != AIState.Dying)
                    _overheadBarrageCooldown--;

                if (UpdateOverheadPressureAndTryStart(target))
                    return;
            }

            // 玩家处于极端高度时快速贴近，作为反高空弹幕之外的脱屏兜底。
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                CurrentState != AIState.Spawning &&
                CurrentState != AIState.Dying &&
                CurrentState != AIState.RageHeal &&
                CurrentState != AIState.HighApproach &&
                target != null && target.active && !target.dead)
            {
                float above = NPC.Center.Y - target.Center.Y;
                if (above >= HighApproachTriggerAbovePixels &&
                    (CurrentState == AIState.Idle ||
                     CurrentState == AIState.Retreating ||
                     CurrentState == AIState.Charging ||
                     CurrentState == AIState.ChargeWindup ||
                     CurrentState == AIState.FrenzyRest))
                {
                    StartHighApproach(target);
                    return;
                }
            }

            if (_burrowStrikeCooldown > 0 && CurrentState != AIState.Dying)
                _burrowStrikeCooldown--;

            if (_unstuckCooldown > 0 && CurrentState != AIState.Dying)
                _unstuckCooldown--;

            if (_phaseWallCooldown > 0 && CurrentState != AIState.Dying)
                _phaseWallCooldown--;

            if (_phaseWallTicks > 0 && CurrentState != AIState.Dying)
                _phaseWallTicks--;

            if (_dashLeapCooldown > 0 && CurrentState != AIState.Dying)
                _dashLeapCooldown--;

            if (_longArcDashCooldown > 0 && CurrentState != AIState.Dying)
                _longArcDashCooldown--;

            if (_skyShatterCooldown > 0 && CurrentState != AIState.Dying)
                _skyShatterCooldown--;

            if (_giantBoulderCooldown > 0 && CurrentState != AIState.Dying)
                _giantBoulderCooldown--;

            if (_heavySmashCooldown > 0 && CurrentState != AIState.Dying)
                _heavySmashCooldown--;

            if (_mountainScoopCooldown > 0 && CurrentState != AIState.Dying)
                _mountainScoopCooldown--;

            if (_offscreenRelocateCooldown > 0 && CurrentState != AIState.Dying)
                _offscreenRelocateCooldown--;

            // 攻击冷却：全局递减（让“拉开—靠近—冲刺”的节奏更规律）
            if (AttackCooldown > 0 && CurrentState != AIState.Dying)
                AttackCooldown--;

            // ≤3%：一次性“吼叫回血”演出（优先级高于 10% 暴走触发）
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                !_rageHealUsed &&
                NPC.life > 0 &&
                NPC.lifeMax > 0 &&
                GetLifeRatio() <= RageHealTriggerLifeRatio &&
                CurrentState != AIState.Spawning &&
                CurrentState != AIState.Dying &&
                CurrentState != AIState.RageHeal)
            {
                StartRageHeal(target);
                return;
            }

            // 10% 暴走触发：血量“到 10%”那一刻只触发一次（服务器/单机权威端）
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                !_rage10Triggered &&
                !_postHealMode &&
                !_rageHealUsed &&
                NPC.life > 0 &&
                NPC.lifeMax > 0)
            {
                float lifeRatio = GetLifeRatio();
                bool above = lifeRatio > RageHopFrenzyTriggerLifeRatio;
                if (_rage10WasAbove && !above)
                {
                    _rage10Triggered = true;

                    // ≤10%：进入“只剩两种攻击”的暴走循环（三连跳 -> 歇息 -> 重击 -> 循环）
                    AttackCooldown = 0;
                    ComboCounter = 0;
                    _heavySmashCooldown = 0;
                    _frenzyRestTotalTicks = 0;

                    StartRageHopChain(target);
                    NPC.netUpdate = true;
                    return;
                }

                _rage10WasAbove = above;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient &&
                CurrentState != AIState.RageHeal &&
                CurrentState != AIState.HighApproach &&
                !IsOverheadBarrageState() &&
                TryHandleOffscreenRelocateOrDespawn())
                return;

            if (Main.netMode != NetmodeID.MultiplayerClient &&
                CurrentState != AIState.RageHeal &&
                CurrentState != AIState.HighApproach &&
                !IsOverheadBarrageState() &&
                TryStartUnstuckBurrowStrike(target))
                return;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (CurrentState != AIState.RageHeal && CurrentState != AIState.HighApproach && !IsOverheadBarrageState())
                    TryStartShortPhaseWall();
            }

            switch (CurrentState)
            {
                case AIState.Spawning:
                    AI_Spawning();
                    break;
                case AIState.Idle:
                    AI_Idle(target);
                    break;
                case AIState.Retreating:
                    AI_Retreating(target);
                    break;
                case AIState.Charging:
                    AI_Charging(target);
                    break;
                case AIState.ChargeWindup:
                    AI_ChargeWindup(target);
                    break;
                case AIState.Dying:
                    AI_Dying();
                    break;
                case AIState.RageHeal:
                    AI_RageHeal(target);
                    break;
                case AIState.BurrowStrikeEnter:
                    AI_BurrowStrikeEnter(target);
                    break;
                case AIState.BurrowStrikeWarning:
                    AI_BurrowStrikeWarning(target);
                    break;
                case AIState.BurrowStrikeEmerge:
                    AI_BurrowStrikeEmerge(target);
                    break;
                case AIState.BurrowStrikeLeap:
                    AI_BurrowStrikeLeap(target);
                    break;
                case AIState.BurrowStrikeRecover:
                    AI_BurrowStrikeRecover(target);
                    break;
                case AIState.DashLeapWindup:
                    AI_DashLeapWindup(target);
                    break;
                case AIState.DashLeap:
                    AI_DashLeap(target);
                    break;
                case AIState.SkyShatter:
                    AI_SkyShatter(target);
                    break;
                case AIState.SkyShatterSlamWindup:
                    AI_SkyShatterSlamWindup(target);
                    break;
                case AIState.SkyShatterSlam:
                    AI_SkyShatterSlam(target);
                    break;
                case AIState.RageHopWindup:
                    AI_RageHopWindup(target);
                    break;
                case AIState.RageHop:
                    AI_RageHop(target);
                    break;
                case AIState.HeavySmashWindup:
                    AI_HeavySmashWindup(target);
                    break;
                case AIState.HeavySmashJump:
                    AI_HeavySmashJump(target);
                    break;
                case AIState.HeavySmashCharge:
                    AI_HeavySmashCharge(target);
                    break;
                case AIState.HeavySmashSlam:
                    AI_HeavySmashSlam(target);
                    break;
                case AIState.FrenzyRest:
                    AI_FrenzyRest(target);
                    break;
                case AIState.LongArcDashWindup:
                    AI_LongArcDashWindup(target);
                    break;
                case AIState.LongArcDash:
                    AI_LongArcDash(target);
                    break;
                case AIState.HighApproach:
                    AI_HighApproach(target);
                    break;
                case AIState.GiantBoulderImpact:
                    AI_GiantBoulderImpact(target);
                    break;
                case AIState.MountainScoopWindup:
                    AI_MountainScoopWindup(target);
                    break;
                case AIState.MountainScoopRetreatJump:
                    AI_MountainScoopRetreatJump(target);
                    break;
                case AIState.MountainScoopDig:
                    AI_MountainScoopDig(target);
                    break;
                case AIState.MountainScoopRecover:
                    AI_MountainScoopRecover(target);
                    break;
                case AIState.OverheadBarrageWindup:
                    AI_OverheadBarrageWindup(target);
                    break;
                case AIState.OverheadBarrageFire:
                    AI_OverheadBarrageFire(target);
                    break;
                case AIState.OverheadBarrageRecover:
                    AI_OverheadBarrageRecover(target);
                    break;
            }

            TryStandOnPlatforms();

            if (Main.netMode != NetmodeID.Server)
                SpawnPhase2AuraDust();

            // 更新朝向（根据水平速度）
            // 注意：死亡演出期间需要锁定朝向，不能跟着颤抖速度左右翻转。
            if (CurrentState == AIState.Dying)
            {
                if (DyingLockedSpriteDirection != 0)
                {
                    NPC.direction = DyingLockedSpriteDirection;
                    NPC.spriteDirection = DyingLockedSpriteDirection;
                }
            }
            else if (CurrentState == AIState.Idle ||
                     CurrentState == AIState.Retreating ||
                     CurrentState == AIState.Charging ||
                     CurrentState == AIState.ChargeWindup ||
                     CurrentState == AIState.DashLeapWindup ||
                     CurrentState == AIState.RageHopWindup ||
                     CurrentState == AIState.HeavySmashJump ||
                     CurrentState == AIState.HeavySmashCharge ||
                     CurrentState == AIState.HeavySmashSlam ||
                     CurrentState == AIState.HeavySmashWindup ||
                     CurrentState == AIState.FrenzyRest ||
                     CurrentState == AIState.RageHeal ||
                     CurrentState == AIState.HighApproach ||
                     CurrentState == AIState.LongArcDashWindup ||
                     CurrentState == AIState.SkyShatter ||
                     CurrentState == AIState.SkyShatterSlamWindup ||
                     CurrentState == AIState.GiantBoulderImpact ||
                     CurrentState == AIState.MountainScoopRetreatJump ||
                     CurrentState == AIState.MountainScoopWindup ||
                     CurrentState == AIState.MountainScoopDig ||
                     CurrentState == AIState.MountainScoopRecover ||
                     CurrentState == AIState.OverheadBarrageWindup ||
                     CurrentState == AIState.OverheadBarrageFire ||
                     CurrentState == AIState.OverheadBarrageRecover)
            {
                // 常规行动：始终面朝玩家，不跟着移动方向“转头”
                int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
                NPC.direction = faceDir;
                NPC.spriteDirection = faceDir;
            }
            else
            {
                if (NPC.velocity.X > 0.1f)
                    NPC.spriteDirection = 1;
                else if (NPC.velocity.X < -0.1f)
                    NPC.spriteDirection = -1;
            }
        }

        private void UpdateBossMusicFade()
        {
            int slot = Music;
            if (slot < 0 || slot >= Main.musicFade.Length)
                return;

            if (!_musicFadeInitialized)
            {
                _musicFadeInitialized = true;
                _musicFadeInTimer = 0;
                _musicFadeOutTimer = 0;
                _musicFadingOut = false;
            }

            bool shouldFadeOut = NPC.timeLeft <= BossMusicFadeOutTicks;
            if (shouldFadeOut && !_musicFadingOut)
            {
                _musicFadingOut = true;
                _musicFadeOutTimer = 0;
            }

            float fade;
            if (_musicFadingOut)
            {
                _musicFadeOutTimer++;
                float t = MathHelper.Clamp(_musicFadeOutTimer / (float)System.Math.Max(1, BossMusicFadeOutTicks), 0f, 1f);
                float ease = t * t * (3f - 2f * t);
                fade = 1f - ease;
            }
            else
            {
                _musicFadeInTimer++;
                float t = MathHelper.Clamp(_musicFadeInTimer / (float)System.Math.Max(1, BossMusicFadeInTicks), 0f, 1f);
                float ease = t * t * (3f - 2f * t);
                fade = ease;
            }

            if (Main.musicFade[slot] > fade)
                Main.musicFade[slot] = fade;
        }

        private bool TryStartUnstuckBurrowStrike(Player target)
        {
            if (target == null || !target.active)
            {
                _unstuckTicks = 0;
                _unstuckSolidTicks = 0;
                _unstuckHasPrevCenter = false;
                return false;
            }

            if (_unstuckCooldown > 0)
                return false;

            if (CurrentState == AIState.GiantBoulderImpact)
                return false;

            if (CurrentState == AIState.Spawning ||
                CurrentState == AIState.Dying ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.BurrowStrikeLeap ||
                CurrentState == AIState.BurrowStrikeRecover ||
                CurrentState == AIState.DashLeapWindup ||
                CurrentState == AIState.DashLeap ||
                CurrentState == AIState.HeavySmashJump ||
                CurrentState == AIState.HeavySmashCharge ||
                CurrentState == AIState.HeavySmashSlam ||
                CurrentState == AIState.HeavySmashWindup ||
                CurrentState == AIState.FrenzyRest ||
                CurrentState == AIState.LongArcDashWindup ||
                CurrentState == AIState.LongArcDash ||
                CurrentState == AIState.SkyShatter ||
                CurrentState == AIState.SkyShatterSlamWindup ||
                CurrentState == AIState.SkyShatterSlam ||
                CurrentState == AIState.RageHopWindup ||
                CurrentState == AIState.RageHop)
            {
                _unstuckTicks = 0;
                _unstuckSolidTicks = 0;
                _unstuckHasPrevCenter = false;
                return false;
            }

            bool solid = Collision.SolidCollision(NPC.position, NPC.width, NPC.height);
            _unstuckSolidTicks = solid ? _unstuckSolidTicks + 1 : 0;

            Vector2 c = NPC.Center;
            Vector2 prev = _unstuckHasPrevCenter ? new Vector2(_unstuckPrevCenterX, _unstuckPrevCenterY) : c;
            _unstuckPrevCenterX = c.X;
            _unstuckPrevCenterY = c.Y;
            _unstuckHasPrevCenter = true;

            float movedSq = Vector2.DistanceSquared(c, prev);
            bool tryingToMove = NPC.velocity.LengthSquared() >= UnstuckVelocityThreshold * UnstuckVelocityThreshold;
            bool barelyMoved = movedSq <= UnstuckMoveThreshold * UnstuckMoveThreshold;
            bool hitTile = NPC.collideX || NPC.collideY;
            bool softTrying = NPC.velocity.LengthSquared() >= 0.35f * 0.35f;
            bool stuckSignal =
                _unstuckSolidTicks >= UnstuckSolidCollisionTicks ||
                (barelyMoved && (tryingToMove || (hitTile && softTrying)));

            _unstuckTicks = stuckSignal ? _unstuckTicks + 1 : 0;
            if (_unstuckTicks < UnstuckDetectTicks)
                return false;

            _unstuckTicks = 0;
            _unstuckSolidTicks = 0;
            _unstuckHasPrevCenter = false;
            _unstuckCooldown = UnstuckCooldownTicks;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            StartBurrowStrike(target);
            return CurrentState == AIState.BurrowStrikeEnter;
        }

        private static float GetOneScreenRadiusPixels()
        {
            if (Main.dedServ)
                return DedicatedServerOneScreenRadiusPixels;

            float zoom = Main.GameViewMatrix.Zoom.X;
            if (zoom < 0.35f)
                zoom = 0.35f;
            else if (zoom > 2.75f)
                zoom = 2.75f;

            float w = Main.screenWidth / zoom;
            float h = Main.screenHeight / zoom;
            float diag = System.MathF.Sqrt(w * w + h * h);

            // 用“略大于半对角线”近似“一屏外”（避免边缘刚出屏就触发）
            return diag * 0.55f;
        }

        private static void GetApproxViewHalfExtentsPixels(out float halfW, out float halfH)
        {
            // 服务端没有“屏幕”的概念：用一个稳定的近似值，保证尾杀不会跑得离玩家太远。
            if (Main.dedServ || Main.netMode == NetmodeID.Server)
            {
                halfW = 640f;
                halfH = 360f;
                return;
            }

            float zoom = Main.GameViewMatrix.Zoom.X;
            if (zoom < 0.35f)
                zoom = 0.35f;
            else if (zoom > 2.75f)
                zoom = 2.75f;

            halfW = (Main.screenWidth / zoom) * 0.5f;
            halfH = (Main.screenHeight / zoom) * 0.5f;
            if (halfW < 320f) halfW = 320f;
            if (halfH < 240f) halfH = 240f;
        }

        private void TryStartShortPhaseWall()
        {
            if (CurrentState == AIState.GiantBoulderImpact)
                return;

            if (_phaseWallTicks > 0 || _phaseWallCooldown > 0)
                return;

            if (CurrentState == AIState.Spawning ||
                CurrentState == AIState.Dying ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.BurrowStrikeLeap ||
                CurrentState == AIState.BurrowStrikeRecover ||
                CurrentState == AIState.DashLeapWindup ||
                CurrentState == AIState.DashLeap ||
                CurrentState == AIState.HeavySmashJump ||
                CurrentState == AIState.HeavySmashCharge ||
                CurrentState == AIState.HeavySmashSlam ||
                CurrentState == AIState.HeavySmashWindup ||
                CurrentState == AIState.FrenzyRest ||
                CurrentState == AIState.LongArcDashWindup ||
                CurrentState == AIState.LongArcDash ||
                CurrentState == AIState.SkyShatter ||
                CurrentState == AIState.SkyShatterSlamWindup ||
                CurrentState == AIState.SkyShatterSlam ||
                CurrentState == AIState.RageHopWindup ||
                CurrentState == AIState.RageHop)
            {
                return;
            }

            // 必须是“想移动却被实心方块挡住”的语义：优先使用 collideX 作为信号，避免每 tick 扫 tiles。
            if (!NPC.collideX && System.Math.Abs(NPC.velocity.X) < PhaseWallMinSpeedToTrigger)
                return;

            int dir = NPC.direction;
            if (System.Math.Abs(NPC.velocity.X) > 0.15f)
                dir = NPC.velocity.X > 0f ? 1 : -1;
            if (dir == 0)
                dir = NPC.spriteDirection == 0 ? 1 : NPC.spriteDirection;

            float checkW = PhaseWallAheadCheckWidth;
            float checkH = System.MathF.Max(12f, NPC.height * PhaseWallAheadCheckHeightMul);
            Vector2 checkCenter = NPC.Center + new Vector2(dir * (NPC.width * 0.5f + checkW * 0.5f + 6f), 0f);
            Vector2 checkPos = checkCenter - new Vector2(checkW * 0.5f, checkH * 0.5f);
            bool solidAhead = Collision.SolidCollision(checkPos, (int)checkW, (int)checkH);
            if (!solidAhead)
                return;

            _phaseWallTicks = PhaseWallDurationTicks;
            _phaseWallCooldown = PhaseWallCooldownTicks;
            NPC.netUpdate = true;
        }

        private bool TryHandleOffscreenRelocateOrDespawn()
        {
            if (CurrentState == AIState.GiantBoulderImpact)
            {
                _tooFarTicks = 0;
                return false;
            }

            if (CurrentState == AIState.Spawning ||
                CurrentState == AIState.Dying ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.BurrowStrikeLeap ||
                CurrentState == AIState.BurrowStrikeRecover ||
                CurrentState == AIState.DashLeapWindup ||
                CurrentState == AIState.DashLeap ||
                CurrentState == AIState.HeavySmashJump ||
                CurrentState == AIState.HeavySmashCharge ||
                CurrentState == AIState.HeavySmashSlam ||
                CurrentState == AIState.HeavySmashWindup ||
                CurrentState == AIState.SkyShatter ||
                CurrentState == AIState.SkyShatterSlamWindup ||
                CurrentState == AIState.SkyShatterSlam ||
                CurrentState == AIState.RageHopWindup ||
                CurrentState == AIState.RageHop)
            {
                _tooFarTicks = 0;
                return false;
            }

            Player closest = null;
            float minDistSq = float.MaxValue;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p == null || !p.active || p.dead)
                    continue;

                float d2 = Vector2.DistanceSquared(NPC.Center, p.Center);
                if (d2 < minDistSq)
                {
                    minDistSq = d2;
                    closest = p;
                }
            }

            if (closest == null)
            {
                _tooFarTicks++;
                if (_tooFarTicks >= 60)
                {
                    NPC.noTileCollide = true;
                    NPC.dontTakeDamage = true;
                    NPC.damage = 0;
                    NPC.alpha = System.Math.Min(255, NPC.alpha + 18);
                    NPC.timeLeft = System.Math.Min(NPC.timeLeft, 45);
                    NPC.netUpdate = true;
                    return true;
                }

                return false;
            }

            float oneScreen = GetOneScreenRadiusPixels();
            float dist = System.MathF.Sqrt(minDistSq);
            float offscreen = oneScreen * OffscreenRelocateTriggerScreens;
            float tooFar = oneScreen * TooFarDespawnScreens;

            if (dist >= tooFar)
                _tooFarTicks++;
            else
                _tooFarTicks = 0;

            if (_tooFarTicks >= TooFarDespawnDelayTicks)
            {
                NPC.noTileCollide = true;
                NPC.dontTakeDamage = true;
                NPC.damage = 0;
                NPC.velocity *= 0.96f;
                // “钻地消失”的方向感：向下沉
                NPC.velocity += new Vector2(0f, 0.25f);
                NPC.alpha = System.Math.Min(255, NPC.alpha + 12);
                NPC.timeLeft = System.Math.Min(NPC.timeLeft, 45);
                NPC.netUpdate = true;
                return true;
            }

            // 太远了就别追击钻地了：按照“撤退消失”处理
            if (dist >= tooFar)
                return false;

            if (_offscreenRelocateCooldown > 0)
                return false;

            if (dist < offscreen)
                return false;

            // 跑出一屏：直接钻地，快速跟进到玩家附近（不带攻击抛物线）
            StartBurrowRelocate(closest);
            _offscreenRelocateCooldown = OffscreenRelocateCooldownTicks;
            return CurrentState == AIState.BurrowStrikeEnter;
        }

        /// <summary>
        /// 出生状态 AI - 播放出生动画后进入待机
        /// </summary>
        private void AI_Spawning()
        {
            // 出场演出期不造成伤害：避免刷在玩家附近时出现“透明期贴脸刮伤”的不公平体验。
            NPC.damage = 0;
            NPC.dontTakeDamage = true;
            NPC.noGravity = true;

            // 使用 localAI 存储的起始/目标 Y，实现从下方向上升和透明度渐变
            float totalTicks = SpawnFrameCount * SpawnAnimSpeed;
            StateTimer++;
            float t = MathHelper.Clamp(StateTimer / totalTicks, 0f, 1f);
            // 平滑插值（缓出）
            float smooth = 1f - (1f - t) * (1f - t);

            float startY = NPC.localAI[0];
            float targetY = NPC.localAI[1];
            NPC.position.Y = MathHelper.Lerp(startY, targetY, smooth);

            // alpha 从 255 变到 0
            NPC.alpha = (int)MathHelper.Lerp(255f, 0f, smooth);

            // 石尘：开场覆盖范围扩大（3~5 倍），更“广阔”地从地表弥散出来
            if (Main.netMode != NetmodeID.Server)
            {
                float strength = 1f - t;

                // 以前：横向范围 ~0.55*NPC.width；现在扩大 3~5 倍并加入随机系数
                float spreadMul = Main.rand.NextFloat(3f, 5f);
                float spreadX = NPC.width * 0.55f * spreadMul;

                // 以前：最多 ~8 粒；现在提升密度但仍随强度衰减，避免太离谱
                int count = (int)(8 + 26 * strength);

                for (int i = 0; i < count; i++)
                {
                    // 粒子从“地表”往上喷（使用 localAI[1] 记录的 targetY 对齐地面），避免粒子在地底生成
                    Vector2 surfaceBase = new Vector2(NPC.Center.X, NPC.localAI[1] + NPC.height);

                    // 宽范围覆盖：横向大幅扩散 + 少量纵向扰动
                    Vector2 spawnPos = surfaceBase + new Vector2(Main.rand.NextFloat(-spreadX, spreadX), Main.rand.NextFloat(-10f, 10f));

                    // 上喷速度也略扩大：中心更强，边缘更散
                    float edge = System.Math.Abs(spawnPos.X - surfaceBase.X) / System.Math.Max(1f, spreadX);
                    float edgeFactor = 1f - MathHelper.Clamp(edge, 0f, 1f) * 0.45f;

                    Vector2 vel = new Vector2(Main.rand.NextFloat(-2.0f, 2.0f), Main.rand.NextFloat(-3.8f, -1.0f))
                        * (0.9f + 0.9f * strength)
                        * edgeFactor;

                    int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 150, newColor: default, Scale: 1.15f + 0.75f * strength);
                    Main.dust[d].noGravity = true;
                    Main.dust[d].fadeIn = 0.9f;

                    // 额外烟雾：更频繁一点，增强“尘雾”感觉
                    if (Main.rand.NextBool(2))
                    {
                        int s = Dust.NewDust(spawnPos, 6, 6, DustID.Smoke, vel.X * 0.60f, vel.Y * 0.55f, Alpha: 200, newColor: default, Scale: 1.0f + 0.8f * strength);
                        Main.dust[s].noGravity = true;
                    }
                }

                // 偶尔发出一点低沉的石裂声
                if (StateTimer % 24f == 0f)
                {
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.25f, Pitch = -0.35f }, NPC.Center);
                }
            }

            if (t >= 1f)
            {
                NPC.noTileCollide = false;
                NPC.dontTakeDamage = false;
                NPC.damage = GetContactDamage();

                CurrentState = AIState.Idle;
                StateTimer = 0f;
                NPC.alpha = 0;
                NPC.netUpdate = true;
            }
        }

        /// <summary>
        /// 待机状态 AI - 更柔和的“蝙蝠式”追踪（不瞬间拐弯/加速）。
        /// </summary>
        private void AI_Idle(Player target)
        {
            EnsureNormalCombatPhysics();

            StateTimer++;
            OscillationPhase += 0.05f; // 振荡相位递增

            float speedMul = GetSpeedMultiplier();
            BossFlightProfile idleMotion = ScaleMotionProfile(IdleMotion, speedMul);

            float distance = Vector2.Distance(target.Center, NPC.Center);

            // 回血后直到死亡：固定循环（重击 -> 1~2 小跳 -> 可选天降石碎 -> 歇息），不再触发其它技能/暴走连跳
            if (Main.netMode != NetmodeID.MultiplayerClient && _postHealMode)
            {
                StartHeavySmashFrenzy(target);
                return;
            }

            // ≤10%：只剩两种攻击方式（三连跳 -> 歇息 -> 重击 -> 循环）
            if (Main.netMode != NetmodeID.MultiplayerClient && IsFrenzy10Active())
            {
                StartRageHopChain(target);
                return;
            }

            if (RunAttackDirector(target, distance, idleMotion))
                return;
        }

        private Vector2 GetIdleMotionTarget(Player target, float distance, bool preferApproach)
        {
            Vector2 fallbackDirection = new Vector2(NPC.direction == 0 ? 1 : NPC.direction, 0f);
            Vector2 away = (NPC.Center - target.Center).SafeNormalize(fallbackDirection);
            float desiredRange = preferApproach
                ? ChargeApproachRange
                : distance > IdleSpacingMaxRange
                    ? IdleSpacingMaxRange
                : distance < IdleSpacingMinRange
                    ? IdleSpacingMinRange
                    : (IdleSpacingMinRange + IdleSpacingMaxRange) * 0.5f;

            Vector2 targetPosition = target.Center + away * desiredRange;
            targetPosition.Y += (float)System.Math.Sin(OscillationPhase) * VerticalOscillation * 18f;
            return targetPosition;
        }

        private static BossFlightProfile ScaleMotionProfile(in BossFlightProfile profile, float multiplier)
        {
            float scale = System.Math.Max(0.1f, multiplier);
            return new BossFlightProfile(
                profile.MaxSpeed * scale,
                profile.Acceleration * scale,
                profile.Braking * scale,
                profile.TurningAcceleration * scale,
                profile.ArrivalRadius,
                profile.TargetLeadTicks,
                profile.LateralGrip);
        }

        private void StartChargeWindup(Player target)
        {
            // 预先锁定冲刺方向与贯穿终点：前摇期间不再“临时改主意”，动作更柔和也更可读
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                _chargeDirX = dir.X;
                _chargeDirY = dir.Y;

                Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                _chargeAimX = aim.X;
                _chargeAimY = aim.Y;
            }

            CurrentState = AIState.ChargeWindup;
            StateTimer = 0f;

            Vector2 dirCached = new Vector2(_chargeDirX, _chargeDirY);
            if (dirCached.LengthSquared() < 0.001f)
                dirCached = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            dirCached = dirCached.SafeNormalize(Vector2.UnitX);

            // 轻微后坐 + 压低惯性，避免“瞬切开冲”
            BossMotion.Brake(NPC, 0.20f, 0.82f);
            NPC.velocity += -dirCached * 0.10f;
            NPC.netUpdate = true;
        }

        private void BeginCharge(Player target)
            => BeginChargeInternal(target, recomputeAimOnServer: true);

        private void BeginChargeInternal(Player target, bool recomputeAimOnServer)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && recomputeAimOnServer)
            {
                Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                _chargeDirX = dir.X;
                _chargeDirY = dir.Y;

                Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                _chargeAimX = aim.X;
                _chargeAimY = aim.Y;
            }
            else if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
                if (dir.LengthSquared() < 0.001f)
                {
                    dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                    _chargeDirX = dir.X;
                    _chargeDirY = dir.Y;

                    Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                    _chargeAimX = aim.X;
                    _chargeAimY = aim.Y;
                }
            }

            CurrentState = AIState.Charging;
            StateTimer = 0f;

            Vector2 chargeDir = new Vector2(_chargeDirX, _chargeDirY);
            if (chargeDir.LengthSquared() < 0.001f)
                chargeDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

            BossMotion.LaunchDash(
                NPC,
                chargeDir,
                ChargeSpeed * 0.35f * GetSpeedMultiplier(),
                inheritedVelocityRatio: 0.05f);
            NPC.netUpdate = true;
        }

        public override void FindFrame(int frameHeight)
        {
            int frameIndex;

            switch (CurrentState)
            {
                case AIState.Spawning:
                    // 出生动画
                    int spawnFrame = (int)(StateTimer / SpawnAnimSpeed);
                    frameIndex = SpawnFrameStart + System.Math.Clamp(spawnFrame, 0, SpawnFrameCount - 1);
                    break;

                case AIState.Idle:
                case AIState.Retreating:
                case AIState.FrenzyRest:
                case AIState.HighApproach:
                    // 待机/后撤都用待机动画（更自然）
                    NPC.frameCounter++;
                    if (NPC.frameCounter >= IdleAnimSpeed)
                    {
                        NPC.frameCounter = 0;
                    }
                    int idleFrame = (int)(StateTimer / IdleAnimSpeed) % IdleFrameCount;
                    frameIndex = IdleFrameStart + idleFrame;
                    break;

                case AIState.SkyShatter:
                    {
                        int f = (int)(StateTimer / SkyShatterAnimSpeed);
                        f = System.Math.Clamp(f, 0, SkyShatterFrameCount - 1);
                        frameIndex = SkyShatterFrameStart + f;
                    }
                    break;

                case AIState.Dying:
                    {
                        // 尾杀：使用“天降碎石”序列帧循环播放（更有“怒意/崩坏”感）
                        int f = (int)(StateTimer / SkyShatterAnimSpeed) % SkyShatterFrameCount;
                        frameIndex = SkyShatterFrameStart + f;
                    }
                    break;

                case AIState.RageHeal:
                    {
                        // 3% 一次性回血演出：也用“天降碎石”序列帧循环（作为回魂/崩坏感的视觉承载）
                        int f = (int)(StateTimer / SkyShatterAnimSpeed) % SkyShatterFrameCount;
                        frameIndex = SkyShatterFrameStart + f;
                    }
                    break;

                case AIState.ChargeWindup:
                case AIState.Charging:
                case AIState.BurrowStrikeEnter:
                case AIState.BurrowStrikeWarning:
                case AIState.BurrowStrikeEmerge:
                case AIState.BurrowStrikeLeap:
                case AIState.BurrowStrikeRecover:
                case AIState.DashLeapWindup:
                case AIState.DashLeap:
                case AIState.SkyShatterSlamWindup:
                case AIState.SkyShatterSlam:
                case AIState.RageHopWindup:
                case AIState.RageHop:
                case AIState.HeavySmashJump:
                case AIState.HeavySmashCharge:
                case AIState.HeavySmashSlam:
                case AIState.HeavySmashWindup:
                case AIState.LongArcDashWindup:
                case AIState.LongArcDash:
                case AIState.GiantBoulderImpact:
                case AIState.MountainScoopRetreatJump:
                case AIState.MountainScoopWindup:
                case AIState.MountainScoopDig:
                case AIState.MountainScoopRecover:
                case AIState.OverheadBarrageWindup:
                case AIState.OverheadBarrageFire:
                case AIState.OverheadBarrageRecover:
                    // 攻击类状态可能持续更久：攻击动画循环播放，避免卡在最后一帧
                    int attackFrame = (int)(StateTimer / AttackAnimSpeed) % AttackFrameCount;
                    frameIndex = AttackFrameStart + attackFrame;
                    break;

                default:
                    frameIndex = IdleFrameStart;
                    break;
            }

            NPC.frame.Y = frameIndex * frameHeight;
        }

        private void AI_Retreating(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 away = NPC.Center - target.Center;
            if (away.LengthSquared() < 0.001f)
                away = new Vector2(NPC.Center.X >= target.Center.X ? 1f : -1f, 0f);

            float rampT = MathHelper.Clamp(StateTimer / RetreatSteerInTicks, 0f, 1f);
            float ease = rampT * rampT * (3f - 2f * rampT);
            float retreatDistance = MathHelper.Lerp(72f, RetreatSpeed * RetreatDurationTicks, ease);
            Vector2 retreatTarget = NPC.Center + away.SafeNormalize(Vector2.UnitX) * retreatDistance;
            BossFlightProfile retreatMotion = ScaleMotionProfile(RetreatMotion, GetSpeedMultiplier());
            BossMotion.Arrive(NPC, retreatTarget, target.velocity * 0.25f, retreatMotion);
            BossMotion.UpdateBank(NPC, retreatMotion.MaxSpeed, 0.15f, 0.16f);

            if (StateTimer >= RetreatDurationTicks)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0;

                NPC.netUpdate = true;
            }
        }

        private void AI_ChargeWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
            if (dir.LengthSquared() < 0.001f)
                dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            dir = dir.SafeNormalize(Vector2.UnitX);

            float t = MathHelper.Clamp(StateTimer / ChargeWindupTicks, 0f, 1f);
            float ease = t * t * (3f - 2f * t);

            float damp = MathHelper.Lerp(0.82f, 0.92f, ease);
            NPC.velocity *= damp;
            NPC.velocity += (-dir) * MathHelper.Lerp(0.10f, 0f, ease);
            NPC.velocity *= GeneralDamping;

            if (Main.netMode != NetmodeID.Server)
            {
                if (StateTimer == 1f)
                    SoundEngine.PlaySound(SoundID.Item36 with { Volume = 0.32f, Pitch = -0.20f }, NPC.Center);

                if (StateTimer % 4f == 0f)
                {
                    Vector2 basePos = NPC.Bottom + new Vector2(Main.rand.NextFloat(-NPC.width * 0.35f, NPC.width * 0.35f), Main.rand.NextFloat(-10f, 2f));
                    Vector2 vel =
                        -dir.RotatedByRandom(0.45f) * Main.rand.NextFloat(0.8f, 2.0f) +
                        new Vector2(0f, Main.rand.NextFloat(-1.4f, -0.2f));
                    int d = Dust.NewDust(basePos, 6, 6, DustID.Smoke, vel.X, vel.Y, Alpha: 150, newColor: default, Scale: Main.rand.NextFloat(1.0f, 1.35f));
                    Main.dust[d].noGravity = true;
                    Main.dust[d].fadeIn = 1.05f;
                }
            }

            if (StateTimer < ChargeWindupTicks)
                return;

            BeginChargeInternal(target, recomputeAimOnServer: false);
        }

        private void AI_Charging(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
            if (dir.LengthSquared() < 0.001f)
                dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

            dir = dir.SafeNormalize(Vector2.UnitX);
            float accelT = MathHelper.Clamp(StateTimer / ChargeAccelTicks, 0f, 1f);
            float accelEase = accelT * accelT * (3f - 2f * accelT);
            float speed = MathHelper.Lerp(ChargeSpeed * 0.35f, ChargeSpeed, accelEase) * GetSpeedMultiplier();
            BossMotion.MaintainDash(
                NPC,
                dir,
                speed,
                ChargeMotion.Acceleration * GetSpeedMultiplier(),
                drag: 0.995f);
            BossMotion.UpdateBank(NPC, System.Math.Max(ChargeMotion.MaxSpeed, speed), 0.18f, 0.20f);

            Vector2 aim = new Vector2(_chargeAimX, _chargeAimY);
            float remainingAlong = Vector2.Dot(aim - NPC.Center, dir);

            if (remainingAlong <= 0f || StateTimer >= ChargeMaxTicks)
            {
                CurrentState = AIState.Retreating;
                StateTimer = 0;
                AttackCooldown = ChargeCooldownTicks;
                ComboCounter = 0;
                NPC.netUpdate = true;
            }
        }

        private void StartHighApproach(Player target)
        {
            CurrentState = AIState.HighApproach;
            StateTimer = 0f;
            AttackCooldown = System.Math.Max(AttackCooldown, 30f);
            ComboCounter = 0;

            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private void AI_HighApproach(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            if (target == null || !target.active || target.dead)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0f;
                NPC.netUpdate = true;
                return;
            }

            // 追击只是“贴近”，不是攻击：避免瞬间贴脸造成不讲理的接触伤害
            NPC.damage = 0;

            // 快速飞行：允许短时间穿墙，避免被建筑/平台塔卡住
            NPC.noTileCollide = true;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (faceDir == 0) faceDir = 1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            Vector2 desired = target.Center + new Vector2(-faceDir * HighApproachOffsetX, HighApproachOffsetY);
            Vector2 to = desired - NPC.Center;
            float dist = to.Length();

            float speedMul = GetSpeedMultiplier();
            float speed = HighApproachBaseSpeed * speedMul;
            if (dist > 820f)
                speed *= 1.15f;
            else if (dist < 260f)
                speed *= 0.85f;

            BossFlightProfile approachMotion = ScaleMotionProfile(HighApproachMotion, speedMul);
            BossMotion.Arrive(NPC, desired, target.velocity, approachMotion);
            if (speed > approachMotion.MaxSpeed)
                BossMotion.MaintainDash(NPC, to, speed, approachMotion.TurningAcceleration, drag: 0.995f);
            BossMotion.UpdateBank(NPC, speed, 0.16f, 0.12f);

            float above = NPC.Center.Y - target.Center.Y;
            bool reached = dist <= HighApproachStopDistance || above < HighApproachTriggerAbovePixels * 0.55f;
            if (reached || StateTimer >= HighApproachMaxTicks)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0f;
                NPC.noTileCollide = _phaseWallTicks > 0;
                NPC.netUpdate = true;
            }
        }

    }
}
