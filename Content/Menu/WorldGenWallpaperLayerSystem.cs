using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Content;
using System;
using System.Reflection;
using Luxcinder;
using Terraria;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.GameContent.UI.States;
using Terraria.ModLoader;
using Terraria.UI;
using Luxcinder.Content.World.OlympusRange;

namespace Luxcinder.Content.Menu
{
    // 鐩爣锛氭妸鈥滄垜浠殑鑳屾櫙鍥锯€濇彃鍏ュ埌鍘熺増缁樺埗娴佺▼涓棿锛堝師鐗堣儗鏅箣鍚庛€乁I/杩涘害鏉′箣鍓嶏級锛?
    // 涓斾粎瑕嗙洊鈥滃垱寤轰笘鐣?-> 涓栫晫鐢熸垚鈥濊矾寰勶紝骞跺湪鐢熸垚缁撴潫鍥炲埌涓栫晫鍒楄〃鏃舵彁渚涙挄瑁傞€€鍦恒€?
    public class WorldGenWallpaperLayerSystem : ModSystem
    {
        private static Asset<Texture2D> _wallpaperAsset;

        private static bool _lastWorldGen;
        private static bool _exitActive;
        private static bool _wasActive;

        private static bool _installedIlDrawMenuHook;
        private static bool _ilDrawMenuInserted;

        private static TimeSpan _lastDrawMenuTotalTime;
        private static bool _drewThisFrame;

        private static readonly FieldInfo SpriteBatchBeginCalledField =
            typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
            typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly Color OlympusTextGray = new Color(170, 170, 182);
        private static readonly Color OlympusTextWhite = new Color(244, 244, 244);
        private static readonly Color OlympusTextGold = new Color(242, 206, 120);
        private const float OlympusTextScale = 1.05f;
        private const float OlympusTextYRatio = 0.32f;

        public override void OnModLoad()
        {
            if (Main.dedServ)
                return;

            // 鎻愬墠瑙﹀彂寮傛鍔犺浇锛岄伩鍏嶅湪妯＄粍鍔犺浇闃舵闃诲銆?
            _wallpaperAsset = ModContent.Request<Texture2D>(
                "Luxcinder/Content/Page/StorPage01",
                AssetRequestMode.AsyncLoad);

            TryInstallDrawMenuILHook();
        }

        public override void OnModUnload()
        {
            try
            {
                if (_installedIlDrawMenuHook)
                    IL_Main.DrawMenu -= IL_DrawMenu;
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL_Main.DrawMenu unhook failed: " + ex.GetType().Name);
            }

            _wallpaperAsset = null;
            _lastWorldGen = false;
            _exitActive = false;
            _wasActive = false;
            _installedIlDrawMenuHook = false;
            _ilDrawMenuInserted = false;
            _lastDrawMenuTotalTime = default;
            _drewThisFrame = false;
        }

        private static void TryInstallDrawMenuILHook()
        {
            if (_installedIlDrawMenuHook)
                return;

            try
            {
                IL_Main.DrawMenu += IL_DrawMenu;
                _installedIlDrawMenuHook = true;
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL_Main.DrawMenu hook installed.");
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL_Main.DrawMenu hook failed: " + ex.GetType().Name);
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
                if (TryGotoNextCall(c, MoveType.After, typeof(Main).FullName, "DrawWorldGen"))
                {
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Action<GameTime>>(DrawMenuLayer_AfterWorldGen);
                    insertedAny = true;
                }
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[WorldGenWallpaperLayer] IL insert after Main.DrawWorldGen failed: " + ex.GetType().Name);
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
            // 浼樺厛鐐癸細涓栫晫鐢熸垚杩涘害鏉￠€氬父鍦?DrawWorldGen 鍐呯粯鍒讹紝鎶婂浘鐗囨斁鍦ㄨ繖閲岃兘淇濊瘉涓嶉伄鎸¤繘搴︽潯銆?
            DrawMenuLayer(gameTime, preferDrawWhenWorldGen: true);
        }

        private static void DrawMenuLayer_AfterWorldGen(GameTime gameTime)
        {
            _ = gameTime;
            if (!_ilDrawMenuInserted)
                return;

            if (!WorldGen.gen || !WorldGenSplashState.Armed || !OlympusRangeWorldGen.OlympusRangeActive)
                return;

            TryDrawOlympusRangeProgressText(Main.spriteBatch);
        }

        private static void DrawMenuLayer_BeforeMenuUI(GameTime gameTime)
        {
            // 閫氱敤鐐癸細鐢ㄤ簬閫€鍦猴紙鍥炲埌涓栫晫鍒楄〃锛夌瓑娌℃湁 DrawWorldGen 鐨勫満鏅紝纭繚鍥剧墖鍦?UI 鎺т欢涔嬩笅銆?
            DrawMenuLayer(gameTime, preferDrawWhenWorldGen: false);
        }

        private static void DrawMenuLayer(GameTime gameTime, bool preferDrawWhenWorldGen)
        {
            if (!_ilDrawMenuInserted)
                return;

            // 涓や釜鎻掑叆鐐归兘鍙兘瑙﹀彂锛氭瘡甯у彧鍏佽缁樺埗涓€娆°€?
            if (!MarkDrawOncePerFrame(gameTime))
                return;

            // 鍙杩涘叆杩囧垱寤轰笘鐣岀晫闈紝灏辨墦寮€绐楀彛鏈燂紙鍐椾綑鍏滃簳锛涗富閫昏緫鍦?WorldGenTransitionArmerSystem锛夈€?
            Type menuState = Main.MenuUI?.CurrentState?.GetType();
            if (menuState != null && typeof(UIWorldCreation).IsAssignableFrom(menuState))
                WorldGenSplashState.ArmingFromWorldCreation = true;

            bool nowWorldGen = WorldGen.gen;

            if (nowWorldGen && !WorldGenSplashState.Armed && WorldGenSplashState.ArmingFromWorldCreation)
            {
                WorldGenSplashState.Armed = true;
                WorldGenSplashState.ArmingFromWorldCreation = false;
            }

            // worldgen 缁撴潫锛氳Е鍙戦€€鍦猴紙鍥炰笘鐣屽垪琛ㄦ椂闇€瑕侊級銆?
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

            // 褰?preferDrawWhenWorldGen==true 鏃讹細鍙湪 worldgen 闃舵鐢伙紝閬垮厤涓や釜娉ㄥ叆鐐规姠鍏堝湪涓嶅悎閫傜殑浣嶇疆鐢汇€?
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

            // 涓栫晫鐢熸垚闃舵蹇呴』绋冲畾鏄剧ず锛氳嫢寮傛浠嶆湭瀹屾垚锛屽垯鍦ㄦ澶勫厹搴曚负鍚屾鍔犺浇銆?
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

        private static void TryDrawOlympusRangeProgressText(SpriteBatch sb)
        {
            string text = OlympusRangeWorldGen.OlympusRangeProgressText;
            if (string.IsNullOrEmpty(text))
                return;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            float scale = OlympusTextScale;
            Vector2 size = font.MeasureString(text) * scale;
            if (size.X <= 1f || size.Y <= 1f)
                return;

            float x = (Main.screenWidth - size.X) * 0.5f;
            float y = Main.screenHeight * OlympusTextYRatio;
            Vector2 pos = new Vector2(x, y);

            bool beganHere = false;
            try
            {
                if (!IsSpriteBatchBegun(sb))
                {
                    sb.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.AlphaBlend,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        RasterizerState.CullNone);
                    beganHere = true;
                }

                DrawGradientString(sb, font, text, pos, scale);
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

        private static void DrawGradientString(SpriteBatch sb, DynamicSpriteFont font, string text, Vector2 pos, float scale)
        {
            float totalWidth = font.MeasureString(text).X * scale;
            float denom = Math.Max(1f, totalWidth);
            float xCursor = pos.X;

            Vector2 shadowOffset = new Vector2(1.2f, 1.2f);
            Color shadow = new Color(0, 0, 0, 160);

            for (int i = 0; i < text.Length; i++)
            {
                string ch = text[i].ToString();
                Vector2 size = font.MeasureString(ch) * scale;

                float t = (xCursor - pos.X) / denom;
                Color c = SampleOlympusGradient(t);

                Vector2 basePos = new Vector2(xCursor, pos.Y);
                sb.DrawString(font, ch, basePos + shadowOffset, shadow, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, basePos, c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);

                xCursor += size.X;
            }
        }

        private static Color SampleOlympusGradient(float t)
        {
            if (t <= 0f)
                return OlympusTextGray;
            if (t >= 1f)
                return OlympusTextGold;
            if (t <= 0.5f)
                return Color.Lerp(OlympusTextGray, OlympusTextWhite, t / 0.5f);

            return Color.Lerp(OlympusTextWhite, OlympusTextGold, (t - 0.5f) / 0.5f);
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



