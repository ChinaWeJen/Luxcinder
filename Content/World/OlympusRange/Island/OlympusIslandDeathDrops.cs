using System.IO;
using System.Runtime.CompilerServices;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusIslandDeathDrops : ModSystem
{
    private const string SaveKey = "olympusIslandDeathDrops";
    private readonly Queue<Item> _waitingForSlot = new();

    public override void Load()
    {
        On_Item.PickAnItemSlotToSpawnItemOn += PreserveOccupiedSlot;
        On_Item.DespawnIfMeetingConditions += KeepDeathDrop;
        On_Item.CheckLavaDeath += KeepDeathDrop;
        On_Item.GetPickedUpByMonsters_Special += KeepDeathDrop;
        On_Item.GetPickedUpByMonsters_Money += KeepDeathDrop;
        On_Item.Shimmering += KeepFromShimmering;
        On_Player.GetItem += ReturnToInventory;
    }

    public override void Unload()
    {
        On_Item.PickAnItemSlotToSpawnItemOn -= PreserveOccupiedSlot;
        On_Item.DespawnIfMeetingConditions -= KeepDeathDrop;
        On_Item.CheckLavaDeath -= KeepDeathDrop;
        On_Item.GetPickedUpByMonsters_Special -= KeepDeathDrop;
        On_Item.GetPickedUpByMonsters_Money -= KeepDeathDrop;
        On_Item.Shimmering -= KeepFromShimmering;
        On_Player.GetItem -= ReturnToInventory;
    }

    public override void ClearWorld() => _waitingForSlot.Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        List<TagCompound> drops = [];
        foreach (Item item in Main.ActiveItems)
            if (OlympusIslandDeathDrop.IsMarked(item))
                Save(item);
        foreach (Item item in _waitingForSlot)
            Save(item);
        if (drops.Count > 0)
            tag[SaveKey] = drops;

        void Save(Item item) => drops.Add(new TagCompound
        {
            ["item"] = ItemIO.Save(item),
            ["x"] = item.position.X,
            ["y"] = item.position.Y
        });
    }

    public override void LoadWorldData(TagCompound tag)
    {
        foreach (TagCompound drop in tag.GetList<TagCompound>(SaveKey))
        {
            Item item = ItemIO.Load(drop.GetCompound("item"));
            if (item.IsAir)
                continue;

            item.position = new Vector2(drop.GetFloat("x"), drop.GetFloat("y"));
            item.active = true;
            OlympusIslandDeathDrop.Mark(item);
            _waitingForSlot.Enqueue(item);
        }
    }

    public override void PostUpdateWorld()
    {
        if (_waitingForSlot.Count == 0 || Main.netMode == NetmodeID.MultiplayerClient || !OlympusIsland.Present)
            return;

        for (int slot = 0; slot < Main.maxItems && _waitingForSlot.Count > 0; slot++)
        {
            if (Main.item[slot].active || Main.timeItemSlotCannotBeReusedFor[slot] != 0)
                continue;

            Item item = _waitingForSlot.Dequeue();
            item.whoAmI = slot;
            item.playerIndexTheItemIsReservedFor = Main.myPlayer;
            item.beingGrabbed = false;
            item.velocity = Vector2.Zero;
            Main.item[slot] = item;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncItem, number: slot);
        }
    }

    private int PreserveOccupiedSlot(On_Item.orig_PickAnItemSlotToSpawnItemOn orig, bool reverseLookup, int nextItem)
    {
        int slot = orig(reverseLookup, nextItem);
        if (!OlympusIsland.Present ||
            (slot < Main.maxItems && (!Main.item[slot].active || !OlympusIslandDeathDrop.IsMarked(Main.item[slot]))))
            return slot;

        int oldest = -1;
        int deathDropSlot = slot;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item candidate = Main.item[i];
            if (candidate.instanced || Main.timeItemSlotCannotBeReusedFor[i] != 0)
                continue;

            if (candidate.active && OlympusIslandDeathDrop.IsMarked(candidate))
            {
                if (deathDropSlot >= Main.maxItems)
                    deathDropSlot = i;
                continue;
            }

            if (oldest < 0 || candidate.timeSinceItemSpawned > Main.item[oldest].timeSinceItemSpawned)
                oldest = i;
        }

        if (oldest >= 0)
            return oldest;

        // A full ground-item array can still accept new drops. Restore the displaced item
        // as soon as a slot is free, and include it in world saves while it waits.
        if (deathDropSlot < Main.maxItems)
            _waitingForSlot.Enqueue(Main.item[deathDropSlot]);
        return deathDropSlot;
    }

    private static void KeepDeathDrop(On_Item.orig_DespawnIfMeetingConditions orig, Item item, int slot)
    {
        if (!OlympusIslandDeathDrop.IsMarked(item))
            orig(item, slot);
    }

    private static void KeepDeathDrop(On_Item.orig_CheckLavaDeath orig, Item item, int slot)
    {
        if (!OlympusIslandDeathDrop.IsMarked(item))
            orig(item, slot);
    }

    private static void KeepDeathDrop(On_Item.orig_GetPickedUpByMonsters_Special orig, Item item, int slot)
    {
        if (!OlympusIslandDeathDrop.IsMarked(item))
            orig(item, slot);
    }

    private static void KeepDeathDrop(On_Item.orig_GetPickedUpByMonsters_Money orig, Item item, int slot)
    {
        if (!OlympusIslandDeathDrop.IsMarked(item))
            orig(item, slot);
    }

    private static void KeepFromShimmering(On_Item.orig_Shimmering orig, Item item)
    {
        if (!OlympusIslandDeathDrop.IsMarked(item))
            orig(item);
    }

    private static Item ReturnToInventory(On_Player.orig_GetItem orig, Player player, int playerIndex, Item item, GetItemSettings settings)
    {
        Item remainder = orig(player, playerIndex, item, settings);
        if (OlympusIslandDeathDrop.IsMarked(item) && !ReferenceEquals(item, remainder))
        {
            OlympusIslandDeathDrop.Unmark(item);
            if (!remainder.IsAir)
                OlympusIslandDeathDrop.Mark(remainder);
        }

        return remainder;
    }
}

internal sealed class OlympusIslandDeathDrop : GlobalItem
{
    // Classic characters' large gems are reset in place after OnSpawn. Track the
    // world Item instance so that reset retains the mark and inventory copies do not.
    private static readonly ConditionalWeakTable<Item, object> Marked = new();
    private static readonly object Marker = new();

    internal static bool IsMarked(Item item) => Marked.TryGetValue(item, out _);
    internal static void Mark(Item item) => Marked.GetValue(item, _ => Marker);
    internal static void Unmark(Item item) => Marked.Remove(item);

    public override void OnSpawn(Item item, IEntitySource source)
    {
        if (source is EntitySource_Death { Entity: Player player } && OlympusIsland.At(player.Center.X) && !OlympusDarkSea.At(player.Center.X))
            Mark(item);
    }

    public override bool CanStackInWorld(Item destination, Item source) => IsMarked(destination) == IsMarked(source);

    public override void NetSend(Item item, BinaryWriter writer) => writer.Write(IsMarked(item));

    public override void NetReceive(Item item, BinaryReader reader)
    {
        if (reader.ReadBoolean())
            Mark(item);
        else
            Unmark(item);
    }
}
