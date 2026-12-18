using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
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
    private static readonly Color Abyss = new(3, 8, 16);
    private static readonly Color NightAbyss = new(1, 2, 6);
    private static readonly Vector3 WaterLightTint = new(.60f, .81f, .96f);
    private Texture2D _clearWater;
    private Texture2D _stormWater;
    private Texture2D _beams;
    private const string Art = "Luxcinder/Content/World/OlympusRange/Depths/";
    private Asset<Texture2D> _veil;
    private Asset<Texture2D> _scarps;
    private Asset<Texture2D> _shadow;

    public override void Load()
    {
        _veil = ModContent.Request<Texture2D>(Art + "Veil");
        _scarps = ModContent.Request<Texture2D>(Art + "Scarps");
        _shadow = ModContent.Request<Texture2D>(Art + "Sounding");
        On_Main.DrawBackground += DrawCaveBackground;
        On_Main.DrawUnderworldBackground += DrawUnderworldBackground;
        On_Main.DrawBackgroundBlackFill += DrawWaterBackground;
        On_Main.DrawLiquid += DrawLiquid;
        IL_LiquidRenderer.DrawNormalLiquids += FadeSurfaceLiquid;
        On_TileLightScanner.ApplyHellLight += ApplyHellLight;
        On_TileLightScanner.GetTileLight += AddWaterLight;
    }

    public override void Unload()
    {
        On_Main.DrawBackground -= DrawCaveBackground;
        On_Main.DrawUnderworldBackground -= DrawUnderworldBackground;
        On_Main.DrawBackgroundBlackFill -= DrawWaterBackground;
        On_Main.DrawLiquid -= DrawLiquid;
        IL_LiquidRenderer.DrawNormalLiquids -= FadeSurfaceLiquid;
        On_TileLightScanner.ApplyHellLight -= ApplyHellLight;
        On_TileLightScanner.GetTileLight -= AddWaterLight;

        if (_clearWater is { } clearWater) Main.QueueMainThreadAction(clearWater.Dispose);
        if (_stormWater is { } stormWater) Main.QueueMainThreadAction(stormWater.Dispose);
        if (_beams is { } beams) Main.QueueMainThreadAction(beams.Dispose);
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
        OlympusDarkSeaRuinMotion.Near(new Point(x, y), 0, 0) is { InWater: true } motion &&
        motion.Body.OwnsBlock(x, y, tile);

    private static void AddWaterLight(On_TileLightScanner.orig_GetTileLight orig, TileLightScanner scanner,
        int x, int y, out Vector3 light)
    {
        orig(scanner, x, y, out light);

        bool nemo = OlympusNemoPoint.Active;
        int depth = y - (nemo ? OlympusNemoPoint.WaterTileY : OlympusDarkSea.WaterY);
        if (depth is < 0 or >= SunlightDepth || (!nemo && !OlympusDarkSea.At(x * 16f)))
            return;

        Tile tile = Main.tile[x, y];
        if (tile.LiquidAmount == 0 || tile.LiquidType != LiquidID.Water)
            return;

        float blend = nemo ? 1f : OlympusDarkSea.WaterBlend(x * 16f);
        Vector3 ambient = Main.tileColor.ToVector3() * WaterLightTint * Transmission(depth) * blend;
        light = Vector3.Max(light, ambient);
    }

    private static float Transmission(float depth)
    {
        float extinction = 1f - MathHelper.SmoothStep(0f, 1f, depth / SunlightDepth);
        return MathF.Exp(-depth / 53f) * extinction;
    }
}
