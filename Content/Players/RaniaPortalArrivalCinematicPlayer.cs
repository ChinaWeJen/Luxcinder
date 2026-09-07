#nullable enable
using System;
using Luxcinder.Content.Effects;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

public sealed class RaniaPortalArrivalCinematicPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (!IsParticipating())
            return;

        if (Player.whoAmI == Main.myPlayer)
        {
            Main.playerInventory = false;
            Main.mapFullscreen = false;
            PlayerInput.Triggers.JustPressed.Reset();
            PlayerInput.Triggers.JustReleased.Reset();
        }

        Player.controlLeft = false;
        Player.controlRight = false;
        Player.controlUp = false;
        Player.controlDown = false;
        Player.controlJump = false;
        Player.controlUseItem = false;
        Player.controlUseTile = false;
        Player.controlHook = false;
        Player.controlMount = false;
        Player.controlQuickHeal = false;
        Player.controlQuickMana = false;
        Player.controlThrow = false;
        Player.controlInv = false;
        Player.controlTorch = false;
        Player.controlMap = false;
        Player.controlSmart = false;
        Player.controlCreativeMenu = false;
        Player.controlDownHold = false;
        Player.mapZoomIn = false;
        Player.mapZoomOut = false;
        Player.mapAlphaUp = false;
        Player.mapAlphaDown = false;
        Player.mapFullScreen = false;
        Player.mapStyle = false;
    }

    public override bool CanUseItem(Item item) => !IsParticipating();

    public override void PostUpdate()
    {
        if (!IsParticipating())
            return;

        Player.immune = true;
        Player.immuneNoBlink = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 2);
        Player.noFallDmg = true;
    }

    private bool IsParticipating()
    {
        return RaniaPortalArrivalCinematicSystem.IsActiveFor(Player);
    }
}
