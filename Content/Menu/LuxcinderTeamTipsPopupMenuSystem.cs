#nullable enable
using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu;

internal sealed class LuxcinderTeamTipsPopupMenuSystem : ModSystem
{
    private static bool _initialized;
    private static bool _installedDrawMenuIlHook;
    private static bool _drawMenuIlInserted;
    private static bool _loggedDrawMenuIlInsertResult;
    private static LuxcinderTeamTipsPopupUI? _state;
    private static bool _prevMouseLeft;
    private static bool _prevMouseRight;
    private static bool _prevEscDown;
    private static bool _swallowEscUntilReleased;

    private static readonly FieldInfo? SpriteBatchBeginCalledField =
        typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
        typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo? SpriteBatchSortModeField = GetPrivateField(typeof(SpriteBatch), "sortMode");
    private static readonly FieldInfo? SpriteBatchBlendStateField = GetPrivateField(typeof(SpriteBatch), "blendState");
    private static readonly FieldInfo? SpriteBatchSamplerStateField = GetPrivateField(typeof(SpriteBatch), "samplerState");
    private static readonly FieldInfo? SpriteBatchDepthStencilStateField = GetPrivateField(typeof(SpriteBatch), "depthStencilState");
    private static readonly FieldInfo? SpriteBatchRasterizerStateField = GetPrivateField(typeof(SpriteBatch), "rasterizerState");
    private static readonly FieldInfo? SpriteBatchEffectField = GetPrivateField(typeof(SpriteBatch), "customEffect");
    private static readonly FieldInfo? SpriteBatchTransformMatrixField = GetPrivateField(typeof(SpriteBatch), "transformMatrix");

    public override void Load()
    {
        InitializeIfNeeded();
    }

    public override void OnModLoad()
    {
        InitializeIfNeeded();
    }

    public override void Unload()
    {
        DeinitializeIfNeeded();
    }

    public override void OnModUnload()
    {
        DeinitializeIfNeeded();
    }

    private static void InitializeIfNeeded()
    {
        if (_initialized || Main.dedServ)
            return;

        try
        {
            _state = new LuxcinderTeamTipsPopupUI();
            _state.Activate();

            On_Main.UpdateMenu += On_Main_UpdateMenu;
            On_Main.DrawMenu += On_Main_DrawMenu;
            TryInstallDrawMenuIlHook();

            _initialized = true;
        }
        catch (Exception ex)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Error("[TeamTipsPopup] init failed", ex);
        }
    }

    private static void DeinitializeIfNeeded()
    {
        if (!_initialized)
            return;

        try
        {
            On_Main.UpdateMenu -= On_Main_UpdateMenu;
            On_Main.DrawMenu -= On_Main_DrawMenu;
            TryUninstallDrawMenuIlHook();
        }
        catch
        {
        }

        _initialized = false;
        _installedDrawMenuIlHook = false;
        _drawMenuIlInserted = false;
        _loggedDrawMenuIlInsertResult = false;
        _state = null;
        _prevMouseLeft = false;
        _prevMouseRight = false;
        _prevEscDown = false;
        _swallowEscUntilReleased = false;
    }

    private static void On_Main_UpdateMenu(On_Main.orig_UpdateMenu orig)
    {
        if (ShouldShowInCurrentMenu() && _state != null)
        {
            KeyboardState keyStateBefore = Main.keyState;

            bool escDown = Main.keyState.IsKeyDown(Keys.Escape);
            bool escJustPressed = (escDown && !_prevEscDown) || (escDown && !Main.oldKeyState.IsKeyDown(Keys.Escape));
            _prevEscDown = escDown;

            if (escJustPressed && _state.IsPopupVisible)
            {
                _state.Close();
                _swallowEscUntilReleased = true;
            }

            // 吞掉 ESC（直到松开），避免“关弹窗”这次 ESC 继续被原版主菜单当成返回/退出。
            if (_swallowEscUntilReleased)
            {
                if (!escDown)
                    _swallowEscUntilReleased = false;
                else
                    Main.keyState = RemoveEscapeKey(Main.keyState);
            }

            GameTime gt = Main.gameTimeCache ?? Main._drawInterfaceGameTime ?? new GameTime();
            bool consumed = UpdateUiIfNeeded(gt);
            if (consumed)
            {
                // 吞掉本帧点击，避免“点弹窗同时点到背后菜单项”。
                // 只动 Release：不改 mouseLeft/mouseRight，防止长按导致下一帧被当成“再次按下”。
                Main.mouseLeftRelease = false;
                Main.mouseRightRelease = false;
            }

            orig();
            Main.keyState = keyStateBefore;
            return;
        }

        orig();
    }

    private static void On_Main_DrawMenu(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        orig(self, gameTime);

        if (!_drawMenuIlInserted)
            DrawMenuOverlayLayer(gameTime);
    }

    private static bool UpdateUiIfNeeded(GameTime gameTime)
    {
        bool consumed = false;
        try
        {
            _state!.EnsureAutoPopupOnce();
            _state.Update(gameTime);
            _state.Recalculate();

            bool rawMouseLeft = Main.mouseLeft;
            bool rawMouseRight = Main.mouseRight;

            Vector2 uiMouse = GetUIMousePosition();
            bool justPressedLeft = rawMouseLeft && !_prevMouseLeft;
            bool justPressedRight = rawMouseRight && !_prevMouseRight;

            // 主菜单阶段原版菜单会先消费输入：这里用命中检测做一套最小的“手动点击”，保证按钮一定能点到。
            consumed = _state.HandleMenuInput(uiMouse, justPressedLeft);

            _prevMouseLeft = rawMouseLeft;
            _prevMouseRight = rawMouseRight;

            if (consumed)
            {
                // 双保险：除了 mouseLeftRelease，还顺手把 mouseLeft/mouseRight 清掉，确保原版菜单不会响应“按下态”。
                Main.mouseLeft = false;
                Main.mouseRight = false;
                Main.mouseLeftRelease = false;
                Main.mouseRightRelease = false;
            }
            else if (justPressedRight && _state.IsPopupVisible)
            {
                // 弹窗打开时右键也不应该点穿到底层。
                consumed = true;
                Main.mouseRight = false;
                Main.mouseRightRelease = false;
            }
        }
        catch
        {
        }

        return consumed;
    }

    private static void TryInstallDrawMenuIlHook()
    {
        if (_installedDrawMenuIlHook || Main.dedServ)
            return;

        try
        {
            IL_Main.DrawMenu += IL_Main_DrawMenu;
            _installedDrawMenuIlHook = true;
        }
        catch (Exception ex)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Warn("[TeamTipsPopup] IL_Main.DrawMenu hook install failed: " + ex.GetType().Name);
        }
    }

    private static void TryUninstallDrawMenuIlHook()
    {
        if (!_installedDrawMenuIlHook)
            return;

        try
        {
            IL_Main.DrawMenu -= IL_Main_DrawMenu;
        }
        catch
        {
        }
    }

    private static void IL_Main_DrawMenu(ILContext il)
    {
        bool inserted = false;
        string insertKind = "none";

        // 首选：插到“画鼠标”之前，保证光标永远在最上层。
        try
        {
            ILCursor? c = null;

            var c1 = new ILCursor(il);
            if (TryGotoNextCall(c1, MoveType.Before, typeof(Main).FullName!, "DrawCursor"))
            {
                c = c1;
                insertKind = "before Terraria.Main.DrawCursor";
            }
            else
            {
                var c2 = new ILCursor(il);
                if (TryGotoNextCallNameOnly(c2, MoveType.Before, "DrawCursor"))
                {
                    c = c2;
                    insertKind = "before *.DrawCursor (name-only)";
                }
            }

            if (c != null)
            {
                c.Emit(OpCodes.Ldarg_1);
                c.EmitDelegate<Action<GameTime>>(DrawMenuOverlayLayer);
                inserted = true;
            }
        }
        catch
        {
        }

        // 兜底：某些版本 DrawMenu 不直接调用 DrawCursor，则插在 MenuUI.Draw 之后（通常仍在光标之前）。
        if (!inserted)
        {
            try
            {
                var c = new ILCursor(il);
                if (TryGotoNextCall(c, MoveType.After, typeof(UserInterface).FullName!, "Draw"))
                {
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Action<GameTime>>(DrawMenuOverlayLayer);
                    inserted = true;
                    insertKind = "after Terraria.UI.UserInterface.Draw";
                }
            }
            catch
            {
            }
        }

        _drawMenuIlInserted = inserted;
        if (!_loggedDrawMenuIlInsertResult)
        {
            _loggedDrawMenuIlInsertResult = true;
            var logger = ModContent.GetInstance<Luxcinder>().Logger;
            if (inserted)
                logger.Info("[TeamTipsPopup] DrawMenu IL insert ok: " + insertKind);
            else
                logger.Warn("[TeamTipsPopup] DrawMenu IL insert failed, fallback to On_Main.DrawMenu.");
        }
    }

    private static bool TryGotoNextCall(ILCursor c, MoveType moveType, string declaringTypeFullName, string methodName)
    {
        return c.TryGotoNext(
            moveType,
            i =>
            {
                if (i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt)
                    return false;
                if (i.Operand is not MethodReference mr)
                    return false;
                if (!string.Equals(mr.Name, methodName, StringComparison.Ordinal))
                    return false;
                return string.Equals(mr.DeclaringType?.FullName, declaringTypeFullName, StringComparison.Ordinal);
            });
    }

    private static bool TryGotoNextCallNameOnly(ILCursor c, MoveType moveType, string methodName)
    {
        return c.TryGotoNext(
            moveType,
            i =>
            {
                if (i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt)
                    return false;
                if (i.Operand is not MethodReference mr)
                    return false;
                return string.Equals(mr.Name, methodName, StringComparison.Ordinal);
            });
    }

    private static void DrawMenuOverlayLayer(GameTime gameTime)
    {
        if (Main.dedServ || _state == null)
            return;

        if (!ShouldShowInCurrentMenu())
            return;

        SpriteBatch sb = Main.spriteBatch;
        bool wasBegun = IsSpriteBatchBegun(sb);
        SpriteBatchState prev = default;
        bool endedOriginal = false;
        bool beganOverlay = false;

        try
        {
            if (wasBegun)
            {
                prev = CaptureSpriteBatchState(sb);
                try
                {
                    sb.End();
                    endedOriginal = true;
                }
                catch
                {
                    return;
                }
            }

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.NonPremultiplied,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                effect: null,
                transformMatrix: Main.UIScaleMatrix);
            beganOverlay = true;

            _state.Recalculate();
            _state.Draw(sb);
        }
        catch
        {
        }
        finally
        {
            if (beganOverlay)
            {
                try { sb.End(); } catch { }
            }

            if (endedOriginal)
            {
                RestoreSpriteBatchState(sb, prev);
            }
        }
    }

    private static Vector2 GetUIMousePosition()
    {
        try
        {
            var mouse = new Vector2(Main.mouseX, Main.mouseY);
            return Vector2.Transform(mouse, Matrix.Invert(Main.UIScaleMatrix));
        }
        catch
        {
            return new Vector2(Main.mouseX, Main.mouseY);
        }
    }

    private static KeyboardState RemoveEscapeKey(KeyboardState state)
    {
        try
        {
            Keys[] keys = state.GetPressedKeys();
            if (keys == null || keys.Length == 0)
                return state;

            int count = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != Keys.Escape)
                    count++;
            }

            if (count == keys.Length)
                return state;

            var filtered = new Keys[count];
            int j = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == Keys.Escape)
                    continue;
                filtered[j++] = keys[i];
            }

            return new KeyboardState(filtered);
        }
        catch
        {
            return state;
        }
    }

    private struct SpriteBatchState
    {
        public SpriteSortMode SortMode;
        public BlendState? BlendState;
        public SamplerState? SamplerState;
        public DepthStencilState? DepthStencilState;
        public RasterizerState? RasterizerState;
        public Effect? Effect;
        public Matrix TransformMatrix;
        public Rectangle ScissorRectangle;
    }

    private static SpriteBatchState CaptureSpriteBatchState(SpriteBatch sb)
    {
        var gd = sb.GraphicsDevice;
        Matrix matrix = GetPrivateFieldValue<Matrix>(sb, SpriteBatchTransformMatrixField);
        if (IsDefaultMatrix(matrix))
            matrix = Matrix.Identity;

        return new SpriteBatchState
        {
            SortMode = GetPrivateFieldValue<SpriteSortMode>(sb, SpriteBatchSortModeField),
            BlendState = GetPrivateFieldValue<BlendState>(sb, SpriteBatchBlendStateField),
            SamplerState = GetPrivateFieldValue<SamplerState>(sb, SpriteBatchSamplerStateField),
            DepthStencilState = GetPrivateFieldValue<DepthStencilState>(sb, SpriteBatchDepthStencilStateField),
            RasterizerState = GetPrivateFieldValue<RasterizerState>(sb, SpriteBatchRasterizerStateField),
            Effect = GetPrivateFieldValue<Effect>(sb, SpriteBatchEffectField),
            TransformMatrix = matrix,
            ScissorRectangle = gd.ScissorRectangle,
        };
    }

    private static void RestoreSpriteBatchState(SpriteBatch sb, SpriteBatchState state)
    {
        try
        {
            sb.GraphicsDevice.ScissorRectangle = state.ScissorRectangle;
            sb.Begin(
                state.SortMode,
                state.BlendState,
                state.SamplerState,
                state.DepthStencilState,
                state.RasterizerState,
                state.Effect,
                state.TransformMatrix);
        }
        catch
        {
        }
    }

    private static bool IsDefaultMatrix(Matrix m)
    {
        return m.M11 == 0f && m.M12 == 0f && m.M13 == 0f && m.M14 == 0f &&
               m.M21 == 0f && m.M22 == 0f && m.M23 == 0f && m.M24 == 0f &&
               m.M31 == 0f && m.M32 == 0f && m.M33 == 0f && m.M34 == 0f &&
               m.M41 == 0f && m.M42 == 0f && m.M43 == 0f && m.M44 == 0f;
    }

    private static T GetPrivateFieldValue<T>(object obj, FieldInfo? field)
    {
        try
        {
            if (field == null)
                return default!;

            object? value = field.GetValue(obj);
            if (value == null)
                return default!;

            return (T)value;
        }
        catch
        {
            return default!;
        }
    }

    private static FieldInfo? GetPrivateField(Type type, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

        FieldInfo? f =
            type.GetField(name, flags) ??
            type.GetField("_" + name, flags);

        if (f != null)
            return f;

        Type? t = type.BaseType;
        while (t != null)
        {
            f =
                t.GetField(name, flags) ??
                t.GetField("_" + name, flags);

            if (f != null)
                return f;

            t = t.BaseType;
        }

        return null;
    }

    private static bool IsSpriteBatchBegun(SpriteBatch sb)
    {
        try
        {
            if (SpriteBatchBeginCalledField == null)
                return false;
            if (SpriteBatchBeginCalledField.FieldType != typeof(bool))
                return false;
            return SpriteBatchBeginCalledField.GetValue(sb) is bool began && began;
        }
        catch
        {
            return false;
        }
    }

    private static bool ShouldShowInCurrentMenu()
        => Main.gameMenu && Main.menuMode == 0;
}
