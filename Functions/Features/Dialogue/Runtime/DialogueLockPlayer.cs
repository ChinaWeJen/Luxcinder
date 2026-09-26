using Terraria;
using Terraria.ModLoader;
using Luxcinder.Configs;

namespace Luxcinder.Functions.Features.Dialogue.Runtime;

public sealed class DialogueLockPlayer : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    private bool IsBlocking => DialogueAPI.IsActive;

    public override void SetControls()
    {
        if (!IsBlocking)
            return;

        Player.controlLeft = false;
        Player.controlRight = false;
        Player.controlUp = false;
        Player.controlDown = false;
        Player.controlJump = false;
        Player.controlDownHold = false;
        Player.controlHook = false;
        Player.controlMount = false;
        Player.controlThrow = false;
        Player.controlQuickHeal = false;
        Player.controlQuickMana = false;
        Player.controlTorch = false;

        var cfg = LuxcinderClientConfig.Instance;
        if (cfg?.RaniaEnableDrag != true)
        {
            Player.controlUseItem = false;
            Player.controlUseTile = false;
            Player.releaseUseItem = true;
            Player.releaseUseTile = true;
        }

        if (Player.velocity.X != 0 && !Player.mount.Active)
        {
            Player.velocity.X *= 0.85f;
            if (System.Math.Abs(Player.velocity.X) < 0.1f)
                Player.velocity.X = 0f;
        }

        if (Main.myPlayer == Player.whoAmI)
            Main.LocalPlayer.mouseInterface = true;
    }

    public override void PreUpdate()
    {
        if (!IsBlocking)
            return;

        Player.itemAnimation = 0;
        Player.itemTime = 0;
    }
}
