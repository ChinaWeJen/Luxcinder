#nullable enable
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

public sealed class PortalReboundSystem : ModSystem
{
    private readonly PortalReboundDailyLedger _daily = new();
    private uint _serial;
    public override void OnWorldLoad() { _daily.Clear(); _serial = 0; }
    public override void OnWorldUnload() { _daily.Clear(); _serial = 0; }
    public override void SaveWorldData(TagCompound tag)
        => tag["PortalReboundUsedToday"] = _daily.Used.ToList();
    public override void LoadWorldData(TagCompound tag)
        => _daily.Restore(tag.GetList<string>("PortalReboundUsedToday"));
    public override void PostUpdateTime()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) _daily.ObserveClock(Main.dayTime);
    }

    internal static bool IsOpen(Point topLeft)
        => LuxcinderWorld.ancientDeepLightPortalActivated &&
           AncientDeepLightPortalShared.TryGetTopLeft(topLeft.X, topLeft.Y,
               AncientDeepLightPortalShared.RepairedTileType, out Point actual) && actual == topLeft &&
           !AncientDeepLightPortalActivationSystem.IsAnimating(topLeft);

    internal static void TryCatch(PortalReboundPlayer state, Vector2 previous)
    {
        Player player = state.Player;
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead ||
            state.Active || player.mount.Active || player.grapCount > 0 || player.gravDir != 1f ||
            !LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int x, out int y)) return;
        Point topLeft = new(x, y);
        Vector2 center = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        if (Vector2.DistanceSquared(player.Center, center) > 280f * 280f || !IsOpen(topLeft) ||
            !PortalReboundRules.TryGetContact(previous.X, previous.Y, player.Center.X, player.Center.Y,
                player.width * .5f, player.height * .5f, center.X, center.Y, out var hit)) return;
        PortalReboundSystem system = ModContent.GetInstance<PortalReboundSystem>();
        system._daily.ObserveClock(Main.dayTime);
        if (system._daily.HasUsed(player.name)) return;
        Vector2 contact = new(hit.X, hit.Y);
        // Hold the player's leading edge against the exact swept contact instead of drawing them toward the portal center.
        Vector2 anchor = contact - new Vector2(player.width * .5f, 0f);
        if (!PortalReboundPlayer.ClearPath(player.Center, anchor, player.width, player.height)) return;
        if (!system._daily.TryUse(player.name)) return;
        state.Begin(++system._serial, topLeft, anchor, anchor, contact, 0);
        player.Center = anchor;
        player.velocity = Vector2.Zero;
        state.Send(0);
    }

    internal static Vector4 Membrane(Point topLeft)
    {
        PortalReboundPlayer? chosen = null;
        foreach (Player player in Main.ActivePlayers)
        {
            PortalReboundPlayer state = player.GetModPlayer<PortalReboundPlayer>();
            if (state.Visible && state.Portal == topLeft && (chosen == null || state.Age < chosen.Age)) chosen = state;
        }
        if (chosen == null) return Vector4.Zero;
        Vector2 local = chosen.Contact - new Vector2(topLeft.X * 16f + AncientDeepLightPortalShared.InteriorOffsetX,
            topLeft.Y * 16f + AncientDeepLightPortalShared.InteriorOffsetY);
        return new Vector4(local, chosen.Holding ? PortalReboundRules.Charge(chosen.Age) : 0f,
            chosen.Holding ? 0f : chosen.ReleaseAge + 1f);
    }
}
