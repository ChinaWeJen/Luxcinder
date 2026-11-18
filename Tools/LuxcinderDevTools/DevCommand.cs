using LuxcinderDevTools.UI;
using LuxcinderDevTools.Reload;
using Terraria.ModLoader;

namespace LuxcinderDevTools;

public sealed class DevCommand : ModCommand
{
    public override string Command => "luxdev";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/luxdev [toolbox|reload|status|reset|ritual]";
    public override string Description => "Open the independent development panel.";
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0) { DevPanelSystem.Instance.Toggle(); return; }
        if (args[0] == "toolbox") { DevPanelSystem.Instance.GiveToolbox(); caller.Reply(DevPanelSystem.Instance.LastMessage); return; }
        if (args[0] == "status") { caller.Reply(HotReloadSystem.Instance?.Status ?? "Not ready"); return; }
        string action = args[0] switch { "reload" => "reload", "reset" => "disable", "ritual" => "boss.ritual", _ => "" };
        if (action.Length == 0) { caller.Reply(Usage); return; }
        DevPanelSystem.Instance.Execute(action);
        caller.Reply(DevPanelSystem.Instance.LastMessage);
    }
}
