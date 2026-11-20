using Terraria;
using Terraria.ModLoader;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;

namespace Luxcinder.Content.MainDialogueSystem.Runtime;

public sealed class DialogueLockPlayer : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    private bool IsBlockingItems => DialogueAPI.IsActive &&
        !PortraitResolver.AllowGameplayActions(DialogueAPI.TargetNPC, DialogueAPI.State?.Script?.SourcePath);

    public override void SetControls()
    {
        if (!IsBlockingItems)
            return;

        // Dialogue profiles can restrict item use without taking over movement controls.
        Player.controlUseItem = false;
        Player.controlUseTile = false;
        Player.releaseUseItem = true;
        Player.releaseUseTile = true;
    }

    public override void PreUpdate()
    {
        if (!IsBlockingItems)
            return;

        Player.itemAnimation = 0;
        Player.itemTime = 0;
    }
}
