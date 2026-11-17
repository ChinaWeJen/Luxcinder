using LuxcinderDevTools.UI;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace LuxcinderDevTools.Adapters;

internal static class HeroAdapter
{
    private const string Permission = "LuxcinderDevTools.OpenPanel";
    private static bool _registered, _allowed;

    internal static void Register(Mod owner, DevPanelSystem panel)
    {
        if (_registered || Main.dedServ || !ModLoader.TryGetMod("HEROsMod", out Mod hero)) return;
        if (hero.Version < new Version(0, 4, 18, 1))
        { panel.HeroStatus = "HERO’s Mod 版本较旧；请使用 F10"; return; }
        try
        {
            Action<bool> permissionUpdated = allowed =>
            {
                _allowed = allowed;
                if (!allowed && Main.netMode != NetmodeID.SinglePlayer && panel.Visible) panel.Toggle();
            };
            hero.Call("AddPermission", Permission, "Luxcinder 开发面板", permissionUpdated);
            hero.Call("AddSimpleButton", Permission, TextureAssets.Item[ItemID.Wrench],
                (Action)(() =>
                {
                    try { if (Main.netMode == NetmodeID.SinglePlayer || _allowed) panel.Toggle(); }
                    catch (Exception ex) { owner.Logger.Warn("[HeroAdapter] " + ex.Message); }
                }), permissionUpdated, (Func<string>)(() => "Luxcinder 开发工具（F10）"));
            _registered = true;
            panel.HeroStatus = "HERO’s Mod：扩展入口已注册";
        }
        catch (Exception ex)
        { owner.Logger.Warn("[HeroAdapter] " + ex.Message); panel.HeroStatus = "HERO 扩展注册失败；使用 F10"; }
    }

    internal static void Reset() { _registered = false; _allowed = false; }
}
