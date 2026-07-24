using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion.UI;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion.Systems;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 尾杀演出与死亡判定。
    public partial class GolemScorpion : ModNPC
    {
        private void AI_Dying()
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.rotation = 0f;
            NPC.alpha = _dyingExploded ? 255 : 0;

            Player target = null;
            if (NPC.HasValidTarget)
            {
                Player p = Main.player[NPC.target];
                if (p != null && p.active)
                    target = p;
            }

            // 朝向：始终面向玩家（只看相对位置，不看速度/旋转，避免颤抖时疯狂左右翻转）。
            int dir = DyingLockedSpriteDirection;
            if (target != null)
                dir = (target.Center.X >= NPC.Center.X) ? 1 : -1;
            if (dir == 0)
                dir = 1;
            DyingLockedSpriteDirection = dir;
            NPC.direction = dir;
            NPC.spriteDirection = dir;

            GetApproxViewHalfExtentsPixels(out float halfW, out float halfH);

            // 关键：只有“单机”（本地有屏幕且是权威端）才允许用屏幕矩形夹位置，避免多人客户端夹持导致抖动。
            bool canUseScreenClamp = !Main.dedServ && Main.netMode == NetmodeID.SinglePlayer;
            float zoom = 1f;
            if (canUseScreenClamp)
            {
                zoom = Main.GameViewMatrix.Zoom.X;
                if (zoom < 0.35f) zoom = 0.35f;
                else if (zoom > 2.75f) zoom = 2.75f;
            }

            float halfNpcH = NPC.height * 0.5f;
            float hardStopMinCenterY = float.NaN;

            if (!_dyingInitialized)
            {
                Vector2 start = NPC.Center;

                _dyingStartCenterX = start.X;
                _dyingStartCenterY = start.Y;
                _dyingExplodeTargetCenterY = _dyingStartCenterY - halfH * DyingRiseHeightScreenHalfMul; // 上移：半屏高度 * 0.42（再 -30%）
                _dyingAnchorCenterX = _dyingStartCenterX;
                _dyingAnchorCenterY = _dyingStartCenterY;
                _dyingExploded = false;
                _dyingExplodeCenterX = 0f;
                _dyingExplodeCenterY = 0f;
                _dyingRainWavesTotal = 0;
                _dyingRainWavesSpawned = 0;
                _dyingRainNextWaveTick = 0;
                _dyingRainRemainingCount = 0;
                _dyingInitialized = true;
                NPC.netUpdate = true;
            }

            int ascendEnd = DyingAscendTicks;
            int explodeTick = DyingAscendTicks + DyingTrembleChargeTicks;
            int endTick = DyingDurationTicks;
            int ticks = (int)StateTimer;

            const float moveMul = 0.50f; // 升空速度倍率（0.5=减半）

            if (!_dyingExploded)
            {
                // 缓升到“上方半个屏幕”
                if (ticks <= ascendEnd)
                {
                    float t = MathHelper.Clamp(StateTimer / (float)System.Math.Max(1, ascendEnd), 0f, 1f);
                    float ease = t * t * (3f - 2f * t);
                    _dyingAnchorCenterY = MathHelper.Lerp(_dyingStartCenterY, _dyingExplodeTargetCenterY, ease);
                }
                else
                {
                    _dyingAnchorCenterY = MathHelper.Lerp(_dyingAnchorCenterY, _dyingExplodeTargetCenterY, 0.06f * moveMul);
                }

                // 横向：不追着玩家跑，优先保持“被击败的那一侧”的空间感。
                // 只通过后面的 clamp 保证始终可见，避免出现“Boss 在右边被击败却飞到左边”的违和位移。

                // 顶边硬限制：别飞出屏幕上沿（不改变死亡演出位置，只是触顶停住）
                if (canUseScreenClamp)
                {
                    float marginY = System.MathF.Max(halfNpcH + 30f, 120f / zoom);
                    float minY = Main.screenPosition.Y + marginY;
                    hardStopMinCenterY = minY;
                }
                else if (target != null)
                {
                    float minY = target.Center.Y - halfH + 110f;
                    hardStopMinCenterY = minY;
                }

                // 颤抖：前段轻微，蓄力段逐渐到非常剧烈（位置抖动，不改速度，避免漂移）
                float tremblePx;
                if (ticks <= ascendEnd)
                {
                    float t = MathHelper.Clamp(StateTimer / (float)System.Math.Max(1, ascendEnd), 0f, 1f);
                    tremblePx = MathHelper.Lerp(DyingTremblePixelsStart, DyingTremblePixelsStart * 2.4f, t);
                }
                else
                {
                    float t = MathHelper.Clamp((StateTimer - ascendEnd) / (float)System.Math.Max(1, DyingTrembleChargeTicks), 0f, 1f);
                    float ease = t * t * (3f - 2f * t);
                    tremblePx = MathHelper.Lerp(DyingTremblePixelsStart * 2.4f, DyingTremblePixelsEnd, ease);
                }

                float phase = StateTimer * 0.90f + NPC.whoAmI * 1.73f;
                Vector2 tremble = new Vector2(
                    (float)System.Math.Sin(phase * 4.6f) + 0.45f * (float)System.Math.Sin(phase * 9.4f),
                    (float)System.Math.Cos(phase * 3.9f) + 0.40f * (float)System.Math.Cos(phase * 8.1f)
                ) * (tremblePx * DyingTremblePosMul);

                Vector2 anchorPos = new Vector2(_dyingAnchorCenterX, _dyingAnchorCenterY);
                // 战斗 -> 尾杀：先“接管”再开始抖，避免瞬间定点 + 抖动造成闪现感
                float takeControl01 = MathHelper.Clamp(ticks / (float)System.Math.Max(1, DyingEnterBlendTicks), 0f, 1f);
                float followLerp = MathHelper.Lerp(0.06f, 0.20f, takeControl01) * (0.55f + 0.45f * moveMul);
                Vector2 baseCenter = Vector2.Lerp(NPC.Center, anchorPos, followLerp);
                float trembleFade = MathHelper.Clamp((ticks - 6) / 22f, 0f, 1f) * takeControl01;
                NPC.velocity = Vector2.Zero;
                NPC.Center = baseCenter + tremble * trembleFade;

                // 关键：尾杀演出不允许飞出屏幕上沿；触顶就停住（只限制 Y，不动 X，保证“死在哪就在哪演出”）。
                if (!float.IsNaN(hardStopMinCenterY) && NPC.Center.Y < hardStopMinCenterY)
                    NPC.Center = new Vector2(NPC.Center.X, hardStopMinCenterY);

                if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(3))
                {
                    Vector2 p0 = anchorPos + Main.rand.NextVector2Circular(NPC.width * 0.35f, NPC.height * 0.35f);
                    Vector2 v0 = Main.rand.NextVector2Circular(1.6f, 1.6f) + new Vector2(0f, Main.rand.NextFloat(-1.6f, 0.1f));
                    int d = Dust.NewDust(p0, 4, 4, DustID.Smoke, v0.X, v0.Y, Alpha: 210, newColor: default, Scale: Main.rand.NextFloat(1.0f, 1.35f));
                    Main.dust[d].noGravity = true;
                }

                if (Main.netMode != NetmodeID.Server && StateTimer % 18f == 0f)
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.12f, Pitch = -0.40f }, anchorPos);

                if (Main.netMode != NetmodeID.Server && StateTimer % 20f == 0f)
                    ScreenShakeSystem.ShakeAt(anchorPos, strength: 0.18f + 0.55f * (tremblePx / System.Math.Max(0.01f, DyingTremblePixelsEnd)), radius: 900f);

                // 刚触发尾杀就开始“落石压迫”：现在目标是封走位，所以数量更高；靠“分散 + 漂移走廊 + 慢速下落”保证仍可躲。
                if (Main.netMode != NetmodeID.MultiplayerClient && target != null)
                {
                    bool firstDrop = ticks == 1;
                    bool intervalDrop = ticks % DyingPreExplodeDebrisIntervalTicks == 0;
                    if (firstDrop || intervalDrop)
                    {
                        int count = Main.rand.Next(DyingPreExplodeDebrisMinPerBurst, DyingPreExplodeDebrisMaxPerBurst + 1);
                        SpawnDyingPreExplodeDebrisDrop(target, halfW, halfH, count);
                    }
                }

                // 自爆前的多次小爆炸：客户端播放效果，权威端为每次爆炸散射远程碎石。
                TrySpawnDyingMicroExplosions(ticks, explodeTick);

                // 到点自爆（一次）
                if (ticks >= explodeTick)
                {
                    _dyingExploded = true;
                    _dyingExplodeCenterX = anchorPos.X;
                    _dyingExplodeCenterY = anchorPos.Y;
                    NPC.netUpdate = true;

                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        SpawnDyingExplosionShards(anchorPos, 3, 1.20f);
                        BeginDyingDebrisRainWaves(ticks);
                        TrySpawnNextDyingDebrisRainWave(ticks, anchorPos, target, halfW, halfH);
                    }

                    if (Main.netMode != NetmodeID.Server)
                        SpawnDyingExplosionEffects(anchorPos);
                }
            }
            else
            {
                NPC.velocity = Vector2.Zero;

                Vector2 explodeCenter = new Vector2(_dyingExplodeCenterX, _dyingExplodeCenterY);
                int sinceExplode = ticks - explodeTick;
                if (Main.netMode != NetmodeID.MultiplayerClient && sinceExplode >= 0)
                    TrySpawnNextDyingDebrisRainWave(ticks, explodeCenter, target, halfW, halfH);

                if (Main.netMode != NetmodeID.Server && sinceExplode >= 0 && sinceExplode % 24 == 0)
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.10f, Pitch = -0.52f }, explodeCenter);
            }

            if (ticks >= endTick)
            {
                if (Main.netMode != NetmodeID.Server)
                    GolemScorpionMusicFadeSystem.RequestFadeOut(Music, BossMusicFadeOutTicks);

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.life = 0;
                    NPC.checkDead();
                }
            }
        }

        private static uint HashU32(uint x)
        {
            // 小而快的整数 hash：用于“确定性伪随机”，避免联机每个客户端随机不一致。
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return x;
        }

        private static float Hash01(int a, int b, int c)
        {
            unchecked
            {
                uint x = (uint)a;
                x ^= (uint)b * 0x9e3779b9u;
                x ^= (uint)c * 0x85ebca6bu;
                x = HashU32(x);
                // 24-bit mantissa fraction
                return (x & 0x00FFFFFFu) / 16777216f;
            }
        }

        private void TrySpawnDyingMicroExplosions(int ticks, int explodeTick)
        {
            int startTick = explodeTick - DyingMicroExplosionLeadTicks;
            if (ticks < startTick || ticks >= explodeTick)
                return;

            int range = DyingMicroExplosionMax - DyingMicroExplosionMin + 1;
            int total = DyingMicroExplosionMin + (int)System.MathF.Floor(Hash01(NPC.whoAmI, 9127, 0) * range);
            total = System.Math.Clamp(total, DyingMicroExplosionMin, DyingMicroExplosionMax);

            int localTick = ticks - startTick;
            for (int i = 0; i < total; i++)
            {
                int eventTick = (int)System.MathF.Floor((i + 0.5f) * DyingMicroExplosionLeadTicks / System.Math.Max(1f, total));
                if (eventTick != localTick)
                    continue;

                float rx = Hash01(NPC.whoAmI, 12031, i) - 0.5f;
                float ry = Hash01(NPC.whoAmI, 22027, i) - 0.5f;
                Vector2 offset = new Vector2(rx * NPC.width * 0.92f, ry * NPC.height * 0.78f);
                Vector2 pos = NPC.Center + offset;

                float t = MathHelper.Clamp(localTick / (float)System.Math.Max(1, DyingMicroExplosionLeadTicks - 1), 0f, 1f);
                if (Main.netMode != NetmodeID.Server)
                    SpawnDyingMicroExplosionEffects(pos, t);

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    SpawnDyingExplosionShards(pos, Main.rand.Next(1, 4), MathHelper.Lerp(0.90f, 1.12f, t));
                return; // 本 tick 最多触发一次，避免声音/粒子叠到炸耳
            }
        }

        private void SpawnDyingExplosionShards(Vector2 center, int count, float speedMultiplier)
        {
            int damage = System.Math.Max(1, (int)System.MathF.Round(
                NPC.defDamage * DyingMicroExplosionShardDamageFactor * StoneDebrisDamageMul));
            int[] projectileTypes =
            {
                ModContent.ProjectileType<StoneDebisBarrage1>(),
                ModContent.ProjectileType<StoneDebisBarrage2>(),
                ModContent.ProjectileType<StoneDebisBarrage3>(),
            };

            for (int i = 0; i < count; i++)
            {
                float side = Main.rand.NextBool() ? 1f : -1f;
                Vector2 velocity = new(
                    side * Main.rand.NextFloat(10.5f, 17.5f) * speedMultiplier,
                    -Main.rand.NextFloat(8.5f, 14.5f) * speedMultiplier);
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    center + Main.rand.NextVector2Circular(10f, 12f),
                    velocity,
                    projectileTypes[Main.rand.Next(projectileTypes.Length)],
                    damage,
                    1.4f,
                    Main.myPlayer,
                    0.48f);
            }
        }

        private static void SpawnDyingMicroExplosionEffects(Vector2 center, float intensity01)
        {
            intensity01 = MathHelper.Clamp(intensity01, 0f, 1f);

            float vol = MathHelper.Lerp(0.12f, 0.24f, intensity01);
            float pitch = MathHelper.Lerp(-0.55f, -0.15f, intensity01);
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = vol, Pitch = pitch }, center);

            if (Main.rand.NextBool(2))
                ScreenShakeSystem.ShakeAt(center, strength: MathHelper.Lerp(0.55f, 1.35f, intensity01), radius: 520f);

            int smokeCount = 8 + (int)System.MathF.Round(10f * intensity01);
            int stoneCount = 14 + (int)System.MathF.Round(22f * intensity01);
            for (int i = 0; i < smokeCount; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(4.4f, 4.4f) + new Vector2(0f, Main.rand.NextFloat(-2.0f, 0.2f));
                int d = Dust.NewDust(center - new Vector2(10, 10), 20, 20, DustID.Smoke, v.X, v.Y, Alpha: 170, newColor: default, Scale: Main.rand.NextFloat(1.0f, 1.55f));
                Main.dust[d].noGravity = true;
            }

            for (int i = 0; i < stoneCount; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(7.8f, 7.8f) + new Vector2(0f, Main.rand.NextFloat(-1.8f, 0.8f));
                int d = Dust.NewDust(center - new Vector2(8, 8), 16, 16, DustID.Stone, v.X, v.Y, Alpha: 90, newColor: default, Scale: Main.rand.NextFloat(1.0f, 1.7f));
                Main.dust[d].noGravity = false;
            }
        }

        private void BeginDyingDebrisRainWaves(int ticks)
        {
            int baseTotal = Main.rand.Next(DyingDebrisRainBaseTotalMin, DyingDebrisRainBaseTotalMax + 1);
            float diffMul = 1f;
            if (IsLegendaryLikeDifficulty())
                diffMul = 1.45f;
            else if (Main.masterMode)
                diffMul = 1.30f;
            else if (Main.expertMode)
                diffMul = 1.15f;

            int total = System.Math.Max(1, (int)System.MathF.Round(baseTotal * DyingDebrisRainTotalRampMul * diffMul));

            int waves = Main.rand.Next(DyingDebrisRainWavesMin, DyingDebrisRainWavesMax + 1);
            int minWByMax = (int)System.MathF.Ceiling(1.5f * total / System.Math.Max(1f, DyingDebrisRainMaxPerWave));
            int maxWByMin = (int)System.MathF.Floor(total / System.Math.Max(1f, DyingDebrisRainMinPerWave));
            int minW = System.Math.Max(DyingDebrisRainWavesMin, minWByMax);
            int maxW = System.Math.Min(DyingDebrisRainWavesMax, System.Math.Max(minW, maxWByMin));
            waves = System.Math.Clamp(waves, minW, maxW);

            _dyingRainWavesTotal = waves;
            _dyingRainWavesSpawned = 0;
            _dyingRainRemainingCount = total;
            _dyingRainNextWaveTick = ticks;
            NPC.netUpdate = true;
        }

        private static float GetDyingDebrisRainWaveIntensity(int waveIndex, int waveTotal)
        {
            if (waveTotal <= 1)
                return DyingDebrisRainIntensityEnd;

            int phraseIndex = waveIndex / 3;
            int phraseCount = System.Math.Max(1, (waveTotal + 2) / 3);
            float phraseProgress = phraseIndex / System.Math.Max(1f, phraseCount - 1f);
            float phraseWeight = MathHelper.Lerp(DyingDebrisRainIntensityStart, DyingDebrisRainIntensityEnd, phraseProgress);
            float beatWeight = waveIndex % 3 switch
            {
                0 => 0.78f,
                1 => 0.92f,
                _ => 1.30f,
            };
            return phraseWeight * beatWeight;
        }

        private static int GetDyingDebrisRainWaveInterval(int completedWaveIndex)
            => completedWaveIndex % 3 == 2 ? 30 : 11;

        private void TrySpawnNextDyingDebrisRainWave(int ticks, Vector2 center, Player target, float halfW, float halfH)
        {
            if (_dyingRainWavesTotal <= 0 || _dyingRainWavesSpawned >= _dyingRainWavesTotal)
                return;

            if (ticks < _dyingRainNextWaveTick)
                return;

            int wavesLeft = System.Math.Max(1, _dyingRainWavesTotal - _dyingRainWavesSpawned);
            int remaining = System.Math.Max(0, _dyingRainRemainingCount);
            if (remaining <= 0)
            {
                _dyingRainWavesSpawned = _dyingRainWavesTotal;
                NPC.netUpdate = true;
                return;
            }

            int waveIndex = _dyingRainWavesSpawned;
            float wNow = GetDyingDebrisRainWaveIntensity(waveIndex, _dyingRainWavesTotal);
            float wSum = 0f;
            for (int k = waveIndex; k < _dyingRainWavesTotal; k++)
                wSum += GetDyingDebrisRainWaveIntensity(k, _dyingRainWavesTotal);

            int count = (int)System.MathF.Round(remaining * (wNow / System.Math.Max(0.0001f, wSum)));
            count = System.Math.Clamp(count, DyingDebrisRainMinPerWave, DyingDebrisRainMaxPerWave);
            count = System.Math.Min(count, remaining);

            if (count <= 0)
                count = System.Math.Min(1, remaining);

            SpawnDyingDebrisRain(center, target, halfW, halfH, count);

            _dyingRainRemainingCount = remaining - count;
            _dyingRainWavesSpawned++;
            _dyingRainNextWaveTick = ticks + GetDyingDebrisRainWaveInterval(waveIndex);
            NPC.netUpdate = true;
        }

        private void SpawnDyingPreExplodeDebrisDrop(Player target, float halfW, float halfH, int count)
        {
            if (count <= 0 || target == null || !target.active || target.dead)
                return;

            int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * DyingPreExplodeDebrisDamageFactor * StoneDebrisDamageMul));
            float kb = 1.1f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            // 更广：超过整屏范围的散落
            float spreadX = System.MathF.Max(halfW * 1.35f, 900f);
            spreadX = System.MathF.Min(spreadX, 2600f);

            // 更高：石雨从更高处开始落下（仍然保持慢速）
            float minSpawnUp = System.MathF.Max(halfH * 0.95f, 420f);
            float maxSpawnUp = System.MathF.Max(halfH * 1.65f, 820f);
            maxSpawnUp = System.MathF.Min(maxSpawnUp, 1600f);
            if (maxSpawnUp < minSpawnUp + 80f)
                maxSpawnUp = minSpawnUp + 80f;

            float worldMinX = 16f;
            float worldMaxX = (Main.maxTilesX - 2) * 16f;
            float minX = MathHelper.Clamp(target.Center.X - spreadX, worldMinX, worldMaxX);
            float maxX = MathHelper.Clamp(target.Center.X + spreadX, worldMinX, worldMaxX);
            if (maxX <= minX + 32f)
                return;

            // 给玩家留一条“漂移的窄安全走廊”，但允许少量“漏雨”，避免站桩无脑躲。
            float safeHalfWidth = MathHelper.Clamp(halfW * 0.10f, 90f, 170f);
            float safeCenterX = target.Center.X + target.velocity.X * 12f + Main.rand.NextFloat(-halfW * 0.10f, halfW * 0.10f);
            float safePad = 80f;
            if (maxX - minX > safeHalfWidth * 2f + safePad * 2f + 32f)
                safeCenterX = MathHelper.Clamp(safeCenterX, minX + safeHalfWidth + safePad, maxX - safeHalfWidth - safePad);
            else
                safeCenterX = MathHelper.Clamp(safeCenterX, minX, maxX);

            for (int i = 0; i < count; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                float x = PickXOutsideSafeCorridor(minX, maxX, safeCenterX, safeHalfWidth, leakChance: 0.18f);
                float y = target.Center.Y - Main.rand.NextFloat(minSpawnUp, maxSpawnUp);
                Vector2 pos = new Vector2(x, y);

                // 速度慢：主要靠弹幕自身重力下落，给玩家反应时间
                Vector2 vel = new Vector2(Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(0.8f, 1.6f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, DyingDebrisRainFallSpeedMul);
            }

            NPC.netUpdate = true;
        }

        private static float PickXOutsideSafeCorridor(float minX, float maxX, float safeCenterX, float safeHalfWidth, float leakChance)
        {
            if (maxX <= minX + 1f)
                return minX;

            leakChance = MathHelper.Clamp(leakChance, 0f, 0.95f);
            safeHalfWidth = System.MathF.Max(0f, safeHalfWidth);
            float safeLeft = safeCenterX - safeHalfWidth;
            float safeRight = safeCenterX + safeHalfWidth;

            float x = Main.rand.NextFloat(minX, maxX);
            if (safeHalfWidth <= 0.01f)
                return x;

            if (x > safeLeft && x < safeRight)
            {
                if (Main.rand.NextFloat() < leakChance)
                    return x;

                bool toLeft = x < safeCenterX;
                float pad = Main.rand.NextFloat(40f, 140f);
                x = toLeft ? safeLeft - pad : safeRight + pad;
            }

            return MathHelper.Clamp(x, minX, maxX);
        }

        private void SpawnDyingDebrisRain(Vector2 explodeCenter, Player target, float halfW, float halfH, int count)
        {
            if (count <= 0)
                return;

            int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * DyingDebrisRainDamageFactor * StoneDebrisDamageMul));
            float kb = 1.2f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            // 更广：石雨显著分散（数量提高后，必须加大铺开范围，避免“密集到无解”）
            float spreadX = System.MathF.Max(halfW * 2.55f, 2000f);
            spreadX = System.MathF.Min(spreadX, 4600f);

            // 更高：从更高处开始落下，让“石雨”更像从天而降
            float minSpawnUp = System.MathF.Max(halfH * 0.95f, 520f);
            float maxSpawnUp = System.MathF.Max(halfH * 1.75f, 980f);
            maxSpawnUp = System.MathF.Min(maxSpawnUp, 1800f);
            if (maxSpawnUp < minSpawnUp + 80f)
                maxSpawnUp = minSpawnUp + 80f;

            float minX = explodeCenter.X - spreadX;
            float maxX = explodeCenter.X + spreadX;
            float worldMinX = 16f;
            float worldMaxX = (Main.maxTilesX - 2) * 16f;
            minX = MathHelper.Clamp(minX, worldMinX, worldMaxX);
            maxX = MathHelper.Clamp(maxX, worldMinX, worldMaxX);
            if (maxX <= minX + 32f)
                return;

            // 安全走廊（漂移）：现在密度更高，走廊更窄，并允许少量“漏雨”，用于封走位但不至于纯 RNG 无解。
            float safeHalfWidth = MathHelper.Clamp(halfW * 0.11f, 100f, 200f);
            float safeCenterX = target != null && target.active
                ? target.Center.X + target.velocity.X * 14f + Main.rand.NextFloat(-halfW * 0.12f, halfW * 0.12f)
                : explodeCenter.X;
            float safePad = 120f;
            if (maxX - minX > safeHalfWidth * 2f + safePad * 2f + 32f)
                safeCenterX = MathHelper.Clamp(safeCenterX, minX + safeHalfWidth + safePad, maxX - safeHalfWidth - safePad);
            else
                safeCenterX = MathHelper.Clamp(safeCenterX, minX, maxX);

            float safeLeft = safeCenterX - safeHalfWidth;
            float safeRight = safeCenterX + safeHalfWidth;
            float rangeX = maxX - minX;
            float stepX = rangeX / System.Math.Max(1, count);
            float start01 = Main.rand.NextFloat();
            const float leakChance = 0.22f;

            for (int i = 0; i < count; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                // “分散”：用分层采样让 X 更均匀铺开，避免一坨一坨的密集落点。
                float t01 = (i + start01) / System.Math.Max(1f, count);
                float x = minX + rangeX * t01 + Main.rand.NextFloat(-0.35f, 0.35f) * stepX;
                if (x > safeLeft && x < safeRight)
                {
                    if (Main.rand.NextFloat() >= leakChance)
                    {
                        bool toLeft = x < safeCenterX;
                        float pad = Main.rand.NextFloat(40f, 140f);
                        x = toLeft ? safeLeft - pad : safeRight + pad;
                    }
                }
                x = MathHelper.Clamp(x, minX, maxX);
                float y = explodeCenter.Y - Main.rand.NextFloat(minSpawnUp, maxSpawnUp);
                Vector2 pos = new Vector2(x, y);

                Vector2 vel = new Vector2(Main.rand.NextFloat(-1.25f, 1.25f), Main.rand.NextFloat(1.2f, 2.4f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, DyingDebrisRainFallSpeedMul);
            }

            NPC.netUpdate = true;
        }

        private void SpawnDyingExplosionEffects(Vector2 center)
        {
            // “大自爆”更广泛：范围更大、碎石喷发更明显
            ScreenShakeSystem.ShakeAt(center, strength: 7.2f, radius: 1800f);
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.85f, Pitch = -0.10f }, center);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 0.65f, Pitch = -0.05f }, center);

            for (int i = 0; i < 180; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(13.5f, 13.5f);
                int d = Dust.NewDust(center - new Vector2(16, 16), 32, 32, DustID.Smoke, v.X, v.Y, Alpha: 160, newColor: default, Scale: Main.rand.NextFloat(1.6f, 2.6f));
                Main.dust[d].noGravity = true;
            }

            for (int i = 0; i < 100; i++)
            {
                Vector2 v = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 100f) * Main.rand.NextFloat(8.0f, 18.0f);
                Dust.NewDustPerfect(center, DustID.Torch, v, 120, default, Main.rand.NextFloat(1.4f, 2.2f)).noGravity = true;
                Dust.NewDustPerfect(center, DustID.Stone, v * 0.85f, 160, default, Main.rand.NextFloat(1.2f, 1.9f)).noGravity = true;
            }

            for (int i = 0; i < 90; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(16.5f, 16.5f) + new Vector2(0f, Main.rand.NextFloat(-3.5f, 1.0f));
                int d = Dust.NewDust(center - new Vector2(10, 10), 20, 20, DustID.Stone, v.X, v.Y, Alpha: 70, newColor: default, Scale: Main.rand.NextFloat(1.3f, 2.0f));
                Main.dust[d].noGravity = false;
            }

            // 炸开死亡碎块（Gore）
            Vector2 basePos = center - new Vector2(NPC.width * 0.5f, NPC.height * 0.5f);
            void SpawnGore<T>(float scale) where T : ModGore
            {
                Vector2 v = Main.rand.NextVector2Circular(6.5f, 6.5f) + new Vector2(0f, Main.rand.NextFloat(-5.0f, -1.2f));
                int id = Gore.NewGore(NPC.GetSource_Death(), basePos + new Vector2(Main.rand.NextFloat(0, NPC.width), Main.rand.NextFloat(0, NPC.height)), v, ModContent.GoreType<T>(), scale);
                if (id >= 0 && id < Main.maxGore)
                    Main.gore[id].timeLeft = 120 + Main.rand.Next(60);
            }

            SpawnGore<GolemScorpionDeathDebris1>(1.0f);
            SpawnGore<GolemScorpionDeathDebris2>(1.0f);
            SpawnGore<GolemScorpionDeathDebris3>(1.0f);
            SpawnGore<GolemScorpionDeathDebris4>(1.0f);
            SpawnGore<GolemScorpionDeathDebris5>(1.0f);
            SpawnGore<GolemScorpionDeathDebris6>(1.0f);
            if (Main.rand.NextBool(2)) SpawnGore<GolemScorpionDeathDebris1>(0.95f);
            if (Main.rand.NextBool(2)) SpawnGore<GolemScorpionDeathDebris4>(0.95f);
        }


        public override bool CheckDead()
        {
            // 第一次“被打死”时，不立刻死亡，转入死亡演出
            if (CurrentState != AIState.Dying)
            {
                CurrentState = AIState.Dying;
                StateTimer = 0f;

                NPC.life = 1;
                NPC.dontTakeDamage = true;
                NPC.noTileCollide = true;
                // 如果在钻地/渐隐期间被击杀，alpha 可能是 255；这里强制还原，确保能看到“颤抖缓升”。
                // 同时保留一点点惯性，避免画面“突然定住”。
                NPC.velocity *= 0.15f;
                NPC.alpha = 0;
                NPC.rotation = 0f;

                // 0%：尾杀台词（强制打断并清空队列）
                if (Main.netMode != NetmodeID.Server && !Main.dedServ)
                {
                    const int deathBit = 1 << 6;
                    if ((_dialogueLineMask & deathBit) == 0)
                    {
                        _dialogueLineMask |= deathBit;
                        GolemScorpionIntroDialogueSystem.RequestLine(
                            NPC,
                            GetLocalizedLine(
                                "Mods.Luxcinder.Bosses.GolemScorpion.Lines.Death",
                                "...咔咔...这不属于..你的..命运....咔咔...咔...噗",
                                "...krrk... this is not... your... fate.... krrk... krrk... *thud*"),
                            interrupt: true);
                    }
                }

                // 锁定死亡演出期间的朝向与角度：面对玩家但保持固定，不翻转也不改变角度
                int dir = NPC.spriteDirection;
                if (NPC.HasValidTarget)
                {
                    Player target = Main.player[NPC.target];
                    if (target != null && target.active)
                        dir = (target.Center.X >= NPC.Center.X) ? 1 : -1;
                }
                dir = (dir == 0) ? 1 : dir;
                DyingLockedSpriteDirection = dir;
                NPC.spriteDirection = dir;
                NPC.rotation = 0f;

                _dyingInitialized = false;
                _dyingAnchorCenterX = 0f;
                _dyingAnchorCenterY = 0f;
                _dyingStartCenterX = 0f;
                _dyingStartCenterY = 0f;
                _dyingExplodeTargetCenterY = 0f;
                _dyingExploded = false;
                _dyingExplodeCenterX = 0f;
                _dyingExplodeCenterY = 0f;

                NPC.netUpdate = true;
                return false;
            }

            // 演出结束后才允许真正死亡
            if (StateTimer >= DyingDurationTicks)
                return true;

            // 演出中保持固定角度
            NPC.rotation = 0f;

            NPC.life = 1;
            return false;
        }

    }
}
