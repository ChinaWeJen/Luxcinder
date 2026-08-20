using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private void UpdateReviveEyeAnimation()
    {
        if ((NucleusPhase)_combatPhase == NucleusPhase.LairSeparation)
        {
            if (!_reviveEyeOpened)
            {
                _reviveEyeFrame = 0;
                _reviveEyeFrameCounter = 0;
            }
            return;
        }

        if (_reviveEyeOpened)
        {
            _reviveEyeFrame = ReviveEyeFrameCount - 1;
            return;
        }

        _reviveEyeFrameCounter++;
        if (_reviveEyeFrameCounter < ReviveEyeFrameTicks)
            return;

        _reviveEyeFrameCounter = 0;
        _reviveEyeFrame++;
        if (_reviveEyeFrame >= ReviveEyeFrameCount - 1)
        {
            _reviveEyeFrame = ReviveEyeFrameCount - 1;
            _reviveEyeOpened = true;
        }
    }

    private void UpdateBlinkEyeAnimation()
    {
        if ((NucleusPhase)_combatPhase == NucleusPhase.LairSeparation)
        {
            _blinkEyeFrame = 0;
            _blinkEyeFrameCounter = 0;
            _blinkEyeOpened = false;
            return;
        }

        if (_blinkEyeOpened)
        {
            _blinkEyeFrame = BlinkEyeFrameCount - 1;
            return;
        }

        _blinkEyeFrameCounter++;
        if (_blinkEyeFrameCounter < BlinkEyeFrameTicks)
            return;

        _blinkEyeFrameCounter = 0;
        _blinkEyeFrame++;
        if (_blinkEyeFrame >= BlinkEyeFrameCount - 1)
        {
            _blinkEyeFrame = BlinkEyeFrameCount - 1;
            _blinkEyeOpened = true;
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
