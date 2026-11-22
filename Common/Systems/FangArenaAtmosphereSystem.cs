using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>Restrained edge lighting makes the nest readable without covering attack tells.</summary>
[Autoload(Side = ModSide.Client)]
public sealed class FangArenaAtmosphereSystem : ModSystem
{
    public override void PostUpdateDusts()
    {
        if (!FangArenaSystem.HasArena || !FangArenaSystem.Contains(Main.LocalPlayer, 40)) return;
        Rectangle b = FangArenaSystem.ArenaBounds;
        float pulse = .88f + .12f * MathF.Sin((float)Main.GlobalTimeWrappedHourly * 1.2f);
        for (int y = b.Top + 20; y < b.Bottom - 8; y += 24)
            for (int side = 0; side < 2; side++)
            {
                int x = side == 0 ? b.Left + 22 : b.Right - 22;
                if (Math.Abs(x * 16 - Main.LocalPlayer.Center.X) > Main.screenWidth + 320 ||
                    Math.Abs(y * 16 - Main.LocalPlayer.Center.Y) > Main.screenHeight + 320) continue;
                Lighting.AddLight(new Vector2(x * 16 + 8, y * 16 + 8), .48f * pulse, .075f * pulse, .055f * pulse);
            }
        // A dim neutral-red spine keeps the large spider readable between the edge lights.
        for (int y = b.Top + 18; y < b.Bottom - 8; y += 16)
            if (Math.Abs(y * 16 - Main.LocalPlayer.Center.Y) < Main.screenHeight + 320)
                Lighting.AddLight(new Vector2(b.Center.X * 16 + 8, y * 16 + 8), .27f, .14f, .13f);
    }
}
