using System.Reflection;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.World.WholeBuildings;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaRuinDrawing : ModSystem, INeedRenderTargetContent
{
    private const float DistantScale = .82f;
    private const float DistantMist = .38f;
    private const int AppearanceTransitionTicks = 30;
    private const int SurfaceSamples = 256;
    private const int CapturePadding = 48;
    private static readonly Color DayMist = new(121, 151, 169);
    private static readonly Color NightMist = new(37, 52, 71);
    [ThreadStatic]
    private static Color _minimumRuinLight;

    private delegate void NativeTileDraw(TileDrawing self, TileDrawInfo info, bool solidLayer, int waterStyleOverride,
        Vector2 screenPosition, Vector2 screenOffset, int tileX, int tileY);

    private readonly TileDrawInfo _drawInfo = new();
    private readonly HitTile _worldCracks = new();
    private readonly HitTile.HitTileObject _emptyCrack = new();
    private readonly Color[] _surfaceSamples = new Color[SurfaceSamples];
    private readonly Dictionary<OlympusDarkSeaRuinMotion.Motion, RenderTarget2D> _captures = new();
    private readonly List<RenderTarget2D> _captureTargets = new();
    private readonly Point[] _lighthouseTreePoints = new Point[128];
    private Texture2D _surfaceProfile;
    private NativeTileDraw _drawTile;
    private Action<TileDrawing> _drawTrees;
    private FieldInfo _specialTileCounts;
    private FieldInfo _specialTilePositions;
    private int _distantAppearanceTicks;

    private float DistantAppearance =>
        MathHelper.SmoothStep(0f, 1f, _distantAppearanceTicks / (float)AppearanceTransitionTicks);

    public override void Load()
    {
        _drawTile = typeof(TileDrawing).GetMethod("DrawSingleTile", BindingFlags.Instance | BindingFlags.NonPublic)
            .CreateDelegate<NativeTileDraw>();
        _drawTrees = typeof(TileDrawing).GetMethod("DrawTrees", BindingFlags.Instance | BindingFlags.NonPublic)
            .CreateDelegate<Action<TileDrawing>>();
        _specialTileCounts = typeof(TileDrawing).GetField("_specialsCount", BindingFlags.Instance | BindingFlags.NonPublic);
        _specialTilePositions = typeof(TileDrawing).GetField("_specialPositions", BindingFlags.Instance | BindingFlags.NonPublic);
        On_Main.DrawPlayers_BehindNPCs += DrawBeforeEarlyPlayers;
        On_Main.DrawTileCracks += DrawWorldCracks;
        On_Lighting.GetColor_int_int += LightRuinTile;
        IL_Main.DrawBlack += SkipMovingBuildingOcclusion;
        Main.QueueMainThreadAction(() => Main.ContentThatNeedsRenderTargets.Add(this));
    }

    public override void Unload()
    {
        On_Main.DrawPlayers_BehindNPCs -= DrawBeforeEarlyPlayers;
        On_Main.DrawTileCracks -= DrawWorldCracks;
        On_Lighting.GetColor_int_int -= LightRuinTile;
        IL_Main.DrawBlack -= SkipMovingBuildingOcclusion;
        Main.QueueMainThreadAction(() =>
        {
            Main.ContentThatNeedsRenderTargets.Remove(this);
            Reset();
        });
    }

    public override void OnWorldUnload()
    {
        _distantAppearanceTicks = 0;
        Main.QueueMainThreadAction(Reset);
    }

    public override void PostUpdateEverything()
    {
        bool atHelm = Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().AtHelm;
        _distantAppearanceTicks = Math.Clamp(_distantAppearanceTicks + (atHelm ? 1 : -1),
            0, AppearanceTransitionTicks);
    }

    public bool IsReady => _captures.Count > 0;

    public void Reset()
    {
        foreach (RenderTarget2D target in _captureTargets)
            target.Dispose();
        _captureTargets.Clear();
        _captures.Clear();
        _surfaceProfile?.Dispose();
        _surfaceProfile = null;
    }

    public void PrepareRenderTarget(GraphicsDevice device, SpriteBatch spriteBatch)
    {
        _captures.Clear();
        if (Main.gameMenu || Main.mapFullscreen || LuxShader.OlympusFloatingBuildingMist == null ||
            OlympusDarkSeaRuinMotion.Active.Count == 0)
            return;
        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D { RenderTargetUsage: not RenderTargetUsage.PreserveContents })
                return;

        // Terraria prepares these targets before opening the scene's capture.
        using var state = new VfxDeviceState(device, targets: true);
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float scale = MathHelper.Lerp(1f, DistantScale, DistantAppearance);
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
        {
            Rectangle bounds = motion.Body.Bounds;
            if (!motion.InWater || !InDrawRange(bounds, BuildingTransform(motion.Pose, scale) * view))
                continue;

            int index = _captures.Count;
            int width = bounds.Width * 16 + 2 * CapturePadding;
            int height = bounds.Height * 16 + 2 * CapturePadding;
            RenderTarget2D target = index < _captureTargets.Count ? _captureTargets[index] : null;
            if (target == null || target.IsDisposed || target.Width < width || target.Height < height)
            {
                width = Math.Max(width, target?.Width ?? 0);
                height = Math.Max(height, target?.Height ?? 0);
                target?.Dispose();
                target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None);
                if (index == _captureTargets.Count)
                    _captureTargets.Add(target);
                else
                    _captureTargets[index] = target;
            }

            device.SetRenderTarget(target);
            device.Clear(Color.Transparent);
            Vector2 origin = CaptureOrigin(bounds);
            DrawBuilding(motion.Body, Matrix.CreateTranslation(-origin.X, -origin.Y, 0f), null);
            _captures.Add(motion, target);
        }
    }

    private void DrawBeforeEarlyPlayers(On_Main.orig_DrawPlayers_BehindNPCs orig, Main game)
    {
        DrawMovingBuildings(afterEarlyPlayers: false);
        orig(game);
    }

    public override void PostDrawTiles() => DrawMovingBuildings(afterEarlyPlayers: true);

    private void DrawMovingBuildings(bool afterEarlyPlayers)
    {
        if (Main.gameMenu || Main.mapFullscreen || OlympusDarkSeaRuinMotion.Active.Count == 0)
            return;

        // On foot, keep the moving buildings behind both Terraria player passes.
        if (Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().AtHelm != afterEarlyPlayers)
            return;

        float appearance = DistantAppearance;
        float scale = MathHelper.Lerp(1f, DistantScale, appearance);
        float mist = DistantMist * appearance;
        Effect material = LuxShader.OlympusFloatingBuildingMist;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        GraphicsDevice device = Main.instance.GraphicsDevice;
        Texture previousBase = device.Textures[0];
        Texture previousTexture = device.Textures[1];
        Texture previousFlow = device.Textures[2];
        Texture previousCapture = device.Textures[3];
        SamplerState previousBaseSampler = device.SamplerStates[0];
        SamplerState previousSampler = device.SamplerStates[1];
        SamplerState previousFlowSampler = device.SamplerStates[2];
        SamplerState previousCaptureSampler = device.SamplerStates[3];
        bool materialReady = false;
        try
        {
            foreach (var motion in OlympusDarkSeaRuinMotion.Active)
            {
                Matrix building = BuildingTransform(motion.Pose, scale);
                Matrix transform = building * view;
                if (!InDrawRange(motion.Body.Bounds, transform))
                    continue;

                Effect effect = mist > 0f || motion.InWater ? material : null;
                if (effect != null)
                {
                    if (!materialReady)
                    {
                        PrepareSurface(effect, device, view);
                        materialReady = true;
                    }
                    effect.Parameters["uBuildingTransform"].SetValue(building);
                    effect.Parameters["uBuildingAppearance"].SetValue(new Vector2(mist, motion.InWater ? 1f : 0f));
                    if (motion.InWater && _captures.TryGetValue(motion, out RenderTarget2D capture) && !capture.IsDisposed)
                    {
                        CompositeBuilding(effect, capture, motion.Body.Bounds, building, transform);
                        continue;
                    }

                    effect.CurrentTechnique = effect.Techniques["Mist"];
                }

                DrawBuilding(motion.Body, transform, effect);
            }
        }
        finally
        {
            device.Textures[0] = previousBase;
            device.SamplerStates[0] = previousBaseSampler;
            device.Textures[1] = previousTexture;
            device.SamplerStates[1] = previousSampler;
            device.Textures[2] = previousFlow;
            device.SamplerStates[2] = previousFlowSampler;
            device.Textures[3] = previousCapture;
            device.SamplerStates[3] = previousCaptureSampler;
        }
    }

    private static Matrix BuildingTransform(BuildingPose pose, float scale)
    {
        Vector2 center = pose.ToWorld(pose.Pivot) - Main.screenPosition;
        return Matrix.CreateTranslation(-pose.Pivot.X, -pose.Pivot.Y, 0f) *
            Matrix.CreateScale(scale, scale, 1f) * Matrix.CreateRotationZ(pose.Angle) *
            Matrix.CreateTranslation(center.X, center.Y, 0f);
    }

    private static Vector2 CaptureOrigin(Rectangle bounds) =>
        bounds.Location.ToVector2() * 16f - new Vector2(CapturePadding);

    private static bool InDrawRange(Rectangle bounds, Matrix transform) =>
        OlympusDarkSeaRuinView.InDrawRange(bounds, transform, new Vector2(Main.screenWidth, Main.screenHeight));

    private void PrepareSurface(Effect effect, GraphicsDevice device, Matrix view)
    {
        Matrix inverse = Matrix.Invert(view);
        float first = Vector2.Transform(Vector2.Zero, inverse).X;
        float last = Vector2.Transform(new Vector2(device.Viewport.Width, 0f), inverse).X;
        float step = Math.Abs(last - first) / (SurfaceSamples - 3);
        float start = Math.Min(first, last) - step;
        float cameraX = Main.screenPosition.X;
        Vector3 phases = OlympusStormSea.Phases;
        for (int i = 0; i < _surfaceSamples.Length; i++)
        {
            float lift = OlympusStormSea.LiftAt(cameraX + start + i * step, phases);
            _surfaceSamples[i] = new Color(lift / OlympusStormSea.MaxLift, 0f, 0f);
        }
        for (int i = 1; i < _surfaceSamples.Length - 1; i++)
        {
            float slope = (_surfaceSamples[i + 1].R - _surfaceSamples[i - 1].R) *
                (OlympusStormSea.MaxLift / 255f / (2f * step));
            _surfaceSamples[i].G = (byte)Math.Clamp(128 + (int)(slope * 127f), 0, 255);
        }
        _surfaceSamples[0].G = _surfaceSamples[1].G;
        _surfaceSamples[^1].G = _surfaceSamples[^2].G;

        _surfaceProfile ??= new Texture2D(device, SurfaceSamples, 1, false, SurfaceFormat.Color);
        _surfaceProfile.SetData(_surfaceSamples);
        float night = OlympusDarkSea.NightAmount();
        OlympusWaterMaterial.SetSurface(effect, device, view, _surfaceProfile,
            new Vector4(OlympusDarkSeaWaterDepth.SurfaceWorldY - Main.screenPosition.Y,
                start - step * .5f, 1f / (step * SurfaceSamples), OlympusStormSea.MaxLift),
            new Vector3(cameraX, phases.Y, phases.Z), night);
        effect.Parameters["uMistColor"].SetValue(Color.Lerp(DayMist, NightMist, night).ToVector3());
    }

    private static void CompositeBuilding(Effect effect, Texture2D capture, Rectangle bounds, Matrix building, Matrix transform)
    {
        Vector2 origin = CaptureOrigin(bounds);
        Rectangle source = new(0, 0, bounds.Width * 16 + 2 * CapturePadding, bounds.Height * 16 + 2 * CapturePadding);
        OlympusWaterMaterial.SetUnderwater(effect, capture, new Vector2(building.M11, building.M12));

        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, transform);
        try
        {
            batch.Draw(capture, origin, source,
                Color.White, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
        }
        finally { batch.End(); }
    }

    private void DrawBuilding(WholeBuilding body, Matrix transform, Effect material)
    {
        // Vanilla omits fully unlit tiles. Preserve their coverage in the moving building's capture.
        Color previous = _minimumRuinLight;
        _minimumRuinLight = new Color(Vector3.Max(Main.tileColor.ToVector3() * .26f, new Vector3(.045f, .05f, .065f)));
        try { DrawBuildingLayers(body, transform, material); }
        finally { _minimumRuinLight = previous; }
    }

    private static Color LightRuinTile(On_Lighting.orig_GetColor_int_int orig, int x, int y)
    {
        Color light = orig(x, y);
        Color floor = _minimumRuinLight;
        return floor == default ? light : new Color(Math.Max(light.R, floor.R), Math.Max(light.G, floor.G),
            Math.Max(light.B, floor.B), light.A);
    }

    private void DrawBuildingLayers(WholeBuilding body, Matrix transform, Effect material)
    {
        if (!body.IsLighthouse)
        {
            DrawBuildingTiles(body, transform, material);
            return;
        }

        // DrawSingleTile queues native tree crowns and branches for a separate pass.
        // Keep those points out of the stationary world's tree queue.
        TileDrawing renderer = Main.instance.TilesRenderer;
        int index = (int)TileDrawing.TileCounterType.Tree;
        int[] counts = (int[])_specialTileCounts.GetValue(renderer);
        Point[][] positions = (Point[][])_specialTilePositions.GetValue(renderer);
        int savedCount = counts[index];
        Point[] savedPositions = positions[index];
        counts[index] = 0;
        positions[index] = _lighthouseTreePoints;
        try
        {
            DrawBuildingTiles(body, transform, material);
            if (counts[index] != 0)
                DrawLighthouseTrees(renderer, transform, material);
        }
        finally
        {
            counts[index] = savedCount;
            positions[index] = savedPositions;
        }
    }

    private void DrawLighthouseTrees(TileDrawing renderer, Matrix transform, Effect material)
    {
        // Native foliage vertices are camera-relative. Building tiles use absolute coordinates.
        Vector2 camera = Main.Camera.UnscaledPosition;
        Matrix offset = Matrix.CreateTranslation((int)camera.X, (int)camera.Y, 0f);
        EffectParameter buildingTransform = material?.Parameters["uBuildingTransform"];
        Matrix savedTransform = buildingTransform?.GetValueMatrix() ?? Matrix.Identity;
        buildingTransform?.SetValue(offset * savedTransform);

        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, material, offset * transform);
        try { _drawTrees(renderer); }
        finally
        {
            batch.End();
            buildingTransform?.SetValue(savedTransform);
        }
    }

    private void DrawBuildingTiles(WholeBuilding body, Matrix transform, Effect material)
    {
        SpriteBatch batch = Main.spriteBatch;
        Rectangle area = body.Bounds;
        bool showInvisible = Main.ShouldShowInvisibleWalls();
        Begin();
        try
        {
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                Tile tile = Main.tile[x, y];
                if (body.OwnsWall(x, y, tile) && (showInvisible || !tile.IsWallInvisible))
                    DrawWall(batch, tile, x, y);
            }
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitTile, 2);
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitReplace, 2);
        }
        finally { batch.End(); }

        Begin();
        Main.tileBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);
        try
        {
            TileDrawing renderer = Main.instance.TilesRenderer;
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                Tile tile = Main.tile[x, y];
                if (!body.OwnsBlock(x, y, tile) || (tile.IsTileInvisible && !showInvisible))
                    continue;

                ushort type = tile.TileType;
                if (!TextureAssets.Tile[type].IsLoaded)
                    Main.instance.LoadTiles(type);
                bool solidLayer = TileID.Sets.DrawTileInSolidLayer[type] ?? Main.tileSolid[type];
                _drawTile(renderer, _drawInfo, solidLayer, -1, Vector2.Zero, Vector2.Zero, x, y);
            }

            ModContent.GetInstance<OlympusDarkSeaBuildingFeatures>().Draw(batch, body);
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitTile, 1);
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitReplace, 1);
        }
        finally
        {
            // TileBatch submits its own draws, so apply the building material before it flushes.
            material?.CurrentTechnique.Passes[0].Apply();
            Main.tileBatch.End();
            batch.End();
        }

        void Begin() => batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, material, transform);
    }

    private static void DrawWall(SpriteBatch batch, Tile tile, int x, int y)
    {
        // Match vanilla wall visibility so unlit walls leave the capture transparent.
        Color tint = tile.IsWallFullbright ? Color.White : Lighting.GetColor(x, y);
        if (tint.R == 0 && tint.G == 0 && tint.B == 0 && y < Main.UnderworldLayer)
            return;

        ushort wall = tile.WallType;
        Main.instance.LoadWall(wall);
        Texture2D texture = Main.instance.TilePaintSystem.TryGetWallAndRequestIfNotReady(wall, tile.WallColor) ??
            TextureAssets.Wall[wall].Value;
        Rectangle frame = new(tile.WallFrameX, tile.WallFrameY + Main.wallFrame[wall] * 180, 32, 32);
        batch.Draw(texture, new Vector2(x * 16f - 8f, y * 16f - 8f), frame, tint, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
    }

    private void SkipMovingBuildingOcclusion(ILContext il)
    {
        var cursor = new ILCursor(il);
        int x = -1, y = -1, wall = -1, block = -1;
        ILLabel endRun = null;
        if (!cursor.TryGotoNext(
                i => i.MatchLdloc(out x), i => i.MatchLdloc(out y),
                i => i.MatchCall<Lighting>(nameof(Lighting.Brightness))) ||
            !cursor.TryGotoNext(i => i.MatchLdsfld(typeof(WallID.Sets), nameof(WallID.Sets.Transparent))) ||
            !cursor.TryGotoNext(
                i => i.MatchStloc(out wall), i => i.MatchBrfalse(out _),
                i => i.MatchLdloc(wall), i => i.MatchBrtrue(out _),
                i => i.MatchLdloc(out block), i => i.MatchBrfalse(out endRun),
                i => i.MatchLdsfld<Main>(nameof(Main.drawToScreen))))
        {
            Mod.Logger.Warn("Could not locate the moving building filter in DrawBlack.");
            return;
        }

        // Check ownership before the wall branch can jump directly into the native run.
        cursor.Index += 2;
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[x]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[y]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[block]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[wall]);
        cursor.EmitDelegate<Func<int, int, bool, bool, bool>>(HasStationaryOccluder);
        cursor.Emit(OpCodes.Brfalse, endRun);
    }

    private static bool HasStationaryOccluder(int x, int y, bool block, bool wall)
    {
        if (OlympusDarkSeaRuinMotion.Active.Count == 0)
            return true;

        bool movingBlock = IsMovingLayer(x, y, wall: false);
        if (block && !movingBlock)
            return true;

        // DrawBlack can count the empty wall slot as opaque behind a solid block.
        return wall && (!movingBlock || Main.tile[x, y].WallType != WallID.None) &&
            !IsMovingLayer(x, y, wall: true);
    }

    internal static bool IsMovingLayer(int x, int y, bool wall, bool inWater = false)
    {
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
        {
            WholeBuilding building = motion.Body;
            if (inWater && !motion.InWater || !building.Bounds.Contains(x, y))
                continue;

            Tile tile = Main.tile[x, y];
            if (wall ? building.OwnsWall(x, y, tile) : building.OwnsBlock(x, y, tile))
                return true;
        }
        return false;
    }

    private void DrawWorldCracks(On_Main.orig_DrawTileCracks orig, Main game, int type, HitTile hits)
    {
        if (OlympusDarkSeaRuinMotion.Active.Count == 0)
        {
            orig(game, type, hits);
            return;
        }

        for (int i = 0; i < hits.data.Length; i++)
        {
            HitTile.HitTileObject hit = hits.data[i];
            _worldCracks.data[i] = hit.type == type && IsMovingLayer(hit.X, hit.Y, wall: type == 2) ? _emptyCrack : hit;
        }
        orig(game, type, _worldCracks);
    }

    private static void DrawRuinCracks(SpriteBatch batch, WholeBuilding ruin, HitTile hits, int type)
    {
        foreach (HitTile.HitTileObject hit in hits.data)
        {
            if (hit.type != type || hit.damage < 20 || !OwnsHit(ruin, hit))
                continue;
            Rectangle frame = new(hit.crackStyle * 18, Math.Min(3, (hit.damage - 20) / 20) * 18, 16, 16);
            batch.Draw(TextureAssets.TileCrack.Value, new Vector2(hit.X * 16f, hit.Y * 16f), frame,
                Lighting.GetColor(hit.X, hit.Y), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
        }
    }

    private static bool OwnsHit(WholeBuilding ruin, HitTile.HitTileObject hit)
    {
        if (!ruin.Bounds.Contains(hit.X, hit.Y))
            return false;
        Tile tile = Main.tile[hit.X, hit.Y];
        return hit.type == 1 ? ruin.OwnsBlock(hit.X, hit.Y, tile) : ruin.OwnsWall(hit.X, hit.Y, tile);
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaRuinTileDraw : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) =>
        !OlympusDarkSeaRuinDrawing.IsMovingLayer(i, j, wall: false);
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaRuinWallDraw : GlobalWall
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) =>
        !OlympusDarkSeaRuinDrawing.IsMovingLayer(i, j, wall: true);
}
