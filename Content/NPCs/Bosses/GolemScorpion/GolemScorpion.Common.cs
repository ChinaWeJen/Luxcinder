using System.Collections.Generic;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 通用：地表探测、物理/碰撞、粒子与环绕弹幕。
    public partial class GolemScorpion : ModNPC
    {
        private bool TryFindSurfaceTopY(
            float worldX,
            float hintWorldY,
            out float surfaceWorldX,
            out float surfaceTopY,
            out float emergeTargetY,
            int maxScanTiles = 420)
        {
            surfaceWorldX = 0f;
            surfaceTopY = 0f;
            emergeTargetY = 0f;

            int tileX = Utils.Clamp((int)(worldX / 16f), 10, Main.maxTilesX - 11);
            int tileY = Utils.Clamp((int)(hintWorldY / 16f), 10, Main.maxTilesY - 11);

            int foundSolidY = -1;
            float foundTopY = 0f;
            int scanEnd = System.Math.Min(tileY + System.Math.Max(1, maxScanTiles), Main.maxTilesY - 11);
            for (int yy = tileY; yy <= scanEnd; yy++)
            {
                Tile tile = Framing.GetTileSafely(tileX, yy);
                if (!tile.HasTile || tile.IsActuated)
                    continue;

                ushort type = tile.TileType;
                bool isPlatform = Main.tileSolidTop[type] && !Main.tileSolid[type];
                bool isSolidOrSlope = WorldGen.SolidOrSlopedTile(tileX, yy);

                if (!isSolidOrSlope && !isPlatform)
                    continue;

                // 平台（solidTop）只接受“平的顶面”，避免锤成斜坡/半砖后出现奇怪的站立点。
                if (isPlatform)
                {
                    if (tile.Slope != SlopeType.Solid || tile.IsHalfBlock)
                        continue;
                    foundSolidY = yy;
                    foundTopY = yy * 16f;
                    break;
                }

                foundSolidY = yy;
                foundTopY = yy * 16f + (tile.IsHalfBlock ? 8f : 0f);
                break;
            }

            if (foundSolidY == -1)
                return false;

            surfaceWorldX = tileX * 16f + 8f;
            surfaceTopY = foundTopY;
            emergeTargetY = surfaceTopY - NPC.height;

            Vector2 pos = new Vector2(surfaceWorldX - NPC.width * 0.5f, emergeTargetY);
            for (int i = 0; i < 60 && Collision.SolidCollision(pos, NPC.width, NPC.height); i++)
            {
                pos.Y -= 16f;
                emergeTargetY -= 16f;
            }

            return !Collision.SolidCollision(pos, NPC.width, NPC.height);
        }

        private void EnsureNormalCombatPhysics()
        {
            if (CurrentState == AIState.Spawning || CurrentState == AIState.Dying)
                return;

            NPC.dontTakeDamage = false;
            NPC.damage = GetContactDamage(CurrentState switch
            {
                AIState.ChargeWindup or AIState.DashLeapWindup or AIState.RageHopWindup or
                    AIState.LongArcDashWindup or AIState.SkyShatter or AIState.SkyShatterSlamWindup
                    => WindupContactDamageMul,
                AIState.Retreating or AIState.BurrowStrikeRecover or AIState.FrenzyRest or AIState.HighApproach
                    => RecoveryContactDamageMul,
                AIState.Charging => ChargeContactDamageMul,
                AIState.DashLeap or AIState.RageHop => LeapContactDamageMul,
                AIState.LongArcDash => LongArcDashContactDamageMul,
                AIState.SkyShatterSlam or AIState.HeavySmashSlam => SlamContactDamageMul,
                _ => ContactDamageMul
            });
            NPC.noGravity = true;
            // “短时间穿墙”只用于避免被地形卡死；由计时器统一控制，避免到处散落 noTileCollide 逻辑。
            NPC.noTileCollide = _phaseWallTicks > 0;
            NPC.alpha = 0;

            // 旋转：只在“常规飞行/走位”状态里缓慢回正，避免打断跳跃技能里用于表现物理感的倾斜。
            if (CurrentState == AIState.Idle ||
                CurrentState == AIState.Retreating ||
                CurrentState == AIState.ChargeWindup ||
                CurrentState == AIState.Charging ||
                CurrentState == AIState.HighApproach ||
                CurrentState == AIState.FrenzyRest)
            {
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.18f);
                if (System.Math.Abs(NPC.rotation) < 0.001f)
                    NPC.rotation = 0f;
            }
        }

        private void SpawnPhase2AuraDust()
        {
            if (!IsPhase2Active)
                return;

            if (CurrentState == AIState.Dying ||
                CurrentState == AIState.Spawning ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.RageHeal)
            {
                return;
            }

            if (Main.rand.NextBool(3))
            {
                Vector2 p = NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.45f, NPC.height * 0.45f);
                Vector2 v = (p - NPC.Center).SafeNormalize(Vector2.UnitX) * Main.rand.NextFloat(0.6f, 1.8f);
                int d = Dust.NewDust(p, 4, 4, DustID.Stone, v.X, v.Y, Alpha: 170, newColor: default, Scale: Main.rand.NextFloat(0.75f, 1.05f));
                Main.dust[d].noGravity = true;
            }
        }

        private void SpawnHeavySmashAuraDust()
        {
            if (!IsHeavySmashPhaseActive())
                return;

            if (CurrentState == AIState.Dying ||
                CurrentState == AIState.Spawning ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.RageHeal)
            {
                return;
            }

            int count = _postHealMode ? 4 : 3;
            float baseR = System.MathF.Max(NPC.width, NPC.height) * (_postHealMode ? 0.58f : 0.52f);
            float thick = _postHealMode ? 22f : 16f;

            for (int i = 0; i < count; i++)
            {
                float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
                float r = baseR + Main.rand.NextFloat(-thick, thick);
                Vector2 pos = NPC.Center + ang.ToRotationVector2() * r;

                // “厚厚的一圈”：给一点切向速度，像在绕 Boss 转
                Vector2 tangential = ang.ToRotationVector2().RotatedBy(MathHelper.PiOver2);
                Vector2 vel = tangential * Main.rand.NextFloat(0.8f, 2.2f) + Main.rand.NextVector2Circular(0.35f, 0.35f);
                int d = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 165, newColor: default, Scale: Main.rand.NextFloat(1.05f, 1.45f));
                Main.dust[d].noGravity = true;
                Main.dust[d].fadeIn = 0.95f;

                if (Main.rand.NextBool(3))
                {
                    int s = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Smoke, vel.X * 0.35f, vel.Y * 0.35f, Alpha: 220, newColor: default, Scale: Main.rand.NextFloat(0.9f, 1.25f));
                    Main.dust[s].noGravity = true;
                }
            }
        }

        private void MaintainOrbitShards()
        {
            // 回血后：不再存在“环绕弹幕”机制。
            if (_postHealMode)
                return;

            if (!IsHeavySmashPhaseActive())
                return;

            if (CurrentState == AIState.Spawning || CurrentState == AIState.Dying || CurrentState == AIState.RageHeal)
                return;

            _orbitShardMaintainTicks++;
            if (_orbitShardMaintainTicks < 12)
                return;
            _orbitShardMaintainTicks = 0;

            int type = ModContent.ProjectileType<OrbitingStoneShard>();
            List<int> orbitProjIds = new List<int>(16);
            List<float> usedAngles = new List<float>(16);

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.type != type)
                    continue;

                int ownerIndex = (int)System.Math.Abs(p.ai[0]) - 1;
                if (ownerIndex != NPC.whoAmI)
                    continue;

                // ai[0] > 0：环绕；ai[0] < 0：已释放（直线穿墙飞走）
                if (p.ai[0] <= 0f)
                    continue;

                orbitProjIds.Add(i);
                usedAngles.Add(p.ai[1]);
            }

            int desiredMin = _postHealMode ? OrbitShardPostHealMinCount : OrbitShardMinCount;
            int desiredMax = _postHealMode ? OrbitShardPostHealMaxCount : OrbitShardMaxCount;
            int desired = System.Math.Clamp(_orbitShardTargetCount, desiredMin, desiredMax);
            if (desired <= 0)
                desired = Main.rand.Next(desiredMin, desiredMax + 1);
            _orbitShardTargetCount = desired;

            // 多了就裁掉，避免越打越多
            if (orbitProjIds.Count > desired)
            {
                for (int k = orbitProjIds.Count - 1; k >= desired; k--)
                {
                    int id = orbitProjIds[k];
                    if (id >= 0 && id < Main.maxProjectiles)
                        Main.projectile[id].Kill();
                }

                orbitProjIds.RemoveRange(desired, orbitProjIds.Count - desired);
                usedAngles.RemoveRange(desired, usedAngles.Count - desired);
            }

            int need = desired - orbitProjIds.Count;
            if (need <= 0)
                return;

            int damage = GetOrbitShardDamage();
            float kb = 1.0f;
            for (int n = 0; n < need; n++)
            {
                float angle = PickOrbitShardSpawnAngle(usedAngles);
                usedAngles.Add(angle);

                Vector2 spawnPos = NPC.Center;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), spawnPos, Vector2.Zero, type, damage, kb, Main.myPlayer, NPC.whoAmI + 1, angle);
            }

            NPC.netUpdate = true;
        }

        private int GetOrbitShardDamage()
        {
            return GetStoneDebrisDamage(OrbitShardDamageMul);
        }

        private static float PickOrbitShardSpawnAngle(List<float> usedAngles)
        {
            const float minSep = 0.78f; // ~45°：让环绕弹幕别挤成一团
            for (int attempt = 0; attempt < 48; attempt++)
            {
                float a = Main.rand.NextFloat(0f, MathHelper.TwoPi);
                bool ok = true;
                for (int i = 0; i < usedAngles.Count; i++)
                {
                    float d = System.Math.Abs(MathHelper.WrapAngle(a - usedAngles[i]));
                    if (d < minSep)
                    {
                        ok = false;
                        break;
                    }
                }

                if (ok)
                    return a;
            }

            return Main.rand.NextFloat(0f, MathHelper.TwoPi);
        }

        private void ReleaseOrbitShardsRadial()
        {
            int type = ModContent.ProjectileType<OrbitingStoneShard>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.type != type)
                    continue;

                int ownerIndex = (int)System.Math.Abs(p.ai[0]) - 1;
                if (ownerIndex != NPC.whoAmI)
                    continue;

                if (p.ai[0] <= 0f)
                    continue; // 已释放

                Vector2 dir = (p.Center - NPC.Center).SafeNormalize(Vector2.UnitX).RotatedByRandom(0.26f);
                p.ai[0] = -(NPC.whoAmI + 1);
                p.velocity = dir * (OrbitShardReleaseSpeed * Main.rand.NextFloat(0.85f, 1.12f));
                p.timeLeft = System.Math.Max(p.timeLeft, 180);
                p.netUpdate = true;
            }
        }

        private void KillOrbitingShards()
        {
            int type = ModContent.ProjectileType<OrbitingStoneShard>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.type != type)
                    continue;

                int ownerIndex = (int)System.Math.Abs(p.ai[0]) - 1;
                if (ownerIndex != NPC.whoAmI)
                    continue;

                // 仅清理“正在环绕”的那些；已释放(直线飞走)的属于攻击表现，保留。
                if (p.ai[0] > 0f)
                    p.Kill();
            }
        }

        private void TrySpawnOrbitShardsOnActionImpact()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // “首次环绕弹幕”后启用：直到吼叫回血事件发生为止
            if (!_orbitImpactSpawnEnabled || _postHealMode || _rageHealUsed)
                return;

            if (!IsHeavySmashPhaseActive())
                return;

            int spawnCount = RollOrbitImpactSpawnCount();
            if (spawnCount <= 0)
                return;

            int type = ModContent.ProjectileType<OrbitingStoneShard>();
            List<float> usedAngles = new List<float>(8);
            int orbitingCount = 0;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.type != type)
                    continue;

                int ownerIndex = (int)System.Math.Abs(p.ai[0]) - 1;
                if (ownerIndex != NPC.whoAmI)
                    continue;

                if (p.ai[0] <= 0f)
                    continue; // 已释放

                orbitingCount++;
                usedAngles.Add(p.ai[1]);
            }

            int free = OrbitShardMaxCount - orbitingCount;
            if (free <= 0)
                return;

            if (spawnCount > free)
                spawnCount = free;

            int damage = GetOrbitShardDamage();
            float kb = 1.0f;
            for (int n = 0; n < spawnCount; n++)
            {
                float angle = PickOrbitShardSpawnAngle(usedAngles);
                usedAngles.Add(angle);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, type, damage, kb, Main.myPlayer, NPC.whoAmI + 1, angle);
            }

            // 把“期望数量”同步抬高，避免下一次 Maintain 把新增的裁掉
            int desired = System.Math.Clamp(System.Math.Max(_orbitShardTargetCount, orbitingCount + spawnCount), OrbitShardMinCount, OrbitShardMaxCount);
            if (_orbitShardTargetCount != desired)
                _orbitShardTargetCount = desired;

            NPC.netUpdate = true;
        }

        private static int RollOrbitImpactSpawnCount()
        {
            float r = Main.rand.NextFloat();
            if (r < 0.30f)
                return 2;
            if (r < 0.90f)
                return 1;
            return 0;
        }

        private void EnterPostHealRest()
        {
            AttackCooldown = 0;
            ComboCounter = 0;
            TransitionTo(AIState.FrenzyRest);
            _frenzyRestTotalTicks = PostHealRestTicks;
            NPC.velocity *= 0.25f;
        }

        private void TryStandOnPlatforms()
        {
            if (NPC.noTileCollide)
                return;

            if (CurrentState != AIState.Idle &&
                CurrentState != AIState.Retreating &&
                CurrentState != AIState.Charging &&
                CurrentState != AIState.ChargeWindup &&
                CurrentState != AIState.DashLeapWindup &&
                CurrentState != AIState.RageHopWindup &&
                CurrentState != AIState.HeavySmashWindup &&
                CurrentState != AIState.SkyShatterSlamWindup &&
                CurrentState != AIState.GiantBoulderImpact &&
                CurrentState != AIState.FrenzyRest)
            {
                return;
            }

            // 仅在“很接近地表/平台顶面”时才吸附，避免空中飞行被强行拉到地面
            if (TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y - 8f, out _, out _, out float landingTopY, maxScanTiles: 4))
            {
                float diff = landingTopY - NPC.position.Y;
                if (diff < -16f || diff > 22f)
                    return;

                if (NPC.velocity.Y < -0.20f && diff > 0f)
                    return;

                NPC.position.Y += diff;
                NPC.velocity.Y = 0f;
            }
        }

        private static void SpawnDigDustAt(Vector2 worldPos, float strength01)
        {
            strength01 = MathHelper.Clamp(strength01, 0f, 1f);
            int count = 2 + (int)(10f * strength01);
            for (int i = 0; i < count; i++)
            {
                Vector2 spawnPos = worldPos + Main.rand.NextVector2Circular(18f + 18f * strength01, 10f + 10f * strength01);
                Vector2 vel = new Vector2(Main.rand.NextFloat(-2.4f, 2.4f), Main.rand.NextFloat(-3.6f, -0.8f)) * (0.55f + 0.85f * strength01);
                int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 160, newColor: default, Scale: 0.95f + 0.55f * strength01);
                Main.dust[d].noGravity = true;
            }
        }

    }
}
