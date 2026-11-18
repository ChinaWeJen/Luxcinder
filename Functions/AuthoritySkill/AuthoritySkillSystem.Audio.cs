using Luxcinder.Content.NPCs.Bosses.AquariusMirus;
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;


namespace Luxcinder.Functions.AuthoritySkill;

public sealed partial class AuthoritySkillSystem
{
    private static SlotId? _laserSoundSlot;
    private static bool _failureSoundPlayed;
    private static bool _wallResolutionSoundPlayed;

    private static bool TryGetLaserAudio(out Vector2 position, out float volume)
    {
        position = Vector2.Zero;
        volume = 0f;
        if (Main.dedServ || Main.gameMenu || !IsLocalParticipant || Main.LocalPlayer.dead || !TryGetBoss(out _))
            return false;

        // Share the visual timeline: a resting orb is silent, including the intro.
        GetLightPath(out Vector2 from, out Vector2 to, out float beam, out _);
        if (beam <= 0f) return false;
        position = Vector2.Lerp(from, to, 0.5f);
        volume = (AquariusTuning.Current.LaserVolume / 0.60f) * (beam < 0.5f ? AquariusTuning.Current.PreviewGain : 1f);
        return true;
    }

    private static void UpdatePresentationAudio()
    {
        if (Main.dedServ) return;
        if (TryGetLaserAudio(out Vector2 position, out float volume))
        {
            if (_laserSoundSlot.HasValue && SoundEngine.TryGetActiveSound(_laserSoundSlot.Value, out ActiveSound sound))
            {
                sound.Position = position;
                sound.Volume = volume;
            }
            else
            {
                int encounter = _session.Id;
                _laserSoundSlot = SoundEngine.PlaySound(AquariusMirusSounds.LaserLoop, position, active =>
                {
                    if (_session == null || _session.Id != encounter
                        || !TryGetLaserAudio(out Vector2 current, out float gain)) return false;
                    active.Position = current;
                    active.Volume = gain;
                    return true;
                });
            }
        }
        else StopLaserSound();

        if (!IsLocalParticipant || Main.gameMenu || Main.LocalPlayer.dead || !TryGetBoss(out _)) return;
        if (_session.Phase == RitualPhase.Failure && _session.PhaseTick >= RitualSession.FailureChargeTicks
            && !_failureSoundPlayed)
        {
            _failureSoundPlayed = true;
            // The enclosure-wide blast has no distance attenuation; retain the complete one-shot tail.
            SoundEngine.PlaySound(AquariusMirusSounds.Shockwave with { Volume = AquariusTuning.Current.ShockwaveVolume });
        }
        if (!_wallResolutionSoundPlayed && _session.Phase == RitualPhase.Failure
            && _session.PhaseTick >= RitualSession.PenaltyTick)
        {
            _wallResolutionSoundPlayed = true;
            SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.7f, Pitch = 0.15f }, GetGem());
        }
        else if (!_wallResolutionSoundPlayed && _session.Phase == RitualPhase.Success && _session.PhaseTick >= 12)
        {
            _wallResolutionSoundPlayed = true;
            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.45f, Pitch = 0.3f }, GetGem());
        }
    }

    private static void StopLaserSound()
    {
        if (!Main.dedServ && _laserSoundSlot.HasValue
            && SoundEngine.TryGetActiveSound(_laserSoundSlot.Value, out ActiveSound sound)) sound.Stop();
        _laserSoundSlot = null;
    }

#if !LUXCINDER_PRODUCTION
    internal static void PrepareAudioReload() => StopLaserSound();
#endif

    private static void ResetPresentationAudio()
    {
        StopLaserSound();
        _failureSoundPlayed = false;
        _wallResolutionSoundPlayed = false;
    }
}
