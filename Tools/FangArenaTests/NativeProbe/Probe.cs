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
        Rectangle b = FangArenaSystem.ArenaBounds, s = FangArenaSystem.StructureBounds;
        List<Rectangle> pads = new();
        for (int y = s.Top; y < b.Bottom; y++)
        {
            int start = -1;
            for (int x = s.Left; x <= s.Right; x++)
            {
                bool safe = x < s.Right && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Platforms &&
                    !Collision.SolidCollision(new Vector2(x * 16 - 2, y * 16 - 42), 20, 42);
                if (safe && start < 0) start = x;
                if (!safe && start >= 0) { pads.Add(new Rectangle(start, y, x - start, 1)); start = -1; }
            }
        }
        int startIndex = pads.FindIndex(p => p.Y == b.Top + 208 && p.Width >= 100);
        if (startIndex < 0) return new { complete = false, reason = "Missing runway" };
        HashSet<int> reached = new() { startIndex }; Queue<int> q = new(); q.Enqueue(startIndex);
        int trials = 0;
        while (q.Count > 0)
        {
            Rectangle a = pads[q.Dequeue()];
            for (int i = 0; i < pads.Count; i++)
            {
                Rectangle target = pads[i]; int rise = a.Y - target.Y;
                if (reached.Contains(i) || rise < -16 || rise > 6 ||
                    Math.Max(a.Left, target.Left) - Math.Min(a.Right, target.Right) > 5) continue;
                trials++;
                if (Jump(a, target)) { reached.Add(i); q.Enqueue(i); }
            }
        }
        var missing = pads.Where((_, i) => !reached.Contains(i)).ToArray();
        return new { complete = missing.Length == 0, runs = pads.Count, reached = reached.Count, trials,
            unreached = missing.Select(p => p.ToString()).ToArray(), topReached = reached.Min(i => pads[i].Top) - s.Top };
    }

    private static bool Jump(Rectangle from, Rectangle target)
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
            bool down = target.Y > from.Y;
            p.controlJump = !down;
            for (int tick = 0; tick < 100; tick++)
            {
                p.JumpMovement();
                p.velocity.X = Math.Clamp(tx - p.Center.X, -3f, 3f);
                p.velocity.Y = Math.Min(10f, p.velocity.Y + .4f);
                float vy = p.velocity.Y;
                p.velocity = Collision.TileCollision(p.position, p.velocity, 20, 42, down && p.Bottom.Y <= from.Y * 16 + 8);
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
