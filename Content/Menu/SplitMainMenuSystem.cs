#nullable enable
using System;
using Luxcinder.Common.Systems;
using Luxcinder.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Gamepad;

namespace Luxcinder.Content.Menu;

public sealed class SplitMainMenuSystem : ModSystem
{
    internal const float MaximumGlowMultiplier = 1.15f;

    private const int HomePage = 1000;
    private const int FirstMenuPoint = 2000;
    private const int EntryCount = 7;

    // Row positions are measured in left-column steps. Both columns sample the same curve.
    private static readonly (bool OnLeft, float Row)[] EntryAnchors =
    [
        (true, 0f),   // Single Player
        (true, 1f),   // Multiplayer
        (false, 1.5f), // Achievements
        (true, 2f),   // Workshop
        (true, 3f),   // Settings
        (false, 0f),  // Credits
        (false, 3f),  // Exit
    ];

    private bool _layoutHookInstalled;
    private bool _sceneHooksInstalled;
    private bool _canStyleEntries;
    private Point _screenSize;
    private GameCulture? _culture;
    private string? _menuCulture;
    private DynamicSpriteFont? _font;
    private string[] _gameEntryLabels = [];
    private string[] _entryLabels = [];
    private Vector2[] _entrySizes = [];
    private Layout? _cachedLayout;
    private Layout? _layoutThisFrame;
    private Layout? _lastAppliedLayout;

    internal sealed record Layout(Vector2 LogoCenter, Vector2 LogoSize, Entry[] Entries, float FontScale);

    internal readonly record struct Entry(Vector2 Center, int HitTop, int Up, int Down, int Left, int Right);

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void OnModLoad()
    {
        Main.OnPreDraw += InitializeOnHomeScreen;
    }

    private void InitializeOnHomeScreen(GameTime _)
    {
        if (!Program.LoadedEverything || !IsHomeScreen())
            return;

        Main.OnPreDraw -= InitializeOnHomeScreen;
        try
        {
            On_GamepadMainMenuHandler.Update += ConnectMenuColumns;
            IL_Main.DrawMenu += InsertEntryLayout;
        }
        catch (Exception error)
        {
            _layoutHookInstalled = false;
            Mod.Logger.Warn("Could not install the two-column main menu hooks. Using the standard layout.", error);
        }
    }

    public override void OnModUnload()
    {
        Main.OnPreDraw -= InitializeOnHomeScreen;
        On_GamepadMainMenuHandler.Update -= ConnectMenuColumns;
        IL_Main.DrawMenu -= InsertEntryLayout;
        _layoutHookInstalled = false;
        _sceneHooksInstalled = false;
        _lastAppliedLayout = null;
    }

    internal bool PlacedEntries => _lastAppliedLayout != null;
    internal Layout? AppliedLayout => _lastAppliedLayout;
    internal bool HasSceneHooks => _sceneHooksInstalled;
    internal float AppliedFontScale { get; private set; } = 1f;
    internal int CenteredEntryTop { private get; set; }
    internal float CenteredLogoBottomLimit
    {
        get
        {
            float fontScale = GetCenteredFontScale();
            return Main.screenHeight - GetCenteredRowStep(52, fontScale) * (EntryCount - 1) -
                50f * fontScale - GetCenteredFooterSpace() - 28f;
        }
    }

    internal Layout? PrepareLayout()
    {
        _layoutThisFrame = null;
        _canStyleEntries = false;
        AppliedFontScale = 1f;
        CenteredEntryTop = 0;
        if (!_layoutHookInstalled || !IsHomeScreen() || !Program.LoadedEverything)
            return null;

        Point size = Main.ScreenSize;
        GameCulture culture = Language.ActiveCulture;
        string menuCulture = LuxcinderLanguageSystem.CultureName;
        DynamicSpriteFont font = MainMenuFontSystem.Heading;
        if (size != _screenSize || culture != _culture || menuCulture != _menuCulture || font != _font)
        {
            _screenSize = size;
            _culture = culture;
            _menuCulture = menuCulture;
            _font = font;
            _gameEntryLabels = GetGameEntryLabels();
            _entryLabels = GetLocalizedEntryLabels() ?? _gameEntryLabels;
            _entrySizes = Array.ConvertAll(_entryLabels, font.MeasureString);
            _cachedLayout = CreateLayout(size, _entrySizes);
        }

        return _layoutThisFrame = IsSplitHomeScreen() ? _cachedLayout : null;
    }

    internal static string[] GetNativeEntryLabels() => GetLocalizedEntryLabels() ?? GetGameEntryLabels();

    private static string[]? GetLocalizedEntryLabels()
    {
        if (!IsHomeScreen() || LuxcinderLanguageSystem.CultureName is not
            (LuxcinderLanguageSystem.Japanese or LuxcinderLanguageSystem.TraditionalChinese))
            return null;

        const string prefix = "Mods.Luxcinder.Menu.Home.";
        string ReadLabel(string key, string fallback) => Language.Exists(prefix + key)
            ? Language.GetTextValue(prefix + key) : fallback;
        return
        [
            ReadLabel("SinglePlayer", Lang.menu[12].Value),
            ReadLabel("Multiplayer", Lang.menu[13].Value),
            ReadLabel("Achievements", Lang.menu[131].Value),
            ReadLabel("Workshop", Language.GetTextValue("UI.Workshop")),
            ReadLabel("Settings", Lang.menu[14].Value),
            ReadLabel("Credits", Language.GetTextValue("UI.Credits")),
            ReadLabel("Exit", Lang.menu[15].Value),
        ];
    }

    private static string[] GetGameEntryLabels() =>
    [
        Lang.menu[12].Value,
        Lang.menu[13].Value,
        Lang.menu[131].Value,
        Language.GetTextValue("UI.Workshop"),
        Lang.menu[14].Value,
        Language.GetTextValue("UI.Credits"),
        Lang.menu[15].Value,
    ];

    private static bool IsHomeScreen() => Main.gameMenu && Main.menuMode == 0 &&
        MenuLoader.CurrentMenu is LuxcinderModMenu;

    private static bool IsSplitHomeScreen() => IsHomeScreen() && LuxcinderClientConfig.Instance.UseSplitMainMenu;

    internal static Layout? CreateLayout(Point screen, Vector2[] labelSizes, float fontScale = 1f)
    {
        float scale = Math.Min(screen.X / 1600f, screen.Y / 900f);
        if (scale < 0.75f || screen.X < screen.Y * 1.45f)
            return null;

        Vector2 logoCenter = new(screen.X * 0.5f, screen.Y * 0.454f);
        Vector2 logoSize = new Vector2(456, 312) * scale;
        if (fontScale > 1f)
        {
            for (int i = 0; i < EntryCount; i++)
            {
                float progress = EntryAnchors[i].Row / 3f;
                float innerDistance = (292f - 85f * progress * progress) * scale;
                fontScale = Math.Min(fontScale, Math.Max(1f, (logoCenter.X - innerDistance - 24f) / Math.Max(1f, labelSizes[i].X)));
            }
        }
        labelSizes = Array.ConvertAll(labelSizes, size => size * fontScale);
        float rowStep = 275f / 3f * scale;
        rowStep = Math.Max(rowStep, MinimumRowStep(labelSizes, [0, 1, 3, 4], fontScale));
        rowStep = Math.Max(rowStep, MinimumRowStep(labelSizes, [5, 2, 6], fontScale));

        var centers = new Vector2[EntryCount];
        for (int i = 0; i < centers.Length; i++)
        {
            var (onLeft, row) = EntryAnchors[i];
            float progress = row / 3f;
            // Mirror the inner edges so labels of different widths leave the same space around the logo.
            float innerDistance = (292f - 85f * progress * progress) * scale;
            float halfLabelWidth = labelSizes[i].X * 0.5f;
            if (innerDistance + labelSizes[i].X + 24f > logoCenter.X + 0.01f)
                return null;

            float distance = innerDistance + halfLabelWidth;
            centers[i] = logoCenter + new Vector2(onLeft ? -distance : distance, (row - 1.5f) * rowStep);
            float halfHeight = labelSizes[i].Y * 0.5f;
            if (centers[i].Y - halfHeight < 24f || centers[i].Y + halfHeight > screen.Y - 72f)
                return null;
        }

        var entries = new Entry[EntryCount];
        for (int i = 0; i < centers.Length; i++)
        {
            float hitTop = centers[i].Y - labelSizes[i].Y * 0.5f;
            bool onLeft = EntryAnchors[i].OnLeft;
            int up = -1, down = -2, across = -1;
            float upDistance = float.PositiveInfinity, downDistance = float.PositiveInfinity, acrossDistance = float.PositiveInfinity;

            for (int j = 0; j < centers.Length; j++)
            {
                if (i == j)
                    continue;

                float dy = centers[j].Y - centers[i].Y;
                int id = FirstMenuPoint + j;
                if (onLeft != EntryAnchors[j].OnLeft)
                {
                    if (Math.Abs(dy) < acrossDistance)
                    {
                        across = id;
                        acrossDistance = Math.Abs(dy);
                    }
                    continue;
                }

                if (dy < 0f && -dy < upDistance)
                {
                    up = id;
                    upDistance = -dy;
                }
                else if (dy > 0f && dy < downDistance)
                {
                    down = id;
                    downDistance = dy;
                }
            }

            entries[i] = new Entry(centers[i], (int)MathF.Round(hitTop), up, down, onLeft ? -3 : across, onLeft ? across : -4);
        }

        return new Layout(logoCenter, logoSize, entries, fontScale);
    }

    private static float MinimumRowStep(Vector2[] labelSizes, ReadOnlySpan<int> column, float fontScale)
    {
        float minimum = 0f;
        for (int i = 1; i < column.Length; i++)
        {
            int previous = column[i - 1];
            int current = column[i];
            float previousHeight = labelSizes[previous].Y;
            float currentHeight = labelSizes[current].Y;
            float hitGap = 50f * fontScale + 2f + (currentHeight - previousHeight) * 0.5f;
            float textGap = (previousHeight + currentHeight) * 0.5f + 4f;
            float rowDistance = EntryAnchors[current].Row - EntryAnchors[previous].Row;
            minimum = Math.Max(minimum, Math.Max(hitGap, textGap) / rowDistance);
        }

        return minimum;
    }

    private void InsertEntryLayout(ILContext il)
    {
        _layoutHookInstalled = false;
        _sceneHooksInstalled = false;
        var cursor = new ILCursor(il);
        int labels = 0, centerX = 0, topY = 0, spacing = 0, count = 0;
        int index = 0, horizontalOffsets = 0, verticalOffsets = 0, scales = 0;

        // Bind the locals from the native home-menu arguments and the gamepad position formula.
        if (!cursor.TryGotoNext(MoveType.After,
                i => i.MatchLdloc(out labels), i => i.MatchLdloc(out scales),
                i => i.MatchLdloca(out topY), i => i.MatchLdloca(out spacing),
                i => i.MatchLdloca(out _), i => i.MatchLdloca(out count),
                i => i.MatchCall("Terraria.ModLoader.UI.Interface", "AddMenuButtons")) ||
            !cursor.TryGotoNext(MoveType.Before,
                i => i.MatchLdsfld(typeof(GamepadMainMenuHandler), nameof(GamepadMainMenuHandler.MenuItemPositions)),
                i => i.MatchLdloc(out centerX), i => i.MatchLdloc(out horizontalOffsets), i => i.MatchLdloc(out index),
                i => i.OpCode == OpCodes.Ldelem_I4, i => i.OpCode == OpCodes.Add, i => i.OpCode == OpCodes.Conv_R4,
                i => i.MatchLdloc(topY), i => i.MatchLdloc(spacing), i => i.MatchLdloc(index), i => i.OpCode == OpCodes.Mul) ||
            !cursor.TryGotoNext(MoveType.After,
                i => i.MatchLdloc(out verticalOffsets), i => i.MatchLdloc(index),
                i => i.OpCode == OpCodes.Ldelem_I4, i => i.OpCode == OpCodes.Conv_R4, i => i.OpCode == OpCodes.Add,
                i => i.MatchNewobj(typeof(Vector2), ".ctor"), i => i.MatchCallvirt(typeof(System.Collections.Generic.List<Vector2>), "Add")))
        {
            Mod.Logger.Warn("The native main menu layout changed. Using the standard layout.");
            return;
        }

        int afterEntryPosition = cursor.Index;
        if (!cursor.TryGotoPrev(MoveType.Before,
                i => i.MatchLdcI4(0), i => i.MatchStloc(index), i => i.MatchBr(out _),
                i => i.MatchLdloc(labels), i => i.MatchLdloc(index), i => i.OpCode == OpCodes.Ldelem_Ref))
        {
            Mod.Logger.Warn("The native main menu layout changed. Using the standard layout.");
            return;
        }

        Instruction layoutStart = cursor.Next;
        FixRightHitScale(il, afterEntryPosition, scales, index);
        _sceneHooksInstalled = TryInsertSceneHooks(il, afterEntryPosition, index);
        if (!_sceneHooksInstalled)
            Mod.Logger.Warn("The native main menu drawing changed. Using the standard label drawing order.");

        cursor.Goto(layoutStart);
        cursor.EmitLdloc(labels);
        cursor.EmitLdloc(centerX);
        cursor.EmitLdloc(topY);
        cursor.EmitLdloc(spacing);
        cursor.EmitLdloc(count);
        cursor.EmitLdloc(horizontalOffsets);
        cursor.EmitLdloc(verticalOffsets);
        cursor.EmitLdloc(scales);
        cursor.EmitDelegate<Action<string[], int, int, int, int, int[], int[], float[]>>(PlaceEntries);
        _layoutHookInstalled = true;
    }

    private void FixRightHitScale(ILContext il, int start, int scales, int index)
    {
        var cursor = new ILCursor(il) { Index = start };
        if (cursor.TryGotoNext(MoveType.After,
                i => i.MatchLdfld<Vector2>(nameof(Vector2.X)), i => i.MatchLdcR4(0.5f),
                i => i.OpCode == OpCodes.Mul, i => i.MatchLdloc(scales), i => i.MatchLdloc(index),
                i => i.OpCode == OpCodes.Ldelem_R4, i => i.OpCode == OpCodes.Mul))
        {
            // The measured bounds already include the entry scale.
            cursor.Index--;
            cursor.EmitDelegate<Func<float, float>>(scale => AppliedFontScale == 1f ? scale : scale / AppliedFontScale);
        }
        else
        {
            Mod.Logger.Warn("Could not locate the right edge of the native main menu hit area.");
        }
    }

    private bool TryInsertSceneHooks(ILContext il, int afterEntryPosition, int index)
    {
        var cursor = new ILCursor(il) { Index = afterEntryPosition };
        int pass = 0, focusedEntry = 0;
        if (!cursor.TryGotoPrev(MoveType.Before, IsFontDraw, i => i.MatchLdloc(out pass), i => i.MatchLdcI4(1),
                i => i.MatchAdd(), i => i.MatchStloc(pass), i => i.MatchLdloc(pass), i => i.MatchLdcI4(5)))
            return false;

        Instruction leftAlignedDraw = cursor.Next;
        if (!cursor.TryGotoPrev(MoveType.Before, IsFontDraw, i => i.MatchBr(out _)))
            return false;

        Instruction centeredDraw = cursor.Next;
        if (!cursor.TryGotoPrev(MoveType.Before, i => i.MatchLdloc(out focusedEntry), i => i.MatchLdloc(index),
                i => i.OpCode == OpCodes.Bne_Un || i.OpCode == OpCodes.Bne_Un_S,
                i => i.MatchLdloc(pass), i => i.MatchLdcI4(4)))
            return false;

        cursor.Index = afterEntryPosition;
        if (!cursor.TryGotoNext(MoveType.Before, i => i.MatchLdsfld(typeof(Main), nameof(Main.spriteBatch)),
                i => i.MatchCallvirt<SpriteBatch>(nameof(SpriteBatch.End)),
                i => i.MatchLdsfld(typeof(Main), nameof(Main.spriteBatch)), i => i.MatchLdcI4(0),
                i => i.MatchLdsfld<BlendState>(nameof(BlendState.AlphaBlend)),
                i => i.MatchLdsfld(typeof(Main), "SamplerStateForCursor")))
            return false;

        // The native entry pass has been flushed. Cursor, dialogs and flyouts draw above this.
        cursor.Index += 2;
        cursor.MoveAfterLabels();
        cursor.EmitDelegate<Action>(() =>
        {
            if (MenuLoader.CurrentMenu is LuxcinderModMenu menu)
                menu.DrawSceneForeground(Main.spriteBatch);
        });

        RedirectLabelDraw(cursor, leftAlignedDraw, index, pass, focusedEntry);
        RedirectLabelDraw(cursor, centeredDraw, index, pass, focusedEntry);
        return true;
    }

    private static bool IsFontDraw(Instruction instruction) =>
        instruction.MatchCall(typeof(DynamicSpriteFontExtensionMethods), nameof(DynamicSpriteFontExtensionMethods.DrawString));

    private void RedirectLabelDraw(ILCursor cursor, Instruction draw, int index, int pass, int focusedEntry)
    {
        cursor.Goto(draw);
        cursor.EmitLdloc(index);
        cursor.EmitLdloc(pass);
        cursor.EmitLdloc(focusedEntry);
        cursor.EmitDelegate<MenuLabelDraw>(DrawSceneLabel);
        cursor.Remove();
    }

    private delegate void MenuLabelDraw(SpriteBatch batch, DynamicSpriteFont font, string label, Vector2 position,
        Color color, float rotation, Vector2 origin, float scale, SpriteEffects effects, float depth,
        int index, int pass, int hoveredIndex);

    private void DrawSceneLabel(SpriteBatch batch, DynamicSpriteFont font, string label, Vector2 position,
        Color color, float rotation, Vector2 origin, float scale, SpriteEffects effects, float depth,
        int index, int pass, int hoveredIndex)
    {
        if (!_canStyleEntries || index >= _entryLabels.Length || label != _entryLabels[index] ||
            Main.menuMode != 0 || MenuLoader.CurrentMenu is not LuxcinderModMenu menu)
        {
            batch.DrawString(font, label, position, color, rotation, origin, scale, effects, depth);
            return;
        }

        if (pass != 4)
            return;

        bool focused = PlayerInput.UsingGamepad
            ? UILinkPointNavigator.CurrentPage == HomePage && UILinkPointNavigator.CurrentPoint == FirstMenuPoint + index
            : hoveredIndex == index;
        menu.SceneLighting.DrawLabel(batch, TextureAssets.MagicPixel.Value, font, label, position, origin, scale,
            focused, onCenterColumn: _layoutThisFrame == null);
    }

    private void PlaceEntries(string[] labels, int centerX, int topY, int spacing, int count, int[] xOffsets,
        int[] yOffsets, float[] scales)
    {
        if (!IsHomeScreen())
            return;

        bool hasNativeEntries = HasNativeEntries(labels, count);
        if (hasNativeEntries && _entryLabels != _gameEntryLabels)
            Array.Copy(_entryLabels, labels, EntryCount);
        _canStyleEntries = _sceneHooksInstalled && hasNativeEntries;
        if (!hasNativeEntries)
        {
            return;
        }

        if (_layoutThisFrame is not { } layout || !IsSplitHomeScreen())
        {
            ScaleCenteredEntries(topY, spacing, yOffsets, scales);
            return;
        }

        AppliedFontScale = layout.FontScale;
        for (int i = 0; i < EntryCount; i++)
        {
            Entry entry = layout.Entries[i];
            xOffsets[i] = (int)MathF.Round(entry.Center.X) - centerX;
            yOffsets[i] = entry.HitTop - (topY + spacing * i);
            scales[i] *= AppliedFontScale;
        }

        _lastAppliedLayout = layout;
    }

    private void ScaleCenteredEntries(int topY, int spacing, int[] yOffsets, float[] scales)
    {
        float fontScale = GetCenteredFontScale();
        int rowStep = GetCenteredRowStep(spacing, fontScale);
        int footerSpace = GetCenteredFooterSpace();
        int maxTop = _screenSize.Y - rowStep * (EntryCount - 1) - (int)MathF.Ceiling(50f * fontScale) - footerSpace;
        if (maxTop < 12)
        {
            rowStep = Math.Max(1, (_screenSize.Y - 12 - footerSpace) / EntryCount);
            fontScale = Math.Min(fontScale, Math.Max(0.1f, (rowStep - 2f) / 50f));
            maxTop = 12;
        }

        int preferredTop = Math.Max(CenteredEntryTop, topY - (rowStep - spacing) * (EntryCount - 1) / 2);
        int firstTop = Math.Clamp(preferredTop, 12, maxTop);
        AppliedFontScale = fontScale;
        for (int i = 0; i < EntryCount; i++)
        {
            yOffsets[i] += firstTop - topY + (rowStep - spacing) * i;
            scales[i] *= fontScale;
        }
    }

    private float GetCenteredFontScale()
    {
        float widest = 1f;
        foreach (Vector2 size in _entrySizes)
            widest = Math.Max(widest, size.X);
        return MathHelper.Clamp(Main.screenWidth * 0.54f / widest, 0.5f, 1f);
    }

    private static int GetCenteredRowStep(int spacing, float fontScale) =>
        Math.Max(spacing, (int)MathF.Ceiling(50f * fontScale + 2f));

    private static int GetCenteredFooterSpace() =>
        (int)MathF.Ceiling(FontAssets.MouseText.Value.LineSpacing) + 18;

    private bool HasNativeEntries(string[] labels, int count)
    {
        if (count != EntryCount || _gameEntryLabels.Length != EntryCount)
            return false;

        for (int i = 0; i < EntryCount; i++)
        {
            if (labels[i] != _gameEntryLabels[i])
                return false;
        }

        return true;
    }

    private void ConnectMenuColumns(On_GamepadMainMenuHandler.orig_Update original)
    {
        Layout? layout = _lastAppliedLayout;
        _lastAppliedLayout = null;
        _layoutThisFrame = null;
        bool canConnect = Main.gameMenu && Main.menuMode == 0 && MenuLoader.CurrentMenu is LuxcinderModMenu && GamepadMainMenuHandler.CanRun &&
            GamepadMainMenuHandler.LastDrew == 0 && !Main.MenuUI.IsVisible &&
            GamepadMainMenuHandler.MenuItemPositions.Count == EntryCount;

        original();

        if (!canConnect || !UILinkPointNavigator.Pages.TryGetValue(HomePage, out UILinkPage page))
            return;

        bool split = layout != null && IsSplitHomeScreen();
        if (split)
        {
            for (int i = 0; i < EntryCount; i++)
            {
                UILinkPoint point = page.LinkMap[FirstMenuPoint + i];
                Entry entry = layout!.Entries[i];
                point.Up = entry.Up;
                point.Down = entry.Down;
                point.Left = entry.Left;
                point.Right = entry.Right;
            }
        }

        ModContent.GetInstance<MainMenuTeamTipSystem>().LogoMenu.ConnectNativeFocus(page, split);
    }
}
