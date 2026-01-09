using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Content;
using System;
using System.Reflection;
using Luxcinder.Common.Lifecycle;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    // 目标：把“我们的背景图”插入到原版绘制流程中间（原版背景之后、UI/进度条之前），
    // 且仅覆盖“创建世界 -> 世界生成”路径，并在生成结束回到世界列表时提供撕裂退场。
    public class WorldGenWallpaperLayerSystem : ModSystem
    {
        private const string DrawMenuIlHookKey = "Menu.WorldGenWallpaperLayer.IL_Main.DrawMenu";

        private static Asset<Texture2D> _wallpaperAsset;

        private static bool _lastWorldGen;
        private static bool _exitActive;
        private static bool _wasActive;
        private static bool _ilDrawMenuInserted;

        private static TimeSpan _lastDrawMenuTotalTime;
        private static bool _drewThisFrame;

        private static readonly FieldInfo SpriteBatchBeginCalledField =
            typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
            typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

        public override void OnModLoad()
        {
            if (Main.dedServ)
                return;

            // 提前触发异步加载，避免在模组加载阶段阻塞。
            _wallpaperAsset = ModContent.Request<Texture2D>(
                "Luxcinder/Content/Page/StorPage01",
                AssetRequestMode.AsyncLoad);

            TryInstallDrawMenuILHook();
        }

        public override void OnModUnload()
        {
            _wallpaperAsset = null;
            _lastWorldGen = false;
            _exitActive = false;
            _wasActive = false;
            _ilDrawMenuInserted = false;
            _lastDrawMenuTotalTime = default;
            _drewThisFrame = false;
        }

        private static void TryInstallDrawMenuILHook()
        {
            if (LuxLifecycle.IsHookInstalled(DrawMenuIlHookKey))
                return;

            if (LuxLifecycle.TryInstallHook(
                    DrawMenuIlHookKey,
                    () =>
                    {
                        IL_Main.DrawMenu += IL_DrawMenu;
                        return new ActionDisposable(static () =>
                        {
                            try { IL_Main.DrawMenu -= IL_DrawMenu; } catch { }
                        });
                    },
                    out var error))
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL_Main.DrawMenu hook installed.");
            }
            else
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL_Main.DrawMenu hook failed: " + (error?.GetType().Name ?? "Unknown"));
            }
        }

        private static void IL_DrawMenu(ILContext il)
        {
            bool insertedAny = false;

            try
            {
                var c = new ILCursor(il);
                if (TryGotoNextCall(c, MoveType.Before, typeof(Main).FullName, "DrawWorldGen"))
                {
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Action<GameTime>>(DrawMenuLayer_BeforeWorldGen);
                    insertedAny = true;
                }
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL insert before Main.DrawWorldGen failed: " + ex.GetType().Name);
            }

            try
            {
                var c = new ILCursor(il);
                if (TryGotoNextCall(c, MoveType.Before, typeof(UserInterface).FullName, "Draw"))
                {
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Action<GameTime>>(DrawMenuLayer_BeforeMenuUI);
                    insertedAny = true;
                }
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL insert before UserInterface.Draw failed: " + ex.GetType().Name);
            }

            _ilDrawMenuInserted = insertedAny;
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

        private static void DrawMenuLayer_BeforeWorldGen(GameTime gameTime)
        {
            // 优先点：世界生成进度条通常在 DrawWorldGen 内绘制，把图片放在这里能保证不遮挡进度条。
            DrawMenuLayer(gameTime, preferDrawWhenWorldGen: true);
        }

        private static void DrawMenuLayer_BeforeMenuUI(GameTime gameTime)
        {
            // 通用点：用于退场（回到世界列表）等没有 DrawWorldGen 的场景，确保图片在 UI 控件之下。
            DrawMenuLayer(gameTime, preferDrawWhenWorldGen: false);
        }

        private static void DrawMenuLayer(GameTime gameTime, bool preferDrawWhenWorldGen)
        {
            if (!_ilDrawMenuInserted)
                return;

            // 两个插入点都可能触发：每帧只允许绘制一次。
            if (!MarkDrawOncePerFrame(gameTime))
                return;

            // 只要进入过创建世界界面，就打开窗口期（冗余兜底；主逻辑在 WorldGenTransitionArmerSystem）。
            Type menuState = Main.MenuUI?.CurrentState?.GetType();
            if (menuState != null && typeof(UIWorldCreation).IsAssignableFrom(menuState))
                WorldGenSplashState.ArmingFromWorldCreation = true;

            bool nowWorldGen = WorldGen.gen;

            if (nowWorldGen && !WorldGenSplashState.Armed && WorldGenSplashState.ArmingFromWorldCreation)
            {
                WorldGenSplashState.Armed = true;
                WorldGenSplashState.ArmingFromWorldCreation = false;
            }

            // worldgen 结束：触发退场（回世界列表时需要）。
            if (_lastWorldGen && !nowWorldGen && WorldGenSplashState.Armed)
            {
                _exitActive = true;
                TearTransition.Reset();
                TearTransition.Request(restartIfActive: true);
                WorldGenSplashState.Reset();
            }

            _lastWorldGen = nowWorldGen;

            bool drawEnter = nowWorldGen && WorldGenSplashState.Armed;
            bool drawExit = !nowWorldGen && _exitActive;

            // 当 preferDrawWhenWorldGen==true 时：只在 worldgen 阶段画，避免两个注入点抢先在不合适的位置画。
            if (preferDrawWhenWorldGen && !drawEnter)
                return;

            if (!drawEnter && !drawExit)
            {
                _wasActive = false;
                return;
            }

            EnsureAssetsLoaded(drawEnter || drawExit);
            Texture2D wallpaper = _wallpaperAsset?.Value;
            if (wallpaper == null)
                return;

            if (!_wasActive)
            {
                TearTransition.Reset();
                TearTransition.Request(restartIfActive: true);
            }

            _wasActive = true;
            TearTransition.Update(gameTime);

            Rectangle screen = new Rectangle(0, 0, Math.Max(1, Main.screenWidth), Math.Max(1, Main.screenHeight));
            Rectangle dest = ComputeCoverDest(wallpaper.Width, wallpaper.Height, screen);

            TryDrawWallpaper(Main.spriteBatch, wallpaper, screen, dest, outsideReveal: drawExit);

            if (drawExit && TearTransition.Progress >= 0.999f && !TearTransition.IsActive)
            {
                _exitActive = false;
                TearTransition.Reset();
                _wasActive = false;
            }
        }

        private static bool MarkDrawOncePerFrame(GameTime gameTime)
        {
            TimeSpan now = default;
            try { now = gameTime.TotalGameTime; } catch { now = default; }

            if (_lastDrawMenuTotalTime != now)
            {
                _lastDrawMenuTotalTime = now;
                _drewThisFrame = false;
            }

            if (_drewThisFrame)
                return false;

            _drewThisFrame = true;
            return true;
        }

        private static void EnsureAssetsLoaded(bool allowImmediateLoad)
        {
            if (_wallpaperAsset == null)
            {
                _wallpaperAsset = ModContent.Request<Texture2D>(
                    "Luxcinder/Content/Page/StorPage01",
                    AssetRequestMode.AsyncLoad);
            }

            if (!allowImmediateLoad)
                return;

            // 世界生成阶段必须稳定显示：若异步仍未完成，则在此处兜底为同步加载。
            try
            {
                _ = _wallpaperAsset.Value;
            }
            catch
            {
                try
                {
                    _wallpaperAsset = ModContent.Request<Texture2D>(
                        "Luxcinder/Content/Page/StorPage01",
                        AssetRequestMode.ImmediateLoad);
                }
                catch
                {
                }
            }
        }

        private static Rectangle ComputeCoverDest(int textureWidth, int textureHeight, Rectangle screen)
        {
            float scale = Math.Max(screen.Width / (float)textureWidth, screen.Height / (float)textureHeight);
            int destW = Math.Max(1, (int)Math.Ceiling(textureWidth * scale));
            int destH = Math.Max(1, (int)Math.Ceiling(textureHeight * scale));
            return new Rectangle((screen.Width - destW) / 2, (screen.Height - destH) / 2, destW, destH);
        }

        private static void TryDrawWallpaper(SpriteBatch sb, Texture2D wallpaper, Rectangle screen, Rectangle dest, bool outsideReveal)
        {
            bool beganHere = false;
            try
            {
                if (!IsSpriteBatchBegun(sb))
                {
                    try
                    {
                        sb.Begin(
                            SpriteSortMode.Deferred,
                            BlendState.AlphaBlend,
                            SamplerState.LinearClamp,
                            DepthStencilState.None,
                            RasterizerState.CullNone);
                        beganHere = true;
                    }
                    catch
                    {
                        beganHere = false;
                    }
                }

                if (outsideReveal)
                    TearTransition.DrawTextureOutsideReveal(sb, wallpaper, dest, screen, Color.White);
                else
                    TearTransition.DrawTextureReveal(sb, wallpaper, dest, screen, Color.White);
            }
            catch
            {
            }
            finally
            {
                if (beganHere)
                {
                    try { sb.End(); } catch { }
                }
            }
        }

        private static bool IsSpriteBatchBegun(SpriteBatch sb)
        {
            try
            {
                if (SpriteBatchBeginCalledField == null)
                    return false;
                if (SpriteBatchBeginCalledField.FieldType != typeof(bool))
                    return false;
                return (bool)SpriteBatchBeginCalledField.GetValue(sb);
            }
            catch
            {
                return false;
            }
        }
    }
}
