using System.Text.Json;
using LuxcinderDevTools.Adapters;
using LuxcinderDevTools.Reload;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace LuxcinderDevTools.UI;

public sealed class DevPanelSystem : ModSystem
{
    internal static DevPanelSystem Instance { get; private set; }
    private UserInterface _interface;
    private DevPanel _panel;
    private ModKeybind _toggle;
    private MonoMod.RuntimeDetour.Hook _inputHook;
    internal bool Visible { get; private set; }
    internal bool CapturesInput => !Main.gameMenu && (Visible || _releaseGuard);
    private bool _releaseGuard;
    internal string LastMessage { get; private set; } = "";
    internal string HeroStatus { get; set; } = "HERO’s Mod：未加载，使用 F10";
    internal void Notify(string message) => LastMessage = message;

    public override void Load()
    {
        Instance = this;
        _inputHook = new MonoMod.RuntimeDetour.Hook(typeof(UserInterface).GetMethod(nameof(UserInterface.Update)), (Action<Action<UserInterface, GameTime>, UserInterface, GameTime>)GuardInterface);
        if (!Main.dedServ) _toggle = KeybindLoader.RegisterKeybind(Mod, "ToggleDevelopmentPanel", "F10");
    }

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        _interface = new UserInterface();
        _panel = new DevPanel(); _panel.Activate();
        _interface.SetState(_panel);
        HeroAdapter.Register(Mod, this);
    }

    internal void Toggle()
    {
        if (Main.gameMenu) return;
        Visible = !Visible; _releaseGuard = true;
        if (Visible && !BridgeClient.Connected) BridgeClient.Connect();
        if (Visible && BridgeClient.Connected) BridgeClient.Send("toolbox.close-panels");
    }

    internal void GiveToolbox()
    {
        int type = ModContent.ItemType<Items.DevelopmentToolbox>();
        if (!Main.LocalPlayer.HasItem(type))
            Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_Misc("DevelopmentToolbox"), type);
        LastMessage = "工具箱已在背包中；使用物品或 F10 打开同一面板。";
    }

    internal void Execute(string command)
    {
        try
        {
            var reload = HotReloadSystem.Instance;
            switch (command)
            {
                case "reload": reload.Refresh(); LastMessage = "已排队刷新，稍后查看状态"; break;
                case "disable": reload.Disable(); LastMessage = "监听已停止，资源与参数已恢复"; break;
                case "save": reload.SaveCurrentTuning(); LastMessage = "当前参数已保存至独立开发配置"; break;
                case "connect":
                    if (reload.Enabled) reload.Disable();
                    if (BridgeClient.Connect()) reload.Enable();
                    LastMessage = BridgeClient.Status; break;
                default:
                    var reply = BridgeClient.Send(command); LastMessage = reply.Message;
                    if (reply.Ok && command is "toolbox.missions" or "toolbox.dialogue") Visible = false;
                    break;
            }
        }
        catch (Exception ex) { LastMessage = ex.GetBaseException().Message; Mod.Logger.Warn("[DevPanel] " + LastMessage); }
    }

    internal void Adjust(string key, float delta)
    {
        BridgeReply reply = BridgeClient.Send("snapshot");
        if (!reply.Ok) { LastMessage = reply.Message; return; }
        var values = JsonSerializer.Deserialize<Dictionary<string, float>>(reply.Data.GetProperty("tuning").GetRawText());
        if (values == null || !values.ContainsKey(key)) return;
        values[key] = MathF.Round(values[key] + delta, 3);
        var applied = BridgeClient.Send("tuning.apply", JsonSerializer.Serialize(values));
        LastMessage = applied.Ok ? $"{key} = {values[key]:0.###}（临时；点击保存写入配置）" : applied.Message;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.dedServ) return;
        if (_toggle?.JustPressed == true) Toggle();
        if (Visible && Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape)
            && !Main.oldKeyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape)) Visible = false;
        if (CapturesInput) CaptureControls();
        if (Visible && !Main.gameMenu) _interface?.Update(gameTime);
        if (!Main.mouseLeft && !Main.mouseRight) _releaseGuard = false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.gameMenu) return;
        // Legacy layers often update while drawing. Mask their pointer state, too.
        for (int i = 0; i < layers.Count; i++)
        {
            var original = layers[i];
            layers[i] = new LegacyGameInterfaceLayer(original.Name, () =>
            {
                if (!CapturesInput) return original.Draw();
                bool left = Main.mouseLeft, right = Main.mouseRight, lr = Main.mouseLeftRelease, rr = Main.mouseRightRelease;
                int x = Main.mouseX, y = Main.mouseY;
                try
                {
                    Main.mouseLeft = Main.mouseRight = Main.mouseLeftRelease = Main.mouseRightRelease = false;
                    Main.mouseX = Main.mouseY = -10000;
                    CaptureControls();
                    return original.Draw();
                }
                finally { Main.mouseLeft = left; Main.mouseRight = right; Main.mouseLeftRelease = lr; Main.mouseRightRelease = rr; Main.mouseX = x; Main.mouseY = y; }
            }, InterfaceScaleType.UI);
        }
        layers.Add(new LegacyGameInterfaceLayer("LuxcinderDevTools: Panel", () =>
        {
            if (Visible) _interface?.Draw(Main.spriteBatch, Main.gameTimeCache);
            return true;
        }, InterfaceScaleType.UI));
    }

    private void GuardInterface(Action<UserInterface, GameTime> orig, UserInterface self, GameTime time)
    {
        if (!CapturesInput || ReferenceEquals(self, _interface)) orig(self, time);
    }

    internal static void CaptureControls()
    {
        Main.LocalPlayer.mouseInterface = true;
        Main.LocalPlayer.controlUseItem = Main.LocalPlayer.controlUseTile = false;
        Main.playerInventory = false;
        Terraria.GameInput.PlayerInput.LockVanillaMouseScroll("LuxcinderWorkbench");
    }
    public override void OnWorldUnload() { _panel?.Save(); Visible = false; _releaseGuard = false; }
    public override void Unload()
    {
        _inputHook?.Dispose(); _inputHook = null;
        _panel?.Save();
        HeroAdapter.Reset();
        Visible = false; _interface?.SetState(null); _interface = null; _panel = null; _toggle = null; Instance = null;
    }
}
