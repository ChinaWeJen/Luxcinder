#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug.Dialogue;

public sealed class RaniaFaceCommand : ModCommand
{
    public override string Command => "raniaface";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/raniaface status|once|double|step|pose <name>|pause|resume|speed <n>|seed <n>|masks [on|off]|gaze <auto|focus|idle|eight-way direction>";
    public override string Description => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.RaniaFace.Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        var face = FacialAvatarResources.ActiveRenderer;
        if (face == null)
        { caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.RaniaFace.OpenPortrait")); return; }
        face.TryDebug(args.Length > 0 ? args[0] : "status", args.Length > 1 ? args[1] : null, out string message);
        caller.Reply(message);
    }
}
#endif
