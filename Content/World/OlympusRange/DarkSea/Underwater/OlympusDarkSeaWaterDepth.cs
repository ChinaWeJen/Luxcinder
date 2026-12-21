using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.Liquid;
using Terraria.Graphics;
using Terraria.Graphics.Light;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed partial class OlympusDarkSeaWaterDepth : ModSystem
{
    internal static float SurfaceWorldY => OlympusDarkSea.WaterY * 16f + 2f;
    internal const int LiquidFadeDepth = 4 * 16;
    private const int SunlightDepth = 205;
    private const int GradientHeight = 1024;
    private const int GradientNightSteps = 64;
    private const int SwellGradientRows = 64;
    private const int SwellGradientDepth = SunlightDepth * 16 * SwellGradientRows / GradientHeight;
    private const int SurfaceColumnWidth = 2;
    private static readonly Color Abyss = new(10, 16, 29);
    private static readonly Color NightAbyss = new(7, 11, 23);
    private static readonly Vector3 WaterLightTint = new(.60f, .81f, .96f);
    private Texture2D _clearWater;
    private Texture2D _stormWater;
    private Texture2D _beams;
    private const string Art = "Luxcinder/Content/World/OlympusRange/Depths/";
    private Asset<Texture2D> _veil;
    private Asset<Texture2D> _scarps;
    private Asset<Texture2D> _middleScarps;
    private Asset<Texture2D> _foregroundScarps;
    private Asset<Texture2D> _seafloorSediment;
    private Asset<Texture2D> _seafloorShelf;
    private Asset<Texture2D> _seafloorRubble;
    private Asset<Texture2D> _shadow;
    private Asset<Texture2D> _shadowBlink;
    private Asset<Texture2D> _shadowEyeLight;
    private OlympusSoundingRig _shadowRig;
    private Asset<Texture2D> _currentSilt;
    private Vector2 _visibilityCenter;
    private float _visibility;
    private Hook _sharedUnderwaterHook;

    public override void Load()
    {
        _veil = ModContent.Request<Texture2D>(Art + "Veil");
        _scarps = ModContent.Request<Texture2D>(Art + "Scarps");
        _middleScarps = ModContent.Request<Texture2D>(Art + "ScarpsMiddle");
        _foregroundScarps = ModContent.Request<Texture2D>(Art + "ScarpsForeground");
        _seafloorSediment = ModContent.Request<Texture2D>(Art + "SeafloorSediment");
        _seafloorShelf = ModContent.Request<Texture2D>(Art + "SeafloorShelf");
        _seafloorRubble = ModContent.Request<Texture2D>(Art + "SeafloorRubble");
        _shadow = ModContent.Request<Texture2D>(Art + "SoundingRig");
        _shadowBlink = ModContent.Request<Texture2D>(Art + "SoundingBlink");
        _shadowEyeLight = ModContent.Request<Texture2D>(Art + "SoundingEyeLight");
        _currentSilt = ModContent.Request<Texture2D>(Art + "CurrentSilt");
        LoadPressureShade();
        On_Main.DrawBackground += DrawCaveBackground;
        On_Main.DrawUnderworldBackground += DrawUnderworldBackground;
        On_Main.DrawBackgroundBlackFill += DrawWaterBackground;
        On_Main.DrawLiquid += DrawLiquid;
        IL_LiquidRenderer.InternalPrepareDraw += FillWaterBehindRuins;
        IL_LiquidRenderer.DrawNormalLiquids += FadeSurfaceLiquid;
        On_TileDrawing.DrawTile_LiquidBehindTile += DrawLiquidBehindStationaryTile;
        On_TileLightScanner.ApplyHellLight += ApplyHellLight;
        On_TileLightScanner.GetTileLight += AddWaterLight;
    }

    public override void PostSetupContent()
    {
        if (!ModLoader.TryGetMod("LuxSR", out Mod sr))
            return;

        MethodInfo render = sr.Code.GetType("LuxSR.Common.Graphics.Post.UnderwaterEffect")?.GetMethod(
            "Render", BindingFlags.Static | BindingFlags.NonPublic,
            null, [typeof(GraphicsDevice), typeof(SpriteBatch), typeof(Texture2D), typeof(RenderTarget2D), typeof(float)], null);
        if (render == null)
        {
            Mod.Logger.Warn("Could not locate the LuxSR underwater pass for the Dark Sea.");
            return;
        }

        try
        {
            _sharedUnderwaterHook = new Hook(render, BlendSharedUnderwater);
        }
        catch (Exception error)
        {
            Mod.Logger.Warn("Could not hook the LuxSR underwater pass for the Dark Sea.", error);
        }
    }

    private static void BlendSharedUnderwater(
        Action<GraphicsDevice, SpriteBatch, Texture2D, RenderTarget2D, float> orig,
        GraphicsDevice device, SpriteBatch batch, Texture2D scene, RenderTarget2D destination, float amount)
    {
        Player player = Main.LocalPlayer;
        if (!Main.gameMenu && player.active && OlympusDarkSeaHazards.InSea(player))
        {
            float depth = (player.Center.Y - SurfaceWorldY) / 16f;
            float takeover = MathHelper.SmoothStep(0f, 1f, (depth - 27f) / 52f);
            // The Dark Sea has its own extinction and near-field light. Blend out the generic screen grade.
            amount *= 1f - takeover * OlympusDarkSea.WaterBlend(player.Center.X);
        }
        orig(device, batch, scene, destination, amount);
    }

    public override void PostUpdateEverything()
    {
        Player player = Main.LocalPlayer;
        bool submerged = player.active && OlympusDarkSeaHazards.InSea(player);
        float depth = submerged ? (player.Center.Y - SurfaceWorldY) / 16f : 0f;
        UpdatePressureShade(player, depth);

        _visibility = 0f;
        if (!submerged)
            return;

        _visibilityCenter = player.Center;
        _visibility = MathHelper.SmoothStep(0f, 1f, (depth - 49f) / 40f);
    }

    public override void OnWorldUnload()
    {
        _visibility = 0f;
        ClearPressureShade();
    }

    public override void Unload()
    {
        On_Main.DrawBackground -= DrawCaveBackground;
        On_Main.DrawUnderworldBackground -= DrawUnderworldBackground;
        On_Main.DrawBackgroundBlackFill -= DrawWaterBackground;
        On_Main.DrawLiquid -= DrawLiquid;
        IL_LiquidRenderer.InternalPrepareDraw -= FillWaterBehindRuins;
        IL_LiquidRenderer.DrawNormalLiquids -= FadeSurfaceLiquid;
        On_TileDrawing.DrawTile_LiquidBehindTile -= DrawLiquidBehindStationaryTile;
        On_TileLightScanner.ApplyHellLight -= ApplyHellLight;
        On_TileLightScanner.GetTileLight -= AddWaterLight;
        _sharedUnderwaterHook?.Dispose();
        _sharedUnderwaterHook = null;
        ClearPressureShade();
        _pressureFilter = null;

        if (_clearWater is { } clearWater) Main.QueueMainThreadAction(clearWater.Dispose);
        if (_stormWater is { } stormWater) Main.QueueMainThreadAction(stormWater.Dispose);
        if (_beams is { } beams) Main.QueueMainThreadAction(beams.Dispose);
        if (_shadowRig is { } shadowRig) Main.QueueMainThreadAction(shadowRig.Dispose);
        _shadowRig = null;
        _clearWater = _stormWater = _beams = null;
    }

    private static void DrawCaveBackground(On_Main.orig_DrawBackground orig, Main main)
    {
        if (Main.gameMenu || (!OlympusDarkSea.Local && !OlympusNemoPoint.Active))
            orig(main);
    }

    private static void DrawUnderworldBackground(On_Main.orig_DrawUnderworldBackground orig, Main main, bool flat)
    {
        if (Main.gameMenu || (!OlympusDarkSea.Local && !OlympusNemoPoint.Active))
            orig(main, flat);
    }

    private static void ApplyHellLight(On_TileLightScanner.orig_ApplyHellLight orig, TileLightScanner scanner,
        Tile tile, int x, int y, ref Vector3 lightColor)
    {
        if (!OlympusDarkSea.Local && !OlympusNemoPoint.Active)
            orig(scanner, tile, x, y, ref lightColor);
    }

    private static void DrawLiquid(On_Main.orig_DrawLiquid orig, Main main, bool background, int waterStyle,
        float opacity, bool drawSinglePassLiquids)
    {
        if (!Main.gameMenu && OlympusDarkSea.Local)
        {
            float depth = (Main.screenPosition.Y + Main.screenHeight * .5f) / 16f - OlympusDarkSea.WaterY;
            float clarity = MathHelper.SmoothStep(0f, 1f, depth / 108f);
            // Keep Terraria's moving liquid edges and local lighting over the ocean's depth colors.
            float seaOpacity = MathHelper.Lerp(background ? .19f : .40f, background ? 0f : .22f, clarity);
            opacity *= MathHelper.Lerp(1f, seaOpacity, OlympusDarkSea.WaterBlend(Main.LocalPlayer.Center.X));
        }

        orig(main, background, waterStyle, opacity, drawSinglePassLiquids);
    }

    private delegate bool PrepareLiquidCell(ref LiquidRenderer.LiquidCache cache, Tile tile, int x, int y);

    private void FillWaterBehindRuins(ILContext il)
    {
        var cursor = new ILCursor(il);
        int cache = -1, tile = -1, x = -1, y = -1;
        ILLabel skipEdge = null;
        if (!cursor.TryGotoNext(
                i => i.MatchLdloc(out _), i => i.MatchBrfalse(out skipEdge),
                i => i.MatchLdloc(out cache), i => i.MatchLdloc(out tile),
                i => i.MatchLdloc(out x), i => i.MatchLdloc(out y),
                i => i.MatchCall(typeof(LiquidEdgeRenderer), "CollectEdgeData")))
        {
            Mod.Logger.Warn("Could not locate the liquid cache initializer for moving ruins.");
            return;
        }

        cursor.MoveAfterLabels();
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[cache]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[tile]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[x]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[y]);
        cursor.EmitDelegate<PrepareLiquidCell>(PrepareWaterBehindRuin);
        cursor.Emit(OpCodes.Brtrue, skipEdge);
    }

    private static bool PrepareWaterBehindRuin(ref LiquidRenderer.LiquidCache cache, Tile tile, int x, int y)
    {
        if (OlympusDarkSeaRuinMotion.Active.Count == 0 || y < OlympusDarkSea.WaterY ||
            (!cache.IsSolid && !cache.IsHalfBrick && !cache.HasWall) || !OlympusDarkSea.At(x * 16f) ||
            (cache.HasLiquid && cache.Type != LiquidID.Water))
            return false;

        if (cache.HasWall && OlympusDarkSeaRuinDrawing.IsMovingLayer(x, y, wall: true, inWater: true))
            cache.HasWall = false;

        if ((!cache.IsSolid && !cache.IsHalfBrick) || !IsFloatingBlock(x, y, tile))
            return false;

        // The moving building is composited later. Fill its original footprint in the render cache.
        cache.IsSolid = cache.IsHalfBrick = false;
        cache.Type = (byte)LiquidID.Water;
        cache.HasLiquid = true;
        cache.LiquidLevel = 1f;
        return true;
    }

    private static void DrawLiquidBehindStationaryTile(On_TileDrawing.orig_DrawTile_LiquidBehindTile orig,
        TileDrawing drawing, bool solidLayer, bool inFrontOfPlayers, int waterStyleOverride,
        Vector2 screenPosition, Vector2 screenOffset, int x, int y, Tile tile)
    {
        if (!IsFloatingBlock(x, y, tile))
            orig(drawing, solidLayer, inFrontOfPlayers, waterStyleOverride, screenPosition, screenOffset, x, y, tile);
    }

    private delegate void FadeLiquidVertices(ref VertexColors vertices, int x, int y);

    private void FadeSurfaceLiquid(ILContext il)
    {
        var cursor = new ILCursor(il);
        int x = -1, y = -1, colors = -1;
        if (!cursor.TryGotoNext(MoveType.After, i => i.MatchLdloc(out x), i => i.MatchLdloc(out y),
            i => i.MatchLdloca(out colors), i => i.MatchLdcR4(1f),
            i => i.MatchCall<Lighting>(nameof(Lighting.GetCornerColors))))
        {
            Mod.Logger.Warn("Could not locate the Olympus sea surface liquid vertices.");
            return;
        }

        cursor.Emit(OpCodes.Ldloca, il.Body.Variables[colors]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[x]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[y]);
        cursor.EmitDelegate<FadeLiquidVertices>(FadeSurfaceVertices);
    }

    private static void FadeSurfaceVertices(ref VertexColors vertices, int x, int y)
    {
        if (!FadeSurfaceTile(x, y))
            return;

        float depth = (y - OlympusDarkSea.WaterY) * 16f;
        float worldX = x * 16f + 8f;
        float blend = OlympusDarkSea.WaterBlend(worldX);
        // Raised waves own the visible edge, including where the coastal water colors are still fading in.
        float wave = MathHelper.SmoothStep(0f, 1f, Math.Min(blend * 8f, OlympusDarkSeaWeather.StormAt(worldX) * 8f));
        blend = MathHelper.Lerp(blend, 1f, wave);
        float top = MathHelper.Lerp(1f, SurfaceTextureOpacity(depth), blend);
        float bottom = MathHelper.Lerp(1f, SurfaceTextureOpacity(depth + 16f), blend);
        vertices.TopLeftColor *= top;
        vertices.TopRightColor *= top;
        vertices.BottomLeftColor *= bottom;
        vertices.BottomRightColor *= bottom;
    }

    private static bool FadeSurfaceTile(int x, int y)
    {
        float worldX = x * 16f + 8f;
        int surface = OlympusDarkSea.WaterY;
        if (!OlympusDarkSea.At(worldX) || y < surface - 1 || y >= surface + LiquidFadeDepth / 16 ||
            !WorldGen.InWorld(x, y))
            return false;

        // Moving ruins can displace water into the row above the ocean and leave a partial surface cell.
        // Use the water below those cells to distinguish the open ocean from isolated pools.
        for (int row = surface - 1; row <= surface; row++)
        {
            Tile tile = Main.tile[x, row];
            if (tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water ||
                WorldGen.SolidTile(x, row) && !IsFloatingBlock(x, row, tile))
                return false;
        }
        return OpenWater(worldX, Math.Max(y, surface + 1) * 16f, ignoreFloatingBuildings: true, waterTileY: surface + 1);
    }

    private static float SurfaceTextureOpacity(float depth) =>
        MathHelper.SmoothStep(0f, 1f, (depth - 16f) / (LiquidFadeDepth - 16f));

    internal static bool OpenWater(float worldX, float contactY, bool ignoreFloatingBuildings = false, int? waterTileY = null)
    {
        int tileX = (int)MathF.Floor(worldX / 16f);
        int tileY = waterTileY ?? OlympusDarkSea.WaterY;
        if (!WorldGen.InWorld(tileX, tileY)) return false;
        if (WorldGen.SolidTile(tileX, tileY - 1) &&
            !(ignoreFloatingBuildings && IsFloatingBlock(tileX, tileY - 1, Main.tile[tileX, tileY - 1])))
            return false;

        int bottom = (int)(contactY / 16f);
        for (int y = tileY; y <= bottom; y++)
        {
            Tile tile = Main.tile[tileX, y];
            if (tile.LiquidAmount < 192 || tile.LiquidType != LiquidID.Water ||
                (tile.HasTile && Main.tileSolid[tile.TileType]))
            {
                if (!ignoreFloatingBuildings || !IsFloatingBlock(tileX, y, tile))
                    return false;
            }
        }
        return true;
    }

    // Floating blocks still occupy their authored cells. The building pass draws them at the wave pose.
    private static bool IsFloatingBlock(int x, int y, Tile tile) => tile.HasTile &&
        OlympusDarkSeaRuinDrawing.IsMovingLayer(x, y, wall: false, inWater: true);

    private void AddWaterLight(On_TileLightScanner.orig_GetTileLight orig, TileLightScanner scanner,
        int x, int y, out Vector3 light)
    {
        orig(scanner, x, y, out light);

        bool nemo = OlympusNemoPoint.Active;
        int depth = y - (nemo ? OlympusNemoPoint.WaterTileY : OlympusDarkSea.WaterY);
        if (depth < 0 || (depth >= SunlightDepth && (_visibility <= 0f || nemo)) ||
            (!nemo && !OlympusDarkSea.At(x * 16f)))
            return;

        Tile tile = Main.tile[x, y];
        if (tile.LiquidAmount == 0 || tile.LiquidType != LiquidID.Water)
            return;

        float blend = nemo ? 1f : OlympusDarkSea.WaterBlend(x * 16f);
        if (depth < SunlightDepth)
        {
            Vector3 ambient = Main.tileColor.ToVector3() * WaterLightTint * Transmission(depth) * blend;
            light = Vector3.Max(light, ambient);
        }

        if (nemo || _visibility <= 0f)
            return;

        // Give nearby surfaces a readable edge while the unlit water and background stay dark.
        float dx = (x * 16f + 8f - _visibilityCenter.X) / (31f * 16f);
        float dy = (y * 16f + 8f - _visibilityCenter.Y) / (26f * 16f);
        float distance = dx * dx + dy * dy;
        if (distance < 1f)
        {
            float fill = (1f - MathHelper.SmoothStep(0f, 1f, distance)) * _visibility * blend;
            var color = new Vector3(.34f, .43f, .51f);
            light = Vector3.Max(light, color * fill);
        }
    }

    private static float Transmission(float depth)
    {
        float extinction = 1f - MathHelper.SmoothStep(0f, 1f, depth / SunlightDepth);
        return MathF.Exp(-depth / 53f) * extinction;
    }
}
