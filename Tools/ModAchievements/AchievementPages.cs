using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Achievements;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameContent.UI.States;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.UI;
using Terraria.UI;
using Terraria.UI.Gamepad;

namespace ModAchievements;

public sealed class AchievementPages : ModSystem
{
    private const float IconSize = 64f;
    private const float ButtonSize = IconSize + 8f;
    private const float SidebarWidth = ButtonSize + 28f;
    private readonly List<PageButton> _buttons = [];
    private UIAchievementsMenu? _menu;
    private UIList? _sidebar;
    private Mod? _selected;

    public override void Load()
    {
        On_UIAchievementsMenu.InitializePage += InitializePage;
        On_UIAchievementsMenu.PassSearchFilter += FilterByPage;
        On_UIAchievementsMenu.GotoAchievement += OpenAchievementPage;
        On_UIAchievementsMenu.SetupGamepadPoints_TML += AddGamepadLinks;
        On_UIAchievementsMenu.Draw += DrawTooltip;
        On_InGamePopups.AchievementUnlockedPopup.DrawInGame += DrawUnlockPopup;
    }

    public override void Unload()
    {
        On_UIAchievementsMenu.InitializePage -= InitializePage;
        On_UIAchievementsMenu.PassSearchFilter -= FilterByPage;
        On_UIAchievementsMenu.GotoAchievement -= OpenAchievementPage;
        On_UIAchievementsMenu.SetupGamepadPoints_TML -= AddGamepadLinks;
        On_UIAchievementsMenu.Draw -= DrawTooltip;
        On_InGamePopups.AchievementUnlockedPopup.DrawInGame -= DrawUnlockPopup;
        _sidebar?.Parent.Remove();
        _buttons.Clear();
        _menu = null;
        _sidebar = null;
        _selected = null;
    }

    private void InitializePage(On_UIAchievementsMenu.orig_InitializePage orig, UIAchievementsMenu menu)
    {
        orig(menu);
        _menu = menu;
        _selected = null;
        _buttons.Clear();

        // The last category control is tModLoader's combined modded-only toggle.
        // The sidebar now provides the game/mod selection.
        List<UIToggleImage> categories = GetCategories(menu);
        if (categories.Count == 5)
        {
            categories[4].Remove();
            categories.RemoveAt(4);
        }

        UIElement panel = GetList(menu).Parent;
        panel.Left.Set(SidebarWidth, 0f);
        panel.Width.Set(-SidebarWidth, 1f);

        // Match the height of the native list panel so long mod lists stay scrollable.
        var rail = new UIElement();
        rail.Width.Set(SidebarWidth - 6f, 0f);
        rail.Height = panel.Height;
        panel.Parent.Append(rail);

        _sidebar = new UIList { ListPadding = 5f, ManualSortMethod = _ => { } };
        _sidebar.Width.Set(ButtonSize, 0f);
        _sidebar.Height.Set(0f, 1f);
        rail.Append(_sidebar);

        var scrollbar = new SidebarScrollbar { HAlign = 1f };
        scrollbar.Height.Set(0f, 1f);
        rail.Append(scrollbar);
        _sidebar.SetScrollbar(scrollbar);

        AddPage(null, Mod.Assets.Request<Texture2D>("Assets/Terraria", AssetRequestMode.ImmediateLoad));
        IEnumerable<Mod> owners = Main.Achievements.CreateAchievementsList()
            .Select(achievement => achievement.ModAchievement?.Mod)
            .OfType<Mod>()
            .Distinct()
            .OrderBy(mod => mod.Name != "Luxcinder")
            .ThenBy(mod => mod.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(mod => mod.Name, StringComparer.Ordinal);
        foreach (Mod owner in owners)
            AddPage(owner, owner.ModIcon ?? Mod.PlaceholderModIcon);

        ShowPage(null);
    }

    private void AddPage(Mod? owner, Asset<Texture2D> icon)
    {
        var button = new PageButton(owner, icon);
        button.OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
        button.OnLeftClick += (_, _) =>
        {
            if (_selected != owner)
                ShowPage(owner);
        };
        _buttons.Add(button);
        _sidebar!.Add(button);
    }

    private void ShowPage(Mod? owner)
    {
        _selected = owner;
        foreach (PageButton button in _buttons)
            button.Selected = button.Owner == owner;

        RefreshList(_menu!, null, null);
        GetList(_menu!).ViewPosition = 0f;
    }

    private bool FilterByPage(On_UIAchievementsMenu.orig_PassSearchFilter orig, UIAchievementsMenu menu,
        Achievement achievement)
    {
        return (menu != _menu || achievement.ModAchievement?.Mod == _selected) && orig(menu, achievement);
    }

    private void OpenAchievementPage(On_UIAchievementsMenu.orig_GotoAchievement orig, UIAchievementsMenu menu,
        Achievement achievement)
    {
        if (menu == _menu)
        {
            Mod? owner = achievement.ModAchievement?.Mod;
            if (_selected != owner)
                ShowPage(owner);

            if (!GetList(menu).OfType<UIAchievementListItem>().Any(item => item.GetAchievement() == achievement))
            {
                menu.OnActivate();
                ShowPage(owner);
            }

            PageButton? button = _buttons.Find(button => button.Owner == owner);
            if (button != null)
                RevealButton(button);
        }

        orig(menu, achievement);
    }

    private void DrawTooltip(On_UIAchievementsMenu.orig_Draw orig, UIAchievementsMenu menu, SpriteBatch spriteBatch)
    {
        orig(menu, spriteBatch);
        if (menu != _menu || !_sidebar!.IsMouseHovering)
            return;

        PageButton? hovered = _buttons.Find(button => button.IsMouseHovering);
        if (hovered != null)
            UICommon.TooltipMouseText(hovered.Owner?.DisplayName ?? "Terraria");
    }

    private static void DrawUnlockPopup(On_InGamePopups.AchievementUnlockedPopup.orig_DrawInGame orig,
        InGamePopups.AchievementUnlockedPopup popup, SpriteBatch spriteBatch, Vector2 bottomAnchor)
    {
        if (popup.CreationObject is Achievement { ModAchievement: not null } achievement)
        {
            // The native popup uses 58px of padding and a full-size scale of 1.1.
            float width = (FontAssets.ItemStack.Value.MeasureString(achievement.FriendlyName.Value).X + 58f) * 1.1f;
            bottomAnchor.X = Math.Max(Main.screenWidth * 0.5f, Main.screenWidth - 16f - width * 0.5f);
        }

        orig(popup, spriteBatch, bottomAnchor);
    }

    private void AddGamepadLinks(On_UIAchievementsMenu.orig_SetupGamepadPoints_TML orig,
        UIAchievementsMenu menu, int backID, int lastCategoryID, UILinkPoint back)
    {
        orig(menu, backID, lastCategoryID, back);

        int resetID = lastCategoryID + 1;
        // Leave the native confirmation dialog's links in charge while it is open.
        if (menu != _menu || UILinkPointNavigator.Shortcuts.FANCYUI_HIGHEST_INDEX != resetID)
            return;

        int first = resetID + 1;
        int last = first + _buttons.Count - 1;
        int firstCategory = backID + 2;
        int selected = first + _buttons.FindIndex(button => button.Selected);
        int focused = UILinkPointNavigator.CurrentPoint;
        if (PlayerInput.UsingGamepadUI && focused >= first && focused <= last)
            RevealButton(_buttons[focused - first]);

        UILinkPointNavigator.Points[firstCategory].Left = selected;
        UILinkPointNavigator.Points[backID + 1].Left = selected;
        for (int id = first; id <= last; id++)
        {
            PageButton button = _buttons[id - first];
            UILinkPointNavigator.SetPosition(id, button.GetDimensions().Center());
            UILinkPoint point = UILinkPointNavigator.Points[id];
            point.Unlink();
            point.Right = firstCategory;
            point.Up = id == first ? -1 : id - 1;
            point.Down = id == last ? backID : id + 1;
        }

        UILinkPointNavigator.Shortcuts.FANCYUI_HIGHEST_INDEX = last;
    }

    private void RevealButton(PageButton button)
    {
        UIList sidebar = _sidebar!;
        float viewTop = sidebar.ViewPosition;
        float viewBottom = viewTop + sidebar.GetInnerDimensions().Height;
        float top = button.Top.Pixels;
        if (top < viewTop)
            sidebar.ViewPosition = top;
        else if (top + ButtonSize > viewBottom)
            sidebar.ViewPosition = top + ButtonSize - sidebar.GetInnerDimensions().Height;
    }

    private sealed class PageButton : UIPanel
    {
        public Mod? Owner { get; }
        public bool Selected { get; set; }

        public PageButton(Mod? owner, Asset<Texture2D> texture)
        {
            Owner = owner;
            SetPadding(0f);
            Width.Set(ButtonSize, 0f);
            Height.Set(ButtonSize, 0f);
            var icon = new UIImage(texture)
            {
                AllowResizingDimensions = false,
                ScaleToFit = true,
                IgnoresMouseInteraction = true,
                HAlign = 0.5f,
                VAlign = 0.5f
            };
            icon.Width.Set(IconSize, 0f);
            icon.Height.Set(IconSize, 0f);
            Append(icon);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            BackgroundColor = Selected || IsMouseHovering ? new Color(73, 94, 171) : new Color(63, 82, 151) * 0.8f;
            BorderColor = Selected || IsMouseHovering ? Colors.FancyUIFatButtonMouseOver : Color.Black;
            base.DrawSelf(spriteBatch);
        }
    }

    private sealed class SidebarScrollbar : UIScrollbar
    {
        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            if (CanScroll)
                base.DrawSelf(spriteBatch);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_achievementsList")]
    private static extern ref UIList GetList(UIAchievementsMenu menu);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_categoryButtons")]
    private static extern ref List<UIToggleImage> GetCategories(UIAchievementsMenu menu);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "FilterList")]
    private static extern void RefreshList(UIAchievementsMenu menu, UIMouseEvent? evt, UIElement? listeningElement);
}
