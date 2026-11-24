using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private SlotId? _ambienceSoundSlot;
    private SlotId? _laserLoopSoundSlot;
    private bool _hadActiveLaserBeam;
    private int _lastAudioPhase = -1;

    private void UpdateBossAudio()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        EnsureAmbienceSound();
        UpdatePhaseRoar();

        bool hasActiveLaserBeam = HasActiveOwnedLaserBeam();
        if (hasActiveLaserBeam && !_hadActiveLaserBeam)
            SoundEngine.PlaySound(NightmaresNucleusSounds.LaserFire, NPC.Center);

        if (hasActiveLaserBeam)
            EnsureLaserLoopSound();
        else
            StopTrackedSound(ref _laserLoopSoundSlot);

        _hadActiveLaserBeam = hasActiveLaserBeam;
    }

    private void EnsureAmbienceSound()
    {
        if (TryUpdateTrackedSound(_ambienceSoundSlot))
            return;

        _ambienceSoundSlot = SoundEngine.PlaySound(
            NightmaresNucleusSounds.Ambience,
            NPC.Center,
            sound =>
            {
                if (!NPC.active)
                    return false;

                sound.Position = NPC.Center;
                return true;
            });
    }

    private void EnsureLaserLoopSound()
    {
        if (TryUpdateTrackedSound(_laserLoopSoundSlot))
            return;

        _laserLoopSoundSlot = SoundEngine.PlaySound(
            NightmaresNucleusSounds.LaserLoop,
            NPC.Center,
            sound =>
            {
                if (!NPC.active || !HasActiveOwnedLaserBeam())
                    return false;

                sound.Position = NPC.Center;
                return true;
            });
    }

    private bool TryUpdateTrackedSound(SlotId? slot)
    {
        if (!slot.HasValue || !SoundEngine.TryGetActiveSound(slot.Value, out ActiveSound sound))
            return false;

        sound.Position = NPC.Center;
        return true;
    }

    private void UpdatePhaseRoar()
    {
        int currentPhase = _combatPhase;
        if (_lastAudioPhase < 0)
        {
            _lastAudioPhase = currentPhase;
            return;
        }

        if (currentPhase == _lastAudioPhase)
            return;

        _lastAudioPhase = currentPhase;
        NucleusPhase phase = (NucleusPhase)currentPhase;
        if (phase == NucleusPhase.FirstPhase)
            SoundEngine.PlaySound(NightmaresNucleusSounds.Shriek, NPC.Center);
        else if (phase == NucleusPhase.SecondPhase)
            SoundEngine.PlaySound(NightmaresNucleusSounds.Roar, NPC.Center);
    }

    private bool HasActiveOwnedLaserBeam()
    {
        int laserType = ModContent.ProjectileType<NightmareLaserBeam>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active || projectile.type != laserType)
                continue;

            if (projectile.ModProjectile is NightmareLaserBeam beam && beam.IsOwnedBy(NPC.whoAmI) && !beam.IsPreview)
                return true;
        }

        return false;
    }

    private void StopBossAudio()
    {
        StopTrackedSound(ref _ambienceSoundSlot);
        StopTrackedSound(ref _laserLoopSoundSlot);
        _hadActiveLaserBeam = false;
    }

    private static void StopTrackedSound(ref SlotId? slot)
    {
        if (slot.HasValue && SoundEngine.TryGetActiveSound(slot.Value, out ActiveSound sound))
            sound.Stop();

        slot = null;
    }
}
