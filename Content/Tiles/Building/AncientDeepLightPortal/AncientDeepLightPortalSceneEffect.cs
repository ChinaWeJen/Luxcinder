#nullable enable
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalSceneEffect : ModSceneEffect
{
    private bool _playerWasInRange;

    public override SceneEffectPriority Priority => SceneEffectPriority.Event;

    public override int Music => AncientDeepLightPortalMusicSystem.MusicSlot;

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || Main.gameMenu || player == null || !player.active || player.dead ||
            !AncientDeepLightPortalMusicSystem.IsPlaybackWindowActive ||
            !PortalCollapseSystem.HasPower ||
            !LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int topLeftX, out int topLeftY) ||
            OlympusRangeMusicSystem.IsOutsideOlympusPortalValley(player, topLeftX + AncientDeepLightPortalShared.OriginX))
        {
            _playerWasInRange = false;
            return false;
        }

        Point topLeft = new(topLeftX, topLeftY);
        Vector2 portalCenter = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        float rangeTiles = _playerWasInRange
            ? AncientDeepLightPortalMusicSystem.ExitRangeTiles
            : AncientDeepLightPortalMusicSystem.EnterRangeTiles;
        float rangePixels = rangeTiles * 16f;

        _playerWasInRange = Vector2.DistanceSquared(player.Center, portalCenter) <= rangePixels * rangePixels;
        return _playerWasInRange;
    }
}
