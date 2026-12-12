#nullable enable
using System;
using System.IO;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class RuinsBookRecoverySystem : ModSystem
{
    internal const int CheckInterval = 60;
    internal const int ReconnectGraceChecks = 60;
    private static readonly BookState[] Books = new BookState[Enum.GetValues<RuinsSiteId>().Length];

    private struct BookState
    {
        internal Guid Issue;
        internal int MissingChecks;
        internal int ReconnectChecks;
    }

    private static Guid WorldId => Main.ActiveWorldFileData?.UniqueId ?? Guid.Empty;

    public override void ClearWorld() => Array.Clear(Books);

    public override void SaveWorldData(TagCompound tag)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            BookState state = Books[(int)id];
            string key = RuinsSiteIdentity.GetStableName(id);
            if (state.Issue != Guid.Empty)
                tag[key + "Issue"] = state.Issue.ToString("N");
            if (state.ReconnectChecks > 0)
                tag[key + "Reconnect"] = state.ReconnectChecks;
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            string key = RuinsSiteIdentity.GetStableName(id);
            Guid.TryParseExact(tag.GetString(key + "Issue"), "N", out Books[(int)id].Issue);
            Books[(int)id].ReconnectChecks = Math.Clamp(tag.GetInt(key + "Reconnect"), 0, ReconnectGraceChecks);
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
            writer.Write(Books[(int)id].Issue.ToByteArray());
    }

    public override void NetReceive(BinaryReader reader)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
            Books[(int)id].Issue = new Guid(reader.ReadBytes(16));
    }

    public override void PostUpdateWorld()
    {
        if (Main.gameMenu || Main.netMode == NetmodeID.MultiplayerClient ||
            Main.GameUpdateCount % CheckInterval != 0 || !HasLivingPlayer() ||
            MissionAPI.IsCompleted(RaniaMissions.Help))
            return;

        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            if (NeedsRecovery(id, out RuinsSiteState site))
                Recover(id, site);
        }
    }

    internal static bool HasRecoverableBook()
    {
        if (MissionAPI.IsCompleted(RaniaMissions.Help))
            return false;

        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
            if (NeedsRecovery(id, out _))
                return true;
        return false;
    }

    private static bool NeedsRecovery(RuinsSiteId id, out RuinsSiteState site)
        => RuinsRestorationWorldSystem.TryGetSite(id, out site) &&
            site.Phase is RuinsRestorationPhase.RewardAvailable or RuinsRestorationPhase.RewardClaimed &&
            !RaniaHelpBooksTurnIn.IsTurnedIn(id);

    private static void Recover(RuinsSiteId id, RuinsSiteState site)
    {
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        ref BookState state = ref Books[(int)id];
        int unseenSlot = -1;

        for (int slot = 0; slot < Main.maxItems; slot++)
        {
            Item item = Main.item[slot];
            if (!item.active || !IsCurrent(id, item, info.RewardItemType))
                continue;

            state.MissingChecks = state.ReconnectChecks = 0;
            if (item.ModItem is RuinsQuestBook { AtPortal: true } || IsVisible(item))
                return;
            unseenSlot = slot;
        }

        if (unseenSlot >= 0)
        {
            Item item = Main.item[unseenSlot];
            item.Center = ReturnPosition(id, site.TopLeft, info);
            item.velocity = Vector2.Zero;
            if (item.ModItem is RuinsQuestBook book)
                book.AtPortal = true;
            SyncItem(unseenSlot);
            return;
        }

        if (IsStored(id, info.RewardItemType))
        {
            state.MissingChecks = 0;
            if (Main.netMode == NetmodeID.Server)
                state.ReconnectChecks = ReconnectGraceChecks;
            return;
        }
        if (state.ReconnectChecks > 0)
        {
            state.ReconnectChecks--;
            return;
        }

        // A pickup or discard can briefly leave the server without either inventory or ground copy.
        if (++state.MissingChecks < 2)
            return;

        Vector2 destination = ReturnPosition(id, site.TopLeft, info);
        int index = Item.NewItem(new EntitySource_Misc("RuinsBookRecovery"),
            new Rectangle((int)destination.X - 8, (int)destination.Y - 8, 16, 16), info.RewardItemType, noBroadcast: true);
        if ((uint)index >= Main.maxItems)
            return;

        IssueBook(id, Main.item[index], atPortal: true);
        Main.item[index].Center = destination;
        Main.item[index].velocity = Vector2.Zero;
        SyncItem(index);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    internal static void IssueBook(RuinsSiteId id, Item item, bool atPortal)
    {
        if (item.ModItem is not RuinsQuestBook book)
            return;

        Guid issue = Guid.NewGuid();
        Books[(int)id] = new BookState { Issue = issue };
        book.Stamp(WorldId, issue);
        book.AtPortal = atPortal;
    }

    internal static bool IsExpired(RuinsQuestBook book)
    {
        if (book.Issue == Guid.Empty || book.IssuingWorld != WorldId)
            return false;

        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            Guid current = Books[(int)id].Issue;
            if (current != Guid.Empty && RuinsBuildingShared.GetInfo(id).RewardItemType == book.Type)
                return current != book.Issue;
        }
        return false;
    }

    internal static bool IsCurrent(RuinsSiteId id, Item? item, int type)
    {
        if (item == null || item.type != type || item.stack <= 0 || item.ModItem is not RuinsQuestBook book)
            return false;

        Guid issue = Books[(int)id].Issue;
        return issue == Guid.Empty
            ? book.Issue == Guid.Empty
            : book.IssuingWorld == WorldId && book.Issue == issue;
    }

    private static Vector2 ReturnPosition(RuinsSiteId id, Point ruin, RuinsSiteInfo info)
    {
        if (!LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int x, out int y))
            return RuinsBuildingShared.GetRewardLandingPosition(ruin, info);

        // The portal ground is flat and its saved anchor remains available after its power expires.
        Vector2 ground = new((x + AncientDeepLightPortalShared.Width / 2f) * 16f + ((int)id - 1) * 36f,
            (y + AncientDeepLightPortalShared.Height) * 16f - 20f);
        for (int lift = 0; lift <= 160; lift += 16)
        {
            Vector2 spot = ground - new Vector2(0, lift);
            if (!Collision.SolidCollision(spot - new Vector2(12), 24, 24))
                return spot;
        }
        return ground;
    }

    private static bool IsVisible(Item item)
    {
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead)
                continue;

            Rectangle view = Main.netMode == NetmodeID.SinglePlayer
                ? RuinsBookViewPlayer.LocalView()
                : player.GetModPlayer<RuinsBookViewPlayer>().RecentlyReportedView();
            if (view.IsEmpty)
            {
                Point center = player.Center.ToPoint();
                view = new Rectangle(center.X - 1920, center.Y - 1080, 3840, 2160);
            }
            if (view.Intersects(item.Hitbox))
                return true;
        }
        return false;
    }

    private static bool HasLivingPlayer()
    {
        foreach (Player player in Main.ActivePlayers)
            if (!player.dead)
                return true;
        return false;
    }

    private static bool IsStored(RuinsSiteId id, int itemType)
    {
        if (Main.netMode == NetmodeID.SinglePlayer && IsCurrent(id, Main.mouseItem, itemType))
            return true;

        foreach (Player player in Main.ActivePlayers)
        {
            if (HasBook(id, player.inventory, itemType) || HasBook(id, player.bank?.item, itemType) ||
                HasBook(id, player.bank2?.item, itemType) || HasBook(id, player.bank3?.item, itemType) ||
                HasBook(id, player.bank4?.item, itemType))
                return true;
        }
        foreach (Chest chest in Main.chest)
            if (HasBook(id, chest?.item, itemType))
                return true;
        return false;
    }

    private static bool HasBook(RuinsSiteId id, Item[]? items, int itemType)
    {
        if (items == null)
            return false;
        foreach (Item item in items)
            if (IsCurrent(id, item, itemType))
                return true;
        return false;
    }

    private static void SyncItem(int index)
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncItem, number: index);
    }
}

public sealed class RuinsBookViewPlayer : ModPlayer
{
    private Rectangle _view;
    private ulong _lastReport;

    public override void Initialize() => _view = Rectangle.Empty;

    internal static Rectangle LocalView()
    {
        Vector2 origin = Main.Camera.ScaledPosition;
        Vector2 size = Main.Camera.ScaledSize;
        return new Rectangle((int)MathF.Floor(origin.X), (int)MathF.Floor(origin.Y),
            (int)MathF.Ceiling(size.X), (int)MathF.Ceiling(size.Y));
    }

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer || Player.dead ||
            Main.GameUpdateCount % RuinsBookRecoverySystem.CheckInterval != 0 || !RuinsBookRecoverySystem.HasRecoverableBook())
            return;

        Rectangle view = LocalView();
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Ruins_BookView);
        packet.Write(view.X);
        packet.Write(view.Y);
        packet.Write(view.Width);
        packet.Write(view.Height);
        packet.Send();
    }

    internal Rectangle RecentlyReportedView() =>
        Main.GameUpdateCount - _lastReport <= (ulong)(3 * RuinsBookRecoverySystem.CheckInterval) ? _view : Rectangle.Empty;

    internal static void Receive(BinaryReader reader, int sender)
    {
        if (Main.netMode != NetmodeID.Server || (uint)sender >= Main.maxPlayers ||
            reader.BaseStream.Length - reader.BaseStream.Position < 16 || Main.player[sender] is not { active: true } player)
            return;

        Rectangle view = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        if (view.Width is <= 0 or > 8192 || view.Height is <= 0 or > 8192 ||
            view.X < -8192 || view.X > Main.maxTilesX * 16 || view.Y < -8192 || view.Y > Main.maxTilesY * 16 ||
            Vector2.DistanceSquared(view.Center.ToVector2(), player.Center) > 3200f * 3200f)
            return;

        var state = player.GetModPlayer<RuinsBookViewPlayer>();
        state._view = view;
        state._lastReport = Main.GameUpdateCount;
    }
}
