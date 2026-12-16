#nullable enable
using System;
using System.IO;
using System.Reflection;
using Luxcinder.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.UI.Chat;

namespace Luxcinder.Content.Menu;

internal sealed class MainMenuDiscoveryHint(Mod mod, Preferences preferences)
{
    private const string VisitedKey = "LuxcinderMenuVisited";
    private const int ArrowWidth = 38;
    private const int ArrowHeight = 24;
    private const int ArrowCenterInset = 42;
    private const int TextOffsetLeft = 29;
    private const int TextGap = 4;
    // MenuLoader has no public API for requesting an arbitrary theme.
    private static readonly FieldInfo? PendingMenu = typeof(MenuLoader).GetField("switchToMenu", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly FieldInfo? KnownMenus = typeof(MenuLoader).GetField("KnownMenuSaveString", BindingFlags.Static | BindingFlags.NonPublic);

    private bool _visited = preferences.Get(VisitedKey, false);
    private bool _checkedHistory;
    private Asset<Texture2D>? _arrow;

    internal void RecordVisit()
    {
        if (_visited)
            return;

        _visited = true;
        preferences.Put(VisitedKey, true);
        if (!preferences.Save())
            mod.Logger.Warn("Could not save the Luxcinder menu visit.");
    }

    internal Rectangle GetArrowBounds(Rectangle viewport, float seconds)
    {
        if (_visited || viewport.Width < 240 || viewport.Height < 160 ||
            Main.MenuUI.IsVisible || MainMenuUpdateLogOverlay.IsOpen ||
            MenuLoader.CurrentMenu is LuxcinderModMenu || PendingMenu?.FieldType != typeof(ModMenu))
            return Rectangle.Empty;

        LuxcinderModMenu menu = ModContent.GetInstance<LuxcinderModMenu>();
        if (!menu.IsAvailable)
            return Rectangle.Empty;

        if (!_checkedHistory)
        {
            _checkedHistory = true;
            if (KnownMenus?.GetValue(null) is string known && Array.IndexOf(known.Split(','), menu.FullName) >= 0)
            {
                RecordVisit();
                return Rectangle.Empty;
            }
        }

        int offsetX = (int)MathF.Round(MathF.Sin(seconds * MathHelper.TwoPi / 1.6f) * 8f);
        int centerX = viewport.Right - ArrowCenterInset + offsetX;
        return new Rectangle(centerX - ArrowWidth / 2, viewport.Top + viewport.Height / 2 - ArrowHeight / 2,
            ArrowWidth, ArrowHeight);
    }

    internal static bool IsHovered(Rectangle bounds, Point mouse) =>
        Main.hasFocus && !PlayerInput.UsingGamepad && bounds.Contains(mouse);

    internal void OpenMenu()
    {
        LuxcinderClientConfig active = LuxcinderClientConfig.Instance;
        if (!active.UseSplitMainMenu)
        {
            var pending = (LuxcinderClientConfig)ConfigManager.GeneratePopulatedClone(active);
            pending.UseSplitMainMenu = true;
            try
            {
                if (active.SaveChanges(pending, silent: true) != ConfigSaveResult.Success)
                    mod.Logger.Warn("Could not save the split main menu preference.");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                mod.Logger.Warn("Could not save the split main menu preference.", error);
            }
            active.UseSplitMainMenu = true;
        }

        PendingMenu!.SetValue(null, ModContent.GetInstance<LuxcinderModMenu>());
    }

    internal void Draw(SpriteBatch spriteBatch, Rectangle bounds, Rectangle viewport)
    {
        _arrow ??= mod.Assets.Request<Texture2D>("Content/Menu/MainMenuUI/DiscoveryArrow", AssetRequestMode.ImmediateLoad);
        spriteBatch.Draw(_arrow.Value, new Vector2(bounds.X, bounds.Y), null,
            Color.White, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);

        string hint = Language.GetTextValue("Mods.Luxcinder.Menu.DiscoveryHint");
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(hint);
        float scale = Math.Min(0.54f, Math.Max(1, viewport.Width - 24) / Math.Max(1f, size.X));
        float width = size.X * scale;
        int textCenterX = bounds.Center.X - TextOffsetLeft;
        float left = Math.Clamp(textCenterX - width / 2, viewport.Left + 12f,
            Math.Max(viewport.Left + 12f, viewport.Right - width - 12f));
        ChatManager.DrawColorCodedStringWithShadow(spriteBatch, font, hint, new Vector2(left, bounds.Bottom + TextGap),
            new Color(255, 239, 207), 0f, Vector2.Zero, new Vector2(scale));
    }
}
