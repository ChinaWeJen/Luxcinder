#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Luxcinder.Configs;
using Luxcinder.Assets.Register;

namespace Luxcinder.Functions.Features.Blueprints;

public sealed class StrangeConstructionAnimationSystem : ModSystem
{
    private sealed class Animation
    {
        public BlueprintDefinition Definition = null!;
        public Point TopLeft;
        public int RegionWidth;
        public int RegionHeight;
        public float Age;
        public float Duration;
        public bool Disintegrating;
        public bool Finishing;
        public bool Fading;
        public HashSet<Point> Tiles = new();
        public Dictionary<Point, (int FrameX, int FrameY)> Frames = new();
    }

    private static readonly List<Animation> Active = new();
    private static readonly HashSet<string> _warnedMissingParams = new();
    private static readonly Dictionary<Point, ulong> _scanCompletedTicks = new();
    private static Effect? _effect;

    private static bool _effectLoadErrorLogged;
    private static bool _postDrawLogged;
    private static bool _registerLogged;
    private static long _sampleCounter;
    private static int _skippedCount;

    private static void Db(string msg)
    {
        try { System.IO.File.AppendAllText(@"C:\Users\Owner\AppData\Local\Temp\opencode\sc-diagnose.log", $"[{DateTime.Now:HH:mm:ss.fff}] {msg}\n"); }
        catch { }
    }

    internal static bool IsAnimating(int x, int y)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Animation a = Active[i];
            if (!a.Fading && a.Tiles.Contains(new Point(x, y)))
                return true;
        }
        return false;
    }

    internal static bool TryGetScanCompletion(Point topLeft, out ulong completedTick)
        => _scanCompletedTicks.TryGetValue(topLeft, out completedTick);

    internal static void Register(BlueprintDefinition definition, Point topLeft)
    {
        if (Main.dedServ)
            return;

        Rectangle blueprintRect = new(topLeft.X, topLeft.Y, definition.WidthTiles, definition.HeightTiles);
        Active.RemoveAll(a => a.Definition == definition && blueprintRect.Contains(a.TopLeft.X, a.TopLeft.Y));
        foreach (Point key in _scanCompletedTicks.Keys)
            if (blueprintRect.Contains(key.X, key.Y))
                _scanCompletedTicks.Remove(key);

        var pending = new HashSet<Point>();
        int matched = 0;
        for (int y = 0; y < definition.HeightTiles; y++)
        for (int x = 0; x < definition.WidthTiles; x++)
        {
            Point p = new(topLeft.X + x, topLeft.Y + y);
            if (WorldGen.InWorld(p.X, p.Y, 1) && Main.tile[p.X, p.Y] is { HasTile: true } tile && tile.TileType == definition.TileType)
            { pending.Add(p); matched++; }
        }
        int regionCount = 0;
        while (pending.Count > 0)
        {
            Point seed = default;
            foreach (Point p in pending) { seed = p; break; }
            var region = new HashSet<Point> { seed };
            var queue = new Queue<Point>(); queue.Enqueue(seed); pending.Remove(seed);
            while (queue.Count > 0)
            {
                Point p = queue.Dequeue();
                foreach (Point n in new[] { new Point(p.X + 1, p.Y), new Point(p.X - 1, p.Y), new Point(p.X, p.Y + 1), new Point(p.X, p.Y - 1) })
                    if (pending.Remove(n)) { region.Add(n); queue.Enqueue(n); }
            }
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (Point p in region) { minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y); }
            float area = Math.Max(1, region.Count);

            var anim = new Animation
            {
                Definition = definition,
                TopLeft = new Point(minX, minY),
                RegionWidth = maxX - minX + 1,
                RegionHeight = maxY - minY + 1,
                Tiles = region,

                Duration = MathHelper.Clamp(0.7f + area * 0.01f, 0.7f, 1.8f),
            };
            foreach (Point p in region)
                if (Main.tile[p.X, p.Y] is { HasTile: true } t)
                    anim.Frames[p] = (t.TileFrameX, t.TileFrameY);
            Active.Add(anim);
            regionCount++;
        }
        if (!_registerLogged)
        {
            _registerLogged = true;
            Db($"Register id={definition.Id} topLeft=({topLeft.X},{topLeft.Y}) type={definition.TileType} matched={matched} regions={regionCount}");
        }
    }

    public override void PostUpdateWorld()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        float dt = 1f / 60f;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Animation a = Active[i];
            if (!a.Disintegrating && !a.Finishing && a.Age < a.Duration && HasMissingTile(a))
            {
                a.Disintegrating = true;
                a.Age = 0f;
                a.Duration = 0.35f;
            }
            a.Age += dt;
            if (!a.Disintegrating && !a.Finishing && a.Age >= a.Duration)
            { a.Finishing = true; a.Age = 0f; a.Duration = 0.14f; }
            if (!a.Disintegrating && a.Finishing && !a.Fading && a.Age >= a.Duration)
            {

                a.Fading = true;
                a.Age = 0f;
                a.Duration = 0.2f;
                _scanCompletedTicks[a.TopLeft] = Main.GameUpdateCount;
            }
            if (a.Age >= a.Duration && (a.Disintegrating || a.Fading))
                Active.RemoveAt(i);
        }
    }

    private static bool HasMissingTile(Animation a)
    {
        foreach (Point p in a.Tiles)
        {
            if (!WorldGen.InWorld(p.X, p.Y, 1)) return true;
            Tile tile = Main.tile[p.X, p.Y];
            if (tile is not { HasTile: true } || tile.TileType != a.Definition.TileType) return true;
        }
        return false;
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu || Active.Count == 0)
            return;

        if (_effect == null)
        {
            try { _effect = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/StrangeConstruction", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value; }
            catch (Exception ex)
            {
                if (!_effectLoadErrorLogged)
                {
                    _effectLoadErrorLogged = true;
                    Db($"Effect load FAILED: {ex}");
                }
                return;
            }
        }
        if (_effect == null || _effect.IsDisposed)
            return;
        Effect effect = _effect;
        if (!_postDrawLogged)
        {
            _postDrawLogged = true;
            Db($"PostDrawTiles activeCount={Active.Count} effectLoaded={true}");
        }
        Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend,
            Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullNone,
            effect, Main.GameViewMatrix.TransformationMatrix);

        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, Main.instance.GraphicsDevice.Viewport.Width,
            Main.instance.GraphicsDevice.Viewport.Height, 0f, 0f, 1f);
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        effect.Parameters["MatrixTransform"]?.SetValue(view * projection);

        try
        {
            foreach (Animation a in Active)
                DrawAnimation(a);
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    private static void DrawAnimation(Animation a)
    {
        if (!WorldGen.InWorld(a.TopLeft.X, a.TopLeft.Y, 1))
            return;

        float raw = MathHelper.Clamp(a.Age / a.Duration, 0f, 1f);
        float progress = raw * raw * (3f - 2f * raw);

        if (_sampleCounter % 45 == 0)
            Db($"  Draw active region ({a.RegionWidth}x{a.RegionHeight}) rows={a.Tiles.Count} Age={a.Age:0.000}/{a.Duration:0.000} raw={raw:0.000} dis={a.Disintegrating} fin={a.Finishing} fade={a.Fading} skip={_skippedCount}");
        _sampleCounter++;
        _skippedCount = 0;

        Effect effect = _effect!;
        SetParameter(effect, "uProgress", progress);
        SetParameter(effect, "uReveal", a.Fading ? 1f : (a.Finishing ? 1f + raw * 0.35f : progress));
        SetParameter(effect, "uGrid", a.Disintegrating || a.Fading ? 0f : 1f - (a.Finishing ? raw : 0f));
        SetParameter(effect, "uTime", Main.GlobalTimeWrappedHourly * 3f);
        SetParameter(effect, "uColor", a.Definition.ThemeColor.ToVector4());

        SetParameter(effect, "uFinish", a.Fading ? 0f : (a.Finishing ? raw : 0f));
        SetParameter(effect, "uFlash", a.Fading ? 0f : (a.Finishing ? Math.Max(0f, 1f - raw * 1.2f) : 0f));
        SetParameter(effect, "uFadeToReal", a.Fading ? raw : 0f);
        SetParameter(effect, "uMode", a.Disintegrating ? 1f : 0f);
        SetParameter(effect, "uQuality", LuxcinderClientConfig.Instance.ConstructionEffectsEnhanced ? 1f : 0f);
        SetParameter(effect, "uNoise", ProceduralNoises.CrtStaticNoise);

        Texture2D texture = TextureAssets.Tile[a.Definition.TileType].Value;
        float rw = Math.Max(1, a.RegionWidth);
        float rh = Math.Max(1, a.RegionHeight);
        foreach (Point p in a.Tiles)
        {
            int tx = p.X;
            int ty = p.Y;
            int fx, fy;

            if (WorldGen.InWorld(tx, ty, 1) && Main.tile[tx, ty] is { HasTile: true } liveTile && liveTile.TileType == a.Definition.TileType)
            {
                fx = liveTile.TileFrameX; fy = liveTile.TileFrameY;
            }
            else if (a.Disintegrating && a.Frames.TryGetValue(p, out (int FrameX, int FrameY) f))
            {
                fx = f.FrameX; fy = f.FrameY;
            }
            else
            {
                _skippedCount++;
                continue;
            }

            float rowStart = (ty - a.TopLeft.Y) / rh;
            float rowEnd = (ty - a.TopLeft.Y + 1f) / rh;
            float colStart = (tx - a.TopLeft.X) / rw;
            float colEnd = (tx - a.TopLeft.X + 1f) / rw;
            SetParameter(effect, "uTileRange", new Vector4(rowStart, rowEnd, colStart, colEnd));

            SetParameter(effect, "uTile",
                new Vector4(fx / (float)texture.Width, fy / (float)texture.Height,
                            16f / texture.Width, 16f / texture.Height));

            effect.CurrentTechnique.Passes[0].Apply();

            Rectangle source = new(fx, fy, 16, 16);
            Vector2 pos = new Vector2(tx * 16f, ty * 16f) - Main.screenPosition;
            Main.spriteBatch.Draw(texture, pos, source, Color.White);
        }
    }

    private static void SetParameter(Effect effect, string name, object value)
    {
        try
        {
            EffectParameter? p = effect.Parameters[name];
            if (p == null)
            {

                if (_warnedMissingParams.Add(name))
                    ModContent.GetInstance<Luxcinder>()?.Logger.Warn($"StrangeConstruction shader 参数未命中: {name}");
                return;
            }
            switch (value) { case float f: p.SetValue(f); break; case Vector2 v2: p.SetValue(v2); break; case Vector4 v4: p.SetValue(v4); break; case Texture2D tex: p.SetValue(tex); break; }
        }
        catch { }
    }

    public override void OnWorldUnload() { Active.Clear(); _scanCompletedTicks.Clear(); }
    public override void Unload() { Active.Clear(); _scanCompletedTicks.Clear(); _effect = null; }
}