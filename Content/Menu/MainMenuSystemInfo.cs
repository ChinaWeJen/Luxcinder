#nullable enable
using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Social;
using Terraria.Social.Steam;

namespace Luxcinder.Content.Menu;

internal static class MainMenuSystemInfo
{
    private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
    private const string VersionGuide = "https://github.com/tModLoader/tModLoader/wiki/tModLoader-guide-for-players#beta-branches";
    private const string PatreonUrl = "https://www.patreon.com/tModLoader";
    private static readonly FieldInfo? NewsCheckedField = typeof(Main).GetField("newsChecked", StaticPrivate);
    private static readonly FieldInfo? NewsTitleField = typeof(Main).GetField("newsText", StaticPrivate);
    private static readonly FieldInfo? NewsUrlField = typeof(Main).GetField("newsURL", StaticPrivate);
    private static readonly FieldInfo? NewsUnreadField = typeof(Main).GetField("newsIsNew", StaticPrivate);
    private static readonly FieldInfo? ActiveModPackField = typeof(ModLoader).Assembly
        .GetType("Terraria.ModLoader.Core.ModOrganizer")?.GetField("ModPackActive", StaticPrivate);
    private static readonly Action<Color>? CheckNews = typeof(Main).GetMethod("HandleNews", StaticPrivate)
        ?.CreateDelegate<Action<Color>>();

    public static void Load()
    {
        On_Main.DrawVersionNumber += MoveCornerText;
        On_Main.DrawSocialMediaButtons += MoveCornerLinks;
        On_Main.DrawtModLoaderSocialMediaButtons += MoveCornerLinks;
    }

    public static void Unload()
    {
        On_Main.DrawVersionNumber -= MoveCornerText;
        On_Main.DrawSocialMediaButtons -= MoveCornerLinks;
        On_Main.DrawtModLoaderSocialMediaButtons -= MoveCornerLinks;
    }

    private static bool IsLuxcinderHome => Main.menuMode == 0 && MenuLoader.CurrentMenu is LuxcinderModMenu;

    private static void MoveCornerLinks(On_Main.orig_DrawSocialMediaButtons original, Color color, float offset)
    {
        if (!IsLuxcinderHome)
            original(color, offset);
    }

    private static void MoveCornerLinks(On_Main.orig_DrawtModLoaderSocialMediaButtons original, Color color, float offset)
    {
        if (!IsLuxcinderHome)
            original(color, offset);
    }

    public static int LinkCount => Main.TitleLinks.Count + (Main.tModLoaderTitleLinks?.Count ?? 0);

    public static TitleLinkButton GetLink(int index) => index < Main.TitleLinks.Count
        ? Main.TitleLinks[index]
        : Main.tModLoaderTitleLinks[index - Main.TitleLinks.Count];

    private static void MoveCornerText(On_Main.orig_DrawVersionNumber original, Color color, float offset)
    {
        if (!IsLuxcinderHome ||
            CheckNews == null || NewsCheckedField == null || NewsTitleField == null || NewsUrlField == null)
        {
            original(color, offset);
            return;
        }

        // The native news routine starts its request and returns before drawing on its first call.
        if (NewsCheckedField.GetValue(null) is false)
            CheckNews(color);
    }

    public static string VersionActionLabel => Language.GetTextValue("tModLoader.SwitchVersionInfoButton");
    public static bool ShowPatreon => SocialAPI.Mode != SocialMode.Steam;
    public static bool HasNewsLink => NewsUrlField?.GetValue(null) is string;

    public static string GetVersionText()
    {
        string text = $"Terraria {Main.versionNumber}\n{ModLoader.versionedName}";
        if (ActiveModPackField?.GetValue(null) is string pack)
            text += "\n" + Language.GetTextValue("tModLoader.CurrentModPack", Path.GetFileName(pack));
        return text;
    }

    public static string GetNewsText()
    {
        string title = NewsTitleField?.GetValue(null) as string ?? Language.GetTextValue("tModLoader.LatestNewsChecking");
        return Language.GetTextValue("tModLoader.LatestNews", title);
    }

    public static string GetPatreonText() => Language.GetTextValue("tModLoader.PatreonSupport") + "patreon.com/tModLoader";

    public static void OpenVersionInfo()
    {
        if (SteamedWraps.SteamClient)
            Main.menuMode = 10029; // Native tModLoader version selection screen.
        else
            Utils.OpenToURL(VersionGuide);
    }

    public static void OpenNews()
    {
        if (NewsUrlField?.GetValue(null) is string url &&
            Uri.TryCreate(url, UriKind.Absolute, out Uri? news) && news.Scheme is "http" or "https")
        {
            Utils.OpenToURL(url);
            NewsUnreadField?.SetValue(null, false);
        }
    }

    public static void OpenPatreon() => Utils.OpenToURL(PatreonUrl);
}
