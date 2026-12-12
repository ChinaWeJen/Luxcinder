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
    private static readonly TimeSpan CursorIdleDelay = TimeSpan.FromSeconds(2);

    private ILHook? _themeSelectorHook;
    private bool _drawHookInstalled;
    private bool _themeHookInstalled;
    private bool _active;
    private Point _lastCursorPosition;
    private TimeSpan _lastCursorMovement;

    internal bool IsActive => _active && IsAvailable;
    internal bool ShowCursor { get; private set; }

    private bool IsAvailable => _drawHookInstalled && _themeHookInstalled && Program.LoadedEverything &&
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

    internal Rectangle Update(MenuInput input, TimeSpan now)
    {
        ShowCursor = false;
        if (!IsAvailable)
        {
            _active = false;
            return Rectangle.Empty;
        }

        if (!Main.hasFocus || PlayerInput.UsingGamepad)
            return Rectangle.Empty;

        Vector2 size = FontAssets.MouseText.Value.MeasureString(Language.GetTextValue(LabelKey)) * TextScale;
        int width = (int)MathF.Ceiling(size.X) + Padding * 2;
        int height = (int)MathF.Ceiling(size.Y) + Padding * 2;
        Rectangle bounds = new(Main.screenWidth - width, Main.screenHeight - height, width, height);
        bool hovering = bounds.Contains(input.Mouse);
        bool toggled = hovering && input.Click;
        if (toggled)
        {
            _active = !_active;
            SoundEngine.PlaySound(SoundID.MenuTick);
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

        return hovering ? bounds : Rectangle.Empty;
    }

    internal void Draw(SpriteBatchX batch, Rectangle bounds, float seconds, MenuSceneLighting lighting)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string label = Language.GetTextValue(LabelKey);
        Vector2 position = bounds.Location.ToVector2() + new Vector2(Padding);
        lighting.DrawTextFog(batch, position, font.MeasureString(label) * TextScale, seconds, emphasized: true);
        batch.WrappedSpriteBatch.DrawString(font, label, position, Color.White, 0f, Vector2.Zero, TextScale, SpriteEffects.None, 0f);
    }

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
