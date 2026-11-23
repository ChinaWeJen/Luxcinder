using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Content.World.FangCrimson;

namespace FangTerrainProbe;

public sealed class FangTerrainProbe : Mod { }
public sealed class ZProbeSystem : ModSystem
{
    public override void PreWorldGen() { WorldGen.crimson = true; WorldGen.WorldGenParam_Evil = 1; }
    public override void PostWorldGen()
    {
        string folder = Path.Combine(Main.SavePath, "FangTerrainProbe");
        Directory.CreateDirectory(folder);
        Rectangle b = FangArenaSystem.ArenaBounds;
        object movement = FangArenaSystem.HasArena ? Movement() : null;
        File.WriteAllText(Path.Combine(folder, $"world-{Main.maxTilesX}-{Main.ActiveWorldFileData.Seed}.json"), JsonSerializer.Serialize(new {
            success = FangArenaSystem.HasArena, arena = b.ToString(),
            structure = FangArenaSystem.StructureBounds.ToString(),
            FangArenaSystem.Mirrored, FangArenaSystem.DepthOffset, FangArenaSystem.LateralOffset, FangArenaSystem.Seed,
            entry = FangArenaSystem.EntryAnchor.ToString(), boss = FangArenaSystem.BossAnchor.ToString(), movement,
            originEmpty = !Main.tile[0, 0].HasTile && Main.tile[0, 0].WallType == 0,
            snapshotRoundTrip = CheckSnapshot()
        }, new JsonSerializerOptions { WriteIndented = true }));
        if (!FangArenaSystem.HasArena)
        {
            var plan = new FangArenaLayout(1, 72);
            var diagnostic = FangArenaWorldGen.FindEntrances().Select(mouth => new {
                mouth = mouth.ToString(),
                conflicts = new[] { false, true }.Select(mirror => {
                    var site = new FangArenaPlacement(mouth, mirror);
                    List<string> objects = new();
                    for (int x = 0; x < FangArenaLayout.Width; x++)
                        for (int y = 0; y < FangArenaLayout.Height; y++)
                        {
                            if (plan[x, y] == FangArenaCell.Keep) continue;
                            Point p = site.World(new Point(x,y)); Tile t = Main.tile[p.X,p.Y];
                            if (t.HasTile && (t.TileType == TileID.ShadowOrbs || t.TileType == TileID.DemonAltar)) objects.Add($"{t.TileType} local {x},{y}");
                        }
                    return new { mirror, objects };
                }).ToArray()
            }).ToArray();
            File.WriteAllText(Path.Combine(folder, "rejections.json"), JsonSerializer.Serialize(diagnostic, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        Rectangle s = FangArenaSystem.StructureBounds;
        int[][] tiles = Enumerable.Range(s.Top, s.Height).Select(y => Enumerable.Range(s.Left, s.Width).Select(x => {
            Tile t = Main.tile[x,y]; return t.HasTile ? (int)t.TileType : -1;
        }).ToArray()).ToArray();
        File.WriteAllText(Path.Combine(folder, $"tiles-{Main.maxTilesX}.json"), JsonSerializer.Serialize(new { width = s.Width, height = s.Height, tiles }));
    }

    private static bool CheckSnapshot()
    {
        Tile tile = Main.tile[10, 10];
        FangArenaTileSnapshot before = new(tile), origin = new(Main.tile[0, 0]);
        try
        {
            tile.HasTile = true; tile.TileType = TileID.Stone; tile.WallType = WallID.Flesh;
            tile.TileColor = PaintID.DeepRedPaint; tile.WallColor = PaintID.BrownPaint;
            tile.TileFrameX = 123; tile.TileFrameY = 234; tile.Slope = SlopeType.SlopeDownLeft;
            tile.RedWire = tile.BlueWire = tile.HasActuator = true;
            tile.LiquidAmount = 107; tile.LiquidType = LiquidID.Honey;
            tile.IsTileInvisible = tile.IsWallFullbright = true;
            FangArenaTileSnapshot expected = new(tile);
            FangArenaTileSnapshot.ClearNativeData(tile);
            expected.Restore(tile);
            return expected.Equals(new FangArenaTileSnapshot(tile)) && origin.Equals(new FangArenaTileSnapshot(Main.tile[0, 0]));
        }
        finally { before.Restore(tile); }
    }

    private static object Movement()
    {
        var layout = new FangArenaLayout(FangArenaSystem.Seed, FangArenaSystem.DepthOffset, FangArenaSystem.LateralOffset);
        Rectangle b = FangArenaSystem.ArenaBounds;
        Point mouth = new(
            FangArenaSystem.Mirrored
                ? b.Right - 1 + layout.ChamberBounds.Left - FangArenaLayout.Mouth.X
                : b.Left - layout.ChamberBounds.Left + FangArenaLayout.Mouth.X,
            b.Top - layout.ChamberBounds.Top + FangArenaLayout.Mouth.Y);
        var site = new FangArenaPlacement(mouth, FangArenaSystem.Mirrored);
        int runwayY = b.Top + FangArenaLayout.RunwayY - FangArenaLayout.Arena.Top;
        Rectangle bounds = FangArenaSystem.StructureBounds;
        int outsidePlatforms = 0;
        for (int y = bounds.Top; y < b.Top; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
                if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Platforms)
                    outsidePlatforms++;

        bool darkPaint = true;
        var pads = new List<Rectangle>();
        foreach (Rectangle tread in layout.Platforms)
        {
            Rectangle world = site.World(tread);
            int start = -1;
            for (int x = world.Left; x <= world.Right; x++)
            {
                Tile tile = Main.tile[x, world.Y];
                bool platform = x < world.Right && tile.HasTile && tile.TileType == TileID.Platforms;
                if (x < world.Right) darkPaint &= platform && tile.TileColor == PaintID.DeepRedPaint;
                bool safe = platform &&
                    !Collision.SolidCollision(new Vector2(x * 16 - 2, world.Y * 16 - 42), 20, 42);
                if (safe && start < 0) start = x;
                if (!safe && start >= 0)
                {
                    if (x - start >= 2) pads.Add(new Rectangle(start, world.Y, x - start, 1));
                    start = -1;
                }
            }
        }
        int runwayTiles = pads.Where(p => p.Y == runwayY).Sum(p => p.Width);
        int startIndex = Enumerable.Range(0, pads.Count).Where(i => pads[i].Y == runwayY)
            .OrderByDescending(i => pads[i].Width).DefaultIfEmpty(-1).First();
        var reached = Reach(pads, startIndex);
        bool leftAscent = reached.Any(i => pads[i].Y <= b.Top + 25 && pads[i].Center.X < b.Center.X);
        bool rightAscent = reached.Any(i => pads[i].Y <= b.Top + 25 && pads[i].Center.X > b.Center.X);
        int waterTiles = 0, stairTiles = 0;
        bool waterIntact = true, stairsIntact = true;
        for (int y = layout.ChangedBounds.Top; y < layout.ChangedBounds.Bottom; y++)
            for (int x = layout.ChangedBounds.Left; x < layout.ChangedBounds.Right; x++)
            {
                FangArenaCell cell = layout[x, y];
                if (cell is not (FangArenaCell.Water or FangArenaCell.StairPlatform)) continue;
                Point p = site.World(new Point(x, y));
                Tile tile = Main.tile[p.X, p.Y];
                if (cell == FangArenaCell.Water)
                {
                    waterTiles++;
                    waterIntact &= !tile.HasTile && tile.LiquidType == LiquidID.Water && tile.LiquidAmount == byte.MaxValue;
                }
                else
                {
                    stairTiles++;
                    stairsIntact &= tile.HasTile && tile.TileType == TileID.Platforms && tile.TileColor == PaintID.DeepRedPaint;
                }
            }
        Vector2 boss = FangArenaSystem.BossAnchor.ToVector2() * 16f + new Vector2(8f);
        bool bossClear = !Collision.SolidCollision(boss - new Vector2(320f, 384f), 640, 768);
        Rectangle web = site.World(layout.CanopyWebBounds);
        bool webClear = true;
        for (int y = web.Top; y < web.Bottom; y++)
            for (int x = web.Left; x < web.Right; x++)
                webClear &= !Main.tile[x, y].HasTile && Main.tile[x, y].WallType == WallID.CrimstoneUnsafe;
        return new { complete = outsidePlatforms == 0 && darkPaint && runwayTiles is >= 109 and <= 111 &&
            leftAscent && rightAscent && waterIntact && waterTiles > 0 && stairsIntact && stairTiles > 0 && bossClear && webClear,
            outsidePlatforms, darkPaint, runwayTiles, leftAscent, rightAscent, waterTiles, waterIntact,
            stairTiles, stairsIntact, bossClear, webClear, reached = reached.Count };
    }

    private static HashSet<int> Reach(List<Rectangle> pads, int startIndex)
    {
        if (startIndex < 0) return new();
        HashSet<int> reached = new() { startIndex }; Queue<int> q = new(); q.Enqueue(startIndex);
        while (q.Count > 0)
        {
            int current = q.Dequeue();
            Rectangle a = pads[current];
            for (int i = 0; i < pads.Count; i++)
            {
                Rectangle target = pads[i]; int rise = a.Y - target.Y;
                if (reached.Contains(i) || rise < -16 || rise > 6 ||
                    Math.Max(a.Left, target.Left) - Math.Min(a.Right, target.Right) > 5) continue;
                if (Jump(a, target, rise >= 0) || rise < 0 && Jump(a, target, true))
                { reached.Add(i); q.Enqueue(i); }
            }
        }
        return reached;
    }

    private static bool Jump(Rectangle from, Rectangle target, bool jump)
    {
        int oldHeight = Player.jumpHeight; float oldSpeed = Player.jumpSpeed;
        try
        {
            Player.jumpHeight = 15; Player.jumpSpeed = 5.01f;
            float left = target.Left * 16 + 11, right = target.Right * 16 - 11;
            if (right < left) return false;
            float sx = Math.Clamp((left + right) * .5f, from.Left * 16 + 11, from.Right * 16 - 11);
            float tx = Math.Clamp(sx, left, right);
            Player p = new() { width = 20, height = 42, gravDir = 1, gravity = .4f, releaseJump = true,
                position = new Vector2(sx - 10, from.Y * 16 - 42 - 8) };
            for (int i = 0; i < 30; i++)
            {
                p.velocity = Collision.TileCollision(p.position, new Vector2(0, .8f), 20, 42);
                p.position += p.velocity;
                if (p.velocity.Y == 0) break;
            }
            p.velocity = Vector2.Zero;
            p.controlJump = jump;
            for (int tick = 0; tick < 100; tick++)
            {
                p.JumpMovement();
                p.velocity.X = Math.Clamp(tx - p.Center.X, -3f, 3f);
                p.velocity.Y = Math.Min(10f, p.velocity.Y + .4f);
                float vy = p.velocity.Y;
                p.velocity = Collision.TileCollision(p.position, p.velocity, 20, 42, !jump && p.Bottom.Y <= from.Y * 16 + 8);
                p.position += p.velocity;
                if (tick > 3 && vy >= 0 && p.velocity.Y == 0)
                    return Math.Abs(p.Bottom.Y - target.Y * 16) < 1 && p.Center.X >= left - 1 && p.Center.X <= right + 1;
                if (p.Bottom.Y > from.Y * 16 + 16 * 18) return false;
            }
            return false;
        }
        finally { Player.jumpHeight = oldHeight; Player.jumpSpeed = oldSpeed; }
    }
}
