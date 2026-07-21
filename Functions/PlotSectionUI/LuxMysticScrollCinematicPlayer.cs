using System;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.PlotSectionUI;

public sealed class LuxMysticScrollCinematicPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (!IsLocalCinematicActive())
            return;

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
    }

    public override bool CanUseItem(Item item)
    {
        return !IsLocalCinematicActive();
    }

    public override void PostUpdate()
    {
        if (!IsLocalCinematicActive())
            return;

        Player.immune = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 2);
        Player.noFallDmg = true;
    }

    private bool IsLocalCinematicActive()
    {
        return Player.whoAmI == Main.myPlayer && LuxMysticScrollCinematicSystem.IsActive;
    }
}
