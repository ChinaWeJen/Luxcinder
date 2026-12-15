using Microsoft.Xna.Framework;
using Terraria;
using System;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Content.Effects;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private static readonly (int Tick, float Strength)[] AwakeningJolts =
    {
        (30, 5.5f),
        (80, 5.5f),
        (130, 6f),
        (180, 8f),
    };

    private void UpdateAwakeningSequence()
    {
        if ((NucleusPhase)_combatPhase == NucleusPhase.LairSeparation)
        {
            ResetAwakeningSequence();
            return;
        }

        if (!_awakeningInitialized)
        {
            FastForwardAwakeningSequence();
            return;
        }

        if (_awakeningComplete)
        {
            _pupilEmergence = 1f;
            return;
        }

        if (!_awakeningStarted)
        {
            _awakeningStarted = true;
            _awakeningTicks = 0;
            _awakeningJoltIndex = 0;
            if (Main.netMode != NetmodeID.Server)
                ScreenShakeSystem.ShakeAt(NPC.Center, 9f, 1000f);
        }

        _awakeningTicks++;
        int t = _awakeningTicks;

        ApplyAwakeningPose(t);

        while (_awakeningJoltIndex < AwakeningJolts.Length && t >= AwakeningJolts[_awakeningJoltIndex].Tick)
        {
            (int joltTick, float strength) = AwakeningJolts[_awakeningJoltIndex];
            _awakeningJoltIndex++;
            TriggerLidJolt(joltTick >= AwakeningTextureSwapEnd, strength);
        }

        if (t == AwakeningTotalTicks)
            TriggerPupilPop();

        if (t >= AwakeningTotalTicks)
        {
            FastForwardAwakeningSequence();
            if (Main.netMode == NetmodeID.Server)
                NPC.netUpdate = true;
        }
    }

    private void ApplyAwakeningPose(int tick)
    {
        _reviveEyeOpened = tick >= AwakeningTextureSwapEnd;
        int blinkProgress = Math.Max(0, tick - AwakeningShriekTicks) / BlinkEyeFrameTicks;
        _blinkEyeOpened = blinkProgress >= BlinkEyeFrameCount;
        _blinkEyeFrame = Math.Min(blinkProgress, BlinkEyeFrameCount - 1);
        _pupilEmergence = MathHelper.Clamp(
            (tick - AwakeningPupilStart) / (float)(AwakeningTotalTicks - AwakeningPupilStart), 0f, 1f);
    }

    private void ReceiveAwakeningProgress(int serverTick)
    {
        if (serverTick >= AwakeningTotalTicks)
        {
            FastForwardAwakeningSequence();
            return;
        }
        if (serverTick <= 0 || serverTick <= _awakeningTicks)
            return;

        _awakeningInitialized = true;
        _awakeningStarted = true;
        _awakeningTicks = serverTick;
        ApplyAwakeningPose(serverTick);
        while (_awakeningJoltIndex < AwakeningJolts.Length && AwakeningJolts[_awakeningJoltIndex].Tick <= serverTick)
            _awakeningJoltIndex++;
    }

    private void ResetAwakeningSequence()
    {
        _awakeningInitialized = true;
        _awakeningStarted = false;
        _awakeningComplete = false;
        _awakeningTicks = 0;
        _awakeningJoltIndex = 0;
        _blinkEyeFrame = 0;
        _pupilEmergence = 0f;
        _reviveEyeFrame = 0;
        _reviveEyeOpened = false;
        _blinkEyeOpened = false;
    }

    private void FastForwardAwakeningSequence()
    {
        _awakeningComplete = true;
        _awakeningStarted = true;
        _awakeningTicks = AwakeningTotalTicks;
        _awakeningJoltIndex = AwakeningJolts.Length;
        _pupilEmergence = 1f;
        _reviveEyeOpened = true;
        _blinkEyeOpened = true;
        _blinkEyeFrame = BlinkEyeFrameCount - 1;
        _reviveEyeFrame = ReviveEyeFrameCount - 1;
    }

    private void TriggerLidJolt(bool isFinal, float strength)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        ScreenShakeSystem.ShakeAt(NPC.Center, strength, 900f);
        SoundEngine.PlaySound(NightmaresNucleusSounds.LidStrain, NPC.Center);

        int count = isFinal ? 12 : 6;
        for (int i = 0; i < count; i++)
        {
            Dust dust = Dust.NewDustDirect(NPC.Center + new Vector2(-40f, -60f), 80, 90, DustID.Corruption);
            dust.velocity = new Vector2(Main.rand.NextFloat(-1.6f, 1.6f), Main.rand.NextFloat(-2.2f, -0.4f));
            dust.noGravity = !isFinal;
            dust.fadeIn = 1.1f;
        }
    }

    private void TriggerPupilPop()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        ScreenShakeSystem.ShakeAt(NPC.Center, 4f, 800f);
        for (int i = 0; i < 10; i++)
        {
            Dust dust = Dust.NewDustDirect(NPC.Center + new Vector2(-12f, -12f), 24, 24, DustID.PurpleTorch);
            dust.velocity = Main.rand.NextVector2Circular(2.4f, 2.4f);
            dust.noGravity = true;
            dust.fadeIn = 1.2f;
        }
    }

    private void StartPupilSnipeAnimation()
    {
        if (_pupilFullActive)
            return;
        _pupilSnipeActive = true;
        _pupilSnipeFrameIndex = 0;
        _pupilSnipeFrameCounter = 0;
    }

    private void StartPupilFullAnimation()
    {
        _pupilFullActive = true;
        _pupilFullFrame = 0;
        _pupilFullFrameCounter = 0;
        _pupilSnipeActive = false;
    }

    private void UpdatePupilSnipeAnimation()
    {
        if (_pupilFullActive || !_pupilSnipeActive)
            return;

        _pupilSnipeFrameCounter++;
        if (_pupilSnipeFrameCounter < WormholePupilSnipeFrameTicks)
            return;

        _pupilSnipeFrameCounter = 0;
        _pupilSnipeFrameIndex++;
        if (_pupilSnipeFrameIndex >= WormholePupilSnipeSequence.Length)
        {
            _pupilSnipeActive = false;
            _pupilSnipeFrameIndex = WormholePupilSnipeSequence.Length - 1;
        }
    }

    private void UpdatePupilFullAnimation()
    {
        if (!_pupilFullActive)
            return;

        _pupilFullFrameCounter++;
        if (_pupilFullFrameCounter < WormholePupilFrameTicks)
            return;

        _pupilFullFrameCounter = 0;
        _pupilFullFrame++;
        if (_pupilFullFrame >= WormholePupilFrameCount)
        {
            _pupilFullActive = false;
            _pupilFullFrame = WormholePupilFrameCount - 1;
        }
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
        if (player == null)
            return;

        Vector2 dir = (NPC.Center - player.Center).SafeNormalize(Vector2.UnitX);
        _lastHitKickDir = dir;
        // 即使玩家/弹幕本帧已失效也要把伤害登记进延迟队列，否则 StrikeNPC 扣掉的血不会回填、
        // 致死伤害也会被吞掉，导致跳过死亡演出。
        QueueDelayedHit(damageDone, hit.HitDirection);
    }

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (projectile == null)
            return;

        Vector2 dir = (NPC.Center - projectile.Center).SafeNormalize(Vector2.Zero);
        if (dir.LengthSquared() < 1e-4f)
        {
            dir = projectile.velocity.SafeNormalize(Vector2.UnitX);
        }
        _lastHitKickDir = dir;
        // 注意：Projectile.OnHitNPC 先于本钩子执行；若弹幕在 OnHitNPC 里调用了 Kill()，
        // 这里 projectile.active 已经是 false，不能因此跳过 QueueDelayedHit。
        QueueDelayedHit(damageDone, hit.HitDirection);
    }

    private void UpdateEyeTracking()
    {
        NPCUtils.TargetIfRequired(this);
        var target = NPCUtils.GetTargetPlayer(NPC.target);
        Vector2 desiredEyeOffset = Vector2.Zero;
        Vector2 desiredPupilOffset = Vector2.Zero;

        bool tracking = _awakeningComplete && !IsLaserVisualActive && target != null && target.active && !target.dead;
        if (tracking)
        {
            Vector2 eyeBaseWorld = NPC.Center + new Vector2(BossDrawOffsetX + EyeBallBaseOffsetX, BossDrawOffsetY + EyeBallBaseOffsetY);
            Vector2 dir = (target.Center - eyeBaseWorld).SafeNormalize(Vector2.Zero);
            desiredEyeOffset = dir * EyeBallTrackRadius;
            desiredPupilOffset = dir * PupilTrackRadius;
        }

        float eyeLerp = tracking ? EyeBallFollowSpeed : EyeBallCenteringSpeed;
        float pupilLerp = tracking ? PupilFollowSpeed : PupilCenteringSpeed;
        EyeBallOffset = Vector2.Lerp(EyeBallOffset, desiredEyeOffset, eyeLerp);
        PupilOffset = Vector2.Lerp(PupilOffset, desiredPupilOffset, pupilLerp);

        if (_finalTransitionVisualTicks > 0)
        {
            float time = (float)Main.GameUpdateCount * 0.72f + NPC.whoAmI;
            Vector2 tremor = new Vector2(System.MathF.Sin(time), System.MathF.Cos(time * 1.37f)) * 3.5f;
            EyeBallOffset += tremor;
            PupilOffset -= tremor * 1.4f;
        }
    }
}
