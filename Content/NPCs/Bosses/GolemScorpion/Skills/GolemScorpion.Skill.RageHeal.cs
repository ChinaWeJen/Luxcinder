using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能：3% 触发的一次性“回魂回血”演出。
    public partial class GolemScorpion : ModNPC
    {
        private void StartRageHeal(Player target)
        {
            // 一次性事件：立刻标记，避免同一帧/联机重复触发
            _rageHealUsed = true;
            _orbitImpactSpawnEnabled = false;

            // 进入演出状态：短时间无敌，保证“回魂”能做完（仅一次）
            CurrentState = AIState.RageHeal;
            StateTimer = 0f;
            AttackCooldown = 0f;
            ComboCounter = 0;

            _heavySmashCooldown = 0;
            _frenzyRestTotalTicks = 0;
            _rageHopRemaining = 0;
            _postHealFinalSmashTriggered = false;
            _postHealFinalSmashRemaining = 0;

            // 立刻释放环绕弹幕：从 Boss 身上向外“放射”穿墙飞出
            ReleaseOrbitShardsRadial();

            NPC.velocity *= 0.12f;
            NPC.noTileCollide = true;
            NPC.netUpdate = true;
        }

        private void AI_RageHeal(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.alpha = 0;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.18f);

            // 轻微悬浮：别飘太快，避免又飞出屏幕
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, 0f, 0.08f);
            float desiredVy =
                StateTimer < RageHealHealTick ? -0.60f :
                StateTimer < RageHealTotalTicks - 18 ? -0.10f :
                0f; // 结尾停顿
            float vyLerp =
                StateTimer < RageHealHealTick ? 0.05f :
                StateTimer < RageHealTotalTicks - 18 ? 0.08f :
                0.12f;
            NPC.velocity.Y = MathHelper.Lerp(NPC.velocity.Y, desiredVy, vyLerp);
            NPC.velocity *= 0.94f;
            NPC.velocity *= GeneralDamping;

            if (Main.netMode != NetmodeID.Server)
            {
                int ticks = (int)StateTimer;
                int ringBase = RageHealRoarTick;
                if (ticks >= ringBase)
                {
                    for (int i = 0; i < RageHealShockwaveRingCount; i++)
                    {
                        int fireTick = ringBase + i * RageHealShockwaveRingIntervalTicks;
                        if (ticks == fireTick)
                            SpawnRageHealShockwaveRing(i);
                    }
                }

                if (StateTimer == RageHealRoarTick)
                {
                    ScreenShakeSystem.ShakeAt(NPC.Center, strength: 2.4f, radius: 1000f);
                    SoundEngine.PlaySound(SoundID.Roar with { Volume = RageHealRoarVolume, Pitch = -0.30f }, NPC.Center);
                }

                if (StateTimer == RageHealHealTick && !Main.dedServ)
                {
                    const int postHealDialogueBit = 1 << 5;
                    if ((_dialogueLineMask & postHealDialogueBit) == 0)
                    {
                        _dialogueLineMask |= postHealDialogueBit;
                        GolemScorpionIntroDialogueSystem.RequestLine(
                            NPC,
                            GetLocalizedLine(
                                "Mods.Luxcinder.Bosses.GolemScorpion.Lines.Abyss",
                                "这一步...只有无尽的深渊！！！",
                                "This step... leads only to the endless abyss!!!"),
                            interrupt: true,
                            textScale: 1.18f,
                            tremblePixels: 1.35f);
                    }
                }

                float t = MathHelper.Clamp(StateTimer / (float)System.Math.Max(1, RageHealTotalTicks), 0f, 1f);
                float strength = t * t * (3f - 2f * t);

                int dustCount = 2 + (int)(7f * strength);
                for (int i = 0; i < dustCount; i++)
                {
                    float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
                    float r = Main.rand.NextFloat(NPC.width * 0.35f, NPC.width * 0.70f);
                    Vector2 pos = NPC.Center + ang.ToRotationVector2() * r;
                    Vector2 vel = ang.ToRotationVector2().RotatedBy(MathHelper.PiOver2) * Main.rand.NextFloat(0.6f, 2.4f);
                    vel += Main.rand.NextVector2Circular(0.35f, 0.35f);
                    int d = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 170, newColor: default, Scale: Main.rand.NextFloat(1.1f, 1.6f));
                    Main.dust[d].noGravity = true;
                }
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (StateTimer == RageHealHealTick)
                {
                    int heal = System.Math.Max(1, (int)System.MathF.Round(NPC.lifeMax * RageHealRestoreLifeRatio));
                    int before = NPC.life;
                    NPC.life = System.Math.Min(NPC.lifeMax, NPC.life + heal);
                    int actual = System.Math.Max(0, NPC.life - before);
                    if (actual > 0)
                        NPC.HealEffect(actual, broadcast: true);
                    NPC.netUpdate = true;
                }

                if (StateTimer >= RageHealTotalTicks)
                {
                    // 回血后：进入固定循环（重击 -> 小跳链 -> 天降石碎 -> 歇息），且不再拥有任何“环绕弹幕”
                    _postHealMode = true;
                    _heavySmashPhaseUnlocked = true;
                    _orbitShardTargetCount = 0;
                    _postHealComboState = PostHealCombo_None;
                    _postHealHopsRemaining = 0;
                    _postHealFinalSmashTriggered = false;
                    _postHealFinalSmashRemaining = 0;

                    KillOrbitingShards();

                    // 直接开下一轮重击（演出已持续一段时间，不再额外拖）
                    StartHeavySmashFrenzy(target);
                    return;
                }
            }
        }

        private void SpawnRageHealShockwaveRing(int ringIndex)
        {
            if (Main.dedServ || Main.netMode == NetmodeID.Server)
                return;

            GetApproxViewHalfExtentsPixels(out float halfW, out float halfH);
            float maxR = System.MathF.Max(halfW, halfH) * RageHealShockwaveMaxRadiusScreenMul;
            maxR = System.MathF.Max(maxR, 520f);

            float startR = RageHealShockwaveStartRadius + ringIndex * RageHealShockwaveRadiusStep;
            startR = System.MathF.Max(18f, startR);

            float duration = 46f;
            float baseSpeed = maxR / System.MathF.Max(1f, duration);
            float speed = baseSpeed * (0.88f + 0.10f * ringIndex);

            int count = (int)System.MathF.Round(RageHealShockwaveDustCount * (0.92f + 0.10f * ringIndex));
            count = System.Math.Clamp(count, 48, 160);

            float smokeChance = System.Math.Clamp(RageHealShockwaveSmokeChance + ringIndex * 0.04f, 0f, 0.75f);

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.06f, 0.06f);
                Vector2 dir = ang.ToRotationVector2();

                Vector2 pos = NPC.Center + dir * startR + Main.rand.NextVector2Circular(3f, 3f);
                Vector2 vel = dir * speed + Main.rand.NextVector2Circular(0.8f, 0.8f);

                int d = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 130, newColor: default, Scale: Main.rand.NextFloat(1.25f, 1.85f));
                Main.dust[d].noGravity = true;
                Main.dust[d].fadeIn = 1.15f;

                if (Main.rand.NextFloat() < smokeChance)
                {
                    Vector2 sv = vel * 0.55f + Main.rand.NextVector2Circular(0.6f, 0.6f);
                    int s = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Smoke, sv.X, sv.Y, Alpha: 210, newColor: default, Scale: Main.rand.NextFloat(1.05f, 1.55f));
                    Main.dust[s].noGravity = true;
                }
            }
        }
    }
}
