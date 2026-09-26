using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed class AuthoritySkillPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (!AuthoritySkillSystem.IsActive || Player.whoAmI != Main.myPlayer)
            return;

        PlayerInput.Triggers.JustPressed.Reset();
        PlayerInput.Triggers.JustReleased.Reset();
        Player.controlLeft = false;
        Player.controlRight = false;
        Player.controlUp = false;
        Player.controlDown = false;
        Player.controlJump = false;
        Player.controlUseItem = false;
        Player.controlUseTile = false;
        Player.controlHook = false;
        Player.controlMount = false;
        Player.controlThrow = false;
        Player.controlInv = false;
        Player.controlMap = false;
        Player.controlTorch = false;
        Player.velocity.X *= 0.85f;
        Main.LocalPlayer.mouseInterface = true;
    }

    public override void PreUpdate()
    {
        if (!AuthoritySkillSystem.IsActive || Player.whoAmI != Main.myPlayer)
            return;
        Player.itemAnimation = 0;
        Player.itemTime = 0;
    }
}
