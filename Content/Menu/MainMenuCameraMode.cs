#nullable enable
using System;
using System.Reflection;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

internal sealed class MainMenuCameraMode
{
    private const string LabelKey = "Mods.Luxcinder.Menu.CameraMode";
    private const float TextScale = 0.9f;
    private const int Padding = 10;
    private const int MusicButtonWidth = 52;
    private static readonly TimeSpan CursorIdleDelay = TimeSpan.FromSeconds(2);

    private ILHook? _themeSelectorHook;
    private bool _drawHookInstalled;
    private bool _themeHookInstalled;
    private bool _active;
    private Point _lastCursorPosition;
    private TimeSpan _lastCursorMovement;

    internal bool IsActive => _active && CameraAvailable && IsOnHomeScreen;
    internal bool ShowCursor { get; private set; }

    private bool CameraAvailable => _drawHookInstalled && _themeHookInstalled;

    private static bool IsOnHomeScreen => Program.LoadedEverything &&
        Main.gameMenu && Main.menuMode == 0 && !Main.MenuUI.IsVisible && MenuLoader.CurrentMenu is LuxcinderModMenu;

    internal void Load(Mod mod)
    {
        try
        {
            IL_Main.DrawMenu += SkipNativeControls;
            MethodInfo? themeDraw = typeof(MenuLoader).GetMethod("UpdateAndDrawModMenuInner",
                BindingFlags.NonPublic | BindingFlags.Static);
            if (themeDraw != null)
                _themeSelectorHook = new ILHook(themeDraw, SkipThemeSelector);
        }
        catch (Exception error)
        {
            Unload();
            mod.Logger.Warn("Could not install the main menu camera mode hooks.", error);
            return;
        }

        if (!_drawHookInstalled || !_themeHookInstalled)
            mod.Logger.Warn("The native menu drawing changed. Main menu camera mode is unavailable.");
    }

    internal void Unload()
    {
        IL_Main.DrawMenu -= SkipNativeControls;
        _themeSelectorHook?.Dispose();
        _themeSelectorHook = null;
        _drawHookInstalled = false;
        _themeHookInstalled = false;
        _active = false;
        ShowCursor = false;
    }

    internal (Rectangle Camera, Rectangle Music) Update(MenuInput input, TimeSpan now, LuxcinderModMenu? menu)
    {
        ShowCursor = false;
        if (!IsOnHomeScreen || menu == null)
        {
            _active = false;
            return default;
        }

        if (!Main.hasFocus || PlayerInput.UsingGamepad)
            return default;

        string label = Language.GetTextValue(LabelKey);
        Vector2 size = MainMenuFontSystem.Body.MeasureString(label);
        float scale = FitLabel(size);
        int width = CameraAvailable ? Math.Max(MusicButtonWidth, (int)MathF.Ceiling(size.X * scale) + Padding * 2) : 0;
        int height = Math.Max(MusicButtonWidth, (int)MathF.Ceiling(size.Y * scale) + Padding * 2);
        Rectangle camera = new(Main.screenWidth - width, Main.screenHeight - height, width, height);
        Rectangle music = CameraAvailable
            ? new(camera.Center.X - MusicButtonWidth / 2, camera.Top - height, MusicButtonWidth, height)
            : new(Main.screenWidth - MusicButtonWidth, camera.Top, MusicButtonWidth, height);
        bool toggled = camera.Contains(input.Mouse) && input.Click;
        if (toggled)
        {
            _active = !_active;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }
        else if (music.Contains(input.Mouse) && input.Click)
        {
            menu.ToggleMenuMusic();
        }

        if (_active)
        {
            if (toggled || input.Mouse != _lastCursorPosition)
            {
                _lastCursorPosition = input.Mouse;
                _lastCursorMovement = now;
            }
            ShowCursor = now - _lastCursorMovement < CursorIdleDelay;
        }

        if (!camera.Contains(input.Mouse) && !music.Contains(input.Mouse))
            return default;

        return (CameraAvailable ? camera : Rectangle.Empty, music);
    }

    internal void Draw(SpriteBatchX batch, Rectangle bounds, float seconds, MenuSceneLighting lighting)
    {
        DynamicSpriteFont font = MainMenuFontSystem.Body;
        string label = Language.GetTextValue(LabelKey);
        Vector2 position = bounds.Location.ToVector2() + new Vector2(Padding);
        Vector2 size = font.MeasureString(label);
        float scale = FitLabel(size);
        lighting.DrawTextFog(batch, position, size * scale, seconds, emphasized: true);
        batch.WrappedSpriteBatch.DrawString(font, label, position, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private static float FitLabel(Vector2 size) =>
        Math.Min(TextScale, Math.Max(1, Main.screenWidth - Padding * 2) / Math.Max(1f, size.X));

    private void SkipNativeControls(ILContext il)
    {
        _drawHookInstalled = false;
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.After,
                i => i.MatchCall(typeof(MenuLoader), "UpdateAndDrawModMenu")) ||
            cursor.Next is not { } afterModMenu)
            return;

        if (!cursor.TryGotoNext(MoveType.After,
                i => i.MatchLdsfld(typeof(Main), nameof(Main.spriteBatch)),
                i => i.MatchCallvirt<SpriteBatch>(nameof(SpriteBatch.End)),
                i => i.MatchLdsfld(typeof(Main), nameof(Main.mouseLeft))))
            return;

        // Resume at the native mouse-release bookkeeping after flushing the scene batch.
        cursor.Index--;
        ILLabel finishMenu = cursor.MarkLabel();
        cursor.Goto(afterModMenu);
        ILLabel drawControls = cursor.DefineLabel();
        cursor.EmitDelegate<Func<bool>>(FinishCameraScene);
        cursor.Emit(OpCodes.Brfalse, drawControls);
        cursor.Emit(OpCodes.Br, finishMenu);
        cursor.MarkLabel(drawControls);
        _drawHookInstalled = true;
    }

    private bool FinishCameraScene()
    {
        if (!IsActive || MenuLoader.CurrentMenu is not LuxcinderModMenu menu)
            return false;

        Main.spriteBatch.End();
        menu.DrawSceneForeground(Main.spriteBatch);
        return true;
    }

    private void SkipThemeSelector(ILContext il)
    {
        _themeHookInstalled = false;
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.After,
                i => i.MatchCallvirt(typeof(ModMenu), nameof(ModMenu.PostDrawLogo))))
            return;

        ILLabel drawSelector = cursor.DefineLabel();
        cursor.EmitDelegate<Func<bool>>(() => IsActive);
        cursor.Emit(OpCodes.Brfalse, drawSelector);
        cursor.Emit(OpCodes.Ret);
        cursor.MarkLabel(drawSelector);
        _themeHookInstalled = true;
    }
}
