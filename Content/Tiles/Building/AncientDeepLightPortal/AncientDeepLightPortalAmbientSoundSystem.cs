#nullable enable
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalAmbientSoundSystem : ModSystem
{
    private SlotId? _ambientSoundSlot;

    public override void PostUpdateEverything()
    {
        float gain = PortalCollapseSystem.AmbientGain;
        if (Main.dedServ || gain <= 0f || !TryGetActivePortalPosition(out Vector2 portalPosition))
        {
            StopAmbientSound();
            return;
        }

        if (_ambientSoundSlot.HasValue &&
            SoundEngine.TryGetActiveSound(_ambientSoundSlot.Value, out ActiveSound? activeSound) &&
            activeSound != null)
        {
            activeSound.Position = portalPosition;
            activeSound.Volume = AncientDeepLightPortalSounds.AmbientSound.Volume * gain;
            return;
        }

        _ambientSoundSlot = SoundEngine.PlaySound(
            AncientDeepLightPortalSounds.AmbientSound with { Volume = AncientDeepLightPortalSounds.AmbientSound.Volume * gain },
            portalPosition,
            sound =>
            {
                if (!TryGetActivePortalPosition(out Vector2 currentPosition))
                    return false;

                sound.Position = currentPosition;
                return true;
            });
        if (_ambientSoundSlot.HasValue)
            AncientDeepLightPortalSounds.SetAmbientSlot(_ambientSoundSlot.Value);
    }

    public override void UpdateUI(GameTime gameTime)
    {
        AncientDeepLightPortalSounds.UpdateMaskPause();
    }

    public override void OnWorldUnload()
    {
        StopAmbientSound();
    }

    public override void Unload()
    {
        StopAmbientSound();
    }

    private static bool TryGetActivePortalPosition(out Vector2 position)
    {
        position = default;
        if (Main.gameMenu ||
            !PortalCollapseSystem.HasPower ||
            !LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int topLeftX, out int topLeftY))
        {
            return false;
        }

        Point topLeft = new(topLeftX, topLeftY);
        if (!AncientDeepLightPortalShared.TryGetTopLeft(
                topLeft.X,
                topLeft.Y,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point actualTopLeft) ||
            actualTopLeft != topLeft)
        {
            return false;
        }

        position = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        return true;
    }

    private void StopAmbientSound()
    {
        if (_ambientSoundSlot.HasValue &&
            SoundEngine.TryGetActiveSound(_ambientSoundSlot.Value, out ActiveSound? activeSound) &&
            activeSound != null)
        {
            activeSound.Stop();
        }

        _ambientSoundSlot = null;
        AncientDeepLightPortalSounds.ClearAmbientSlot();
    }
}
