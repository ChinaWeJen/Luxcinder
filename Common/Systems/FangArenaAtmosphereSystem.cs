using System;
using Luxcinder.Content.World.FangCrimson;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>Restrained edge lighting makes the nest readable without covering attack tells.</summary>
[Autoload(Side = ModSide.Client)]
public sealed class FangArenaAtmosphereSystem : ModSystem
{
    public override void PostUpdateDusts()
    {
        if (!FangArenaSystem.HasArena || !FangArenaSystem.Contains(Main.LocalPlayer, 56)) return;
        Rectangle b = FangArenaSystem.ArenaBounds;
        float pulse = .93f + .07f * MathF.Sin((float)Main.GlobalTimeWrappedHourly * 1.2f);
        bool mirrored = FangArenaSystem.Mirrored;
        int entrySide = mirrored ? b.Right - 24 : b.Left + 23;
        int farSide = mirrored ? b.Left + 28 : b.Right - 29;
        for (int y = b.Top + 24; y < b.Bottom - 20; y += 20)
            AddLight(b.Center.X, y, new Vector3(.27f, .19f, .18f));
        AddLight(entrySide, b.Top + 79, new Vector3(.50f, .23f, .18f) * pulse);
        AddLight(entrySide + (mirrored ? -5 : 5), b.Top + 144, new Vector3(.46f, .20f, .15f) * pulse);
        AddLight(farSide, b.Top + 49, new Vector3(.46f, .20f, .15f) * pulse);
        AddLight(farSide, b.Top + 114, new Vector3(.48f, .25f, .18f) * pulse);
        AddLight(farSide, b.Top + 172, new Vector3(.48f, .25f, .18f) * pulse);
        Point entry = FangArenaSystem.EntryAnchor;
        AddLight(entry.X, entry.Y - 2, new Vector3(.70f, .40f, .25f) * pulse);
        AddLight(b.Center.X - 18, b.Top + 19, new Vector3(.49f, .27f, .19f) * pulse);
        AddLight(b.Center.X + 19, b.Top + 23, new Vector3(.44f, .23f, .18f) * pulse);

        int runwayY = b.Top + 205;
        for (int x = b.Left + 25; x <= b.Right - 24; x += 18)
            AddLight(x, runwayY, new Vector3(.43f, .31f, .24f));

        int poolY = b.Top + FangArenaLayout.PoolSurfaceY - FangArenaLayout.Arena.Top;
        if (!FangArenaSystem.StructureBounds.Contains(b.Center.X, poolY)) return;
        Tile pool = Main.tile[b.Center.X, poolY];
        if (pool.LiquidAmount > 0 && pool.LiquidType == LiquidID.Water)
        {
            AddLight(b.Center.X - 12, poolY - 1, new Vector3(.57f, .12f, .13f));
            AddLight(b.Center.X + 13, poolY + 3, new Vector3(.37f, .085f, .105f));
        }
    }

    private static void AddLight(int x, int y, Vector3 color)
    {
        Vector2 center = Main.LocalPlayer.Center;
        Vector2 position = new(x * 16 + 8, y * 16 + 8);
        if (Math.Abs(position.X - center.X) <= Main.screenWidth + 320 &&
            Math.Abs(position.Y - center.Y) <= Main.screenHeight + 320)
            Lighting.AddLight(position, color.X, color.Y, color.Z);
    }
}
