using Luxcinder.Content.Items.Mission;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

public sealed class IceDaggerPlayer : ModPlayer
{
    private const int RampTicks = 25 * 60;
    private const int DecayTicks = 4 * 60;

    public float SpeedProgress { get; private set; }

    public override void PostUpdate()
    {
        bool isContinuouslyUsing =
            Player.active &&
            !Player.dead &&
            !Player.CCed &&
            !Player.noItems &&
            Player.controlUseItem &&
            Player.HeldItem?.ModItem is IceDagger;

        float change = isContinuouslyUsing
            ? 1f / RampTicks
            : -1f / DecayTicks;

        SpeedProgress = MathHelper.Clamp(SpeedProgress + change, 0f, 1f);
    }

    public override void UpdateDead()
    {
        SpeedProgress = 0f;
    }
}
