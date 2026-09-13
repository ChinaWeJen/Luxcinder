#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;

namespace Luxcinder.Functions.Features.Blueprints;

/// <summary>客户端建造表现：蓝图放置后按连续区域从下往上显现。</summary>
public sealed class StrangeConstructionAnimationSystem : ModSystem
{
    private sealed class Animation
    {
        public BlueprintDefinition Definition = null!;
        public Point TopLeft;
        public float Age;
        public float Duration;
        public bool Cancelling;
        public bool Finishing;
        public HashSet<Point> Tiles = new();
    }

    private static readonly List<Animation> Active = new();
    private static Effect? _effect;

    internal static bool IsAnimating(int x, int y)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Animation a = Active[i];
            if (a.Tiles.Contains(new Point(x, y)))
                return true;
        }
        return false;
    }

    internal static void Register(BlueprintDefinition definition, Point topLeft)
    {
        if (Main.dedServ)
            return;

        // 同一区域的旧动画应被替换，避免重复绘制。
        Active.RemoveAll(a => a.TopLeft == topLeft);
        var pending = new HashSet<Point>();
        for (int y = 0; y < definition.HeightTiles; y++)
        for (int x = 0; x < definition.WidthTiles; x++)
        {
            Point p = new(topLeft.X + x, topLeft.Y + y);
            if (WorldGen.InWorld(p.X, p.Y, 1) && Main.tile[p.X, p.Y] is { HasTile: true } tile && tile.TileType == definition.TileType)
                pending.Add(p);
        }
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
            Active.Add(new Animation { Definition = definition, TopLeft = new Point(minX, minY), Tiles = region,
                Duration = MathHelper.Clamp(0.65f + area * 0.004f, 0.65f, 2.4f) });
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
            if (!a.Cancelling && !a.Finishing && a.Age < a.Duration && HasMissingTile(a))
            {
                a.Cancelling = true;
                a.Age = 0f;
                a.Duration = 0.35f;
            }
            a.Age += dt;
            if (!a.Cancelling && !a.Finishing && a.Age >= a.Duration)
            { a.Finishing = true; a.Age = 0f; a.Duration = 0.14f; }
            if (a.Age >= a.Duration && (a.Cancelling || a.Finishing))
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
            catch { return; }
        }
        if (_effect == null || _effect.IsDisposed)
            return;
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
            Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullNone,
            _effect, Main.GameViewMatrix.TransformationMatrix);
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
        if (a.Cancelling)
            progress = 1f - progress;
        if (a.Finishing) progress = 1f;

        Effect effect = _effect!;
        SetParameter(effect, "uProgress", progress);
        SetParameter(effect, "uTime", Main.GlobalTimeWrappedHourly * 3f);
        SetParameter(effect, "uBounds", new Vector4(a.TopLeft.X, a.TopLeft.Y, a.Definition.WidthTiles, a.Definition.HeightTiles));
        SetParameter(effect, "uColor", GetThemeColor(a.Definition.TileType).ToVector4());
        // 完成阶段由中心向左右扩散，raw 表示扩散半径进度。
        SetParameter(effect, "uFinish", a.Finishing ? raw : 0f);
        effect.CurrentTechnique.Passes[0].Apply();

        Texture2D texture = TextureAssets.Tile[a.Definition.TileType].Value;
        float h = Math.Max(1, a.Definition.HeightTiles);
        foreach (Point p in a.Tiles)
        {
            int tx = p.X;
            int ty = p.Y;
            if (!WorldGen.InWorld(tx, ty, 1)) continue;
            Tile tile = Main.tile[tx, ty];
            if (tile is not { HasTile: true } || tile.TileType != a.Definition.TileType) continue;

            SetParameter(effect, "uTileRange", new Vector2((ty - a.TopLeft.Y) / h, (ty - a.TopLeft.Y + 1f) / h));
            Rectangle source = new(tile.TileFrameX, tile.TileFrameY, 16, 16);
            Vector2 pos = new Vector2(tx * 16f, ty * 16f) - Main.screenPosition;
            if (!Main.drawToScreen) pos += new Vector2(Main.offScreenRange, Main.offScreenRange);
            Main.spriteBatch.Draw(texture, pos, source, Color.White);
        }
    }

    private static Color GetThemeColor(int tileType)
    {
        float hue = (tileType * 0.173f) % 1f;
        return Main.hslToRgb(hue, 0.55f, 0.68f);
    }

    private static void SetParameter(Effect effect, string name, object value)
    {
        try
        {
            EffectParameter? p = effect.Parameters[name];
            if (p == null) return;
            switch (value) { case float f: p.SetValue(f); break; case Vector2 v2: p.SetValue(v2); break; case Vector4 v4: p.SetValue(v4); break; }
        }
        catch { }
    }

    public override void OnWorldUnload() => Active.Clear();
    public override void Unload() { Active.Clear(); _effect = null; }
}
