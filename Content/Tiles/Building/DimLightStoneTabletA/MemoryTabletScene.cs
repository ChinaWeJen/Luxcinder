#nullable enable
using System.IO;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;

internal enum TabletClue : byte
{
    None,
    Stone,
    Pendant,
    Rose,
}

internal sealed class MemoryTabletScene : ModSystem
{
    private const string SaveKey = "tabletProjections";
    private const int RequiredClues = 2;
    internal const int RiseTicks = 48;
    internal const int BeamTicks = 228;
    private const float RaniaRange = 640f;

    internal sealed class Tableau
    {
        internal TabletClue[] Clues { get; } = new TabletClue[RequiredClues];
        internal ulong[] RiseStarts { get; } = new ulong[RequiredClues];
        internal Vector2[] RiseOrigins { get; } = new Vector2[RequiredClues];
        internal bool BeamPlayed { get; set; }
        internal int RaniaIndex { get; set; } = -1;
        internal ulong BeamStart { get; set; }
        internal ulong EarliestBeam { get; set; }
        internal bool IsFull => Clues[^1] != TabletClue.None;
    }

    private static readonly Dictionary<Point, Tableau> Placed = new();
    internal static IEnumerable<KeyValuePair<Point, Tableau>> Tableaux => Placed;

    // Coordinates measured against the two boxes over the base of the supplied sprite.
    internal static Vector2 SlotCenter(Point tile, int index) =>
        tile.ToVector2() * 16f + new Vector2(41f + 60f * index, 352f);

    // Placeholder framing for the later Rania story scene.
    internal static Vector2 BeamTarget(NPC rania) => rania.Center + new Vector2(0f, 7f);

    internal static int ItemType(TabletClue clue) => clue switch
    {
        TabletClue.Stone => ModContent.ItemType<StrangeStone>(),
        TabletClue.Pendant => ModContent.ItemType<Lostancientpendant>(),
        TabletClue.Rose => ModContent.ItemType<Vowrose>(),
        _ => 0,
    };

    private static TabletClue GetClue(int type) =>
        type <= 0 ? TabletClue.None :
        type == ItemType(TabletClue.Stone) ? TabletClue.Stone :
        type == ItemType(TabletClue.Pendant) ? TabletClue.Pendant :
        type == ItemType(TabletClue.Rose) ? TabletClue.Rose : TabletClue.None;

    internal static bool IsClue(int itemType) => GetClue(itemType) != TabletClue.None;

    internal static bool TryProject(Player player, Point topLeft, int itemType)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || player is not { active: true, dead: false } ||
            !DimLightStoneTablet.IsValidTopLeft(topLeft) ||
            DimLightStoneTablet.DistanceToBounds(topLeft, player.Center) > DimLightStoneTablet.InteractionRangePixels ||
            StrangeConstructionAnimationSystem.IsAnimating(topLeft.X, topLeft.Y))
            return false;

        TabletClue clue = GetClue(itemType);
        if (clue == TabletClue.None || !CanOffer(player, itemType))
            return false;
        if (!Placed.TryGetValue(topLeft, out Tableau? state))
            Placed[topLeft] = state = new Tableau();
        if (state.IsFull || Array.IndexOf(state.Clues, clue) >= 0)
            return false;

        int slot = Array.IndexOf(state.Clues, TabletClue.None);
        Vector2 source = player.Center + new Vector2(player.direction * 12f, -12f);
        ApplyProjection(topLeft, slot, clue, source);
        state.EarliestBeam = Main.GameUpdateCount + RiseTicks + 8;
        if (Main.netMode == NetmodeID.Server)
            LuxNet.SendTabletProjection(ModContent.GetInstance<global::Luxcinder.Luxcinder>(), topLeft, slot, clue, source);
        else
            MemoryTabletSceneVisuals.PlayProjectionSound(source);
        return true;
    }

    private static bool CanOffer(Player player, int type)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return Main.mouseItem is { IsAir: false } cursor ? cursor.type == type : player.HeldItem.type == type;

        // Clients report the item they offered. Inventory possession is verified server-side.
        return player.inventory.Any(item => item is { IsAir: false } && item.type == type);
    }

    internal static void ApplyProjection(Point topLeft, int slot, TabletClue clue, Vector2 source)
    {
        if (slot < 0 || slot >= RequiredClues || !IsValidClue(clue) || !WorldGen.InWorld(topLeft.X, topLeft.Y, 1))
            return;
        if (!Placed.TryGetValue(topLeft, out Tableau? state))
            Placed[topLeft] = state = new Tableau();
        if (state.Clues[slot] != TabletClue.None)
            return;

        state.Clues[slot] = clue;
        state.RiseOrigins[slot] = source;
        state.RiseStarts[slot] = Main.GameUpdateCount + 1;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            MemoryTabletSceneVisuals.PlayProjectionSound(source);
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 10 != 0)
            return;

        foreach ((Point topLeft, Tableau state) in Placed)
        {
            if (state.BeamPlayed || !state.IsFull || Main.GameUpdateCount < state.EarliestBeam ||
                !DimLightStoneTablet.IsValidTopLeft(topLeft))
                continue;

            NPC? nearest = null;
            float distance = RaniaRange;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.ModNPC is not Rania)
                    continue;
                float candidate = DimLightStoneTablet.DistanceToBounds(topLeft, npc.Center);
                if (candidate >= distance)
                    continue;
                nearest = npc;
                distance = candidate;
            }

            if (nearest == null)
                continue;
            ApplyBeam(topLeft, nearest.whoAmI);
            if (Main.netMode == NetmodeID.Server)
                LuxNet.SendTabletBeam(Mod, topLeft, nearest.whoAmI);
        }
    }

    internal static void ApplyBeam(Point topLeft, int raniaIndex)
    {
        if ((uint)raniaIndex >= Main.maxNPCs || !Placed.TryGetValue(topLeft, out Tableau? state) || state.BeamPlayed)
            return;
        state.BeamPlayed = true;
        state.BeamStart = Main.GameUpdateCount;
        state.RaniaIndex = raniaIndex;
        if (!Main.dedServ && Main.npc[raniaIndex] is { active: true } npc)
            MemoryTabletSceneVisuals.PlayBeamSound(npc.Center);
    }

    internal static bool TryGetBeam(Tableau state, out NPC? npc, out float progress)
    {
        npc = null;
        progress = state.RaniaIndex < 0 ? 1f : (Main.GameUpdateCount - state.BeamStart) / (float)BeamTicks;
        if (progress >= 1f)
            return false;
        NPC target = Main.npc[state.RaniaIndex];
        if (target is not { active: true, ModNPC: Rania })
            return false;
        npc = target;
        return true;
    }

    internal static void Remove(Point topLeft)
    {
        if (Placed.Remove(topLeft) && Main.netMode == NetmodeID.Server)
            LuxNet.SendTabletRemoved(ModContent.GetInstance<global::Luxcinder.Luxcinder>(), topLeft);
    }

    public override void ClearWorld() => Placed.Clear();
    public override void OnWorldLoad() => ClearWorld();
    public override void OnWorldUnload() => Placed.Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        if (Placed.Count == 0)
            return;
        tag[SaveKey] = Placed.Where(entry => DimLightStoneTablet.IsValidTopLeft(entry.Key))
            .Select(entry => new TagCompound
            {
                ["x"] = entry.Key.X,
                ["y"] = entry.Key.Y,
                ["clues"] = entry.Value.Clues.Select(clue => (byte)clue).ToArray(),
                ["played"] = entry.Value.BeamPlayed,
            }).ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Placed.Clear();
        foreach (TagCompound entry in tag.GetList<TagCompound>(SaveKey))
        {
            Point topLeft = new(entry.GetInt("x"), entry.GetInt("y"));
            if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1))
                continue;
            Placed[topLeft] = Restore(entry.GetByteArray("clues"), entry.GetBool("played"));
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        var states = Placed.ToArray();
        writer.Write(states.Length);
        foreach ((Point topLeft, Tableau state) in states)
        {
            writer.Write((short)topLeft.X);
            writer.Write((short)topLeft.Y);
            foreach (TabletClue clue in state.Clues)
                writer.Write((byte)clue);
            writer.Write(state.BeamPlayed);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            Point topLeft = new(reader.ReadInt16(), reader.ReadInt16());
            byte[] clues = reader.ReadBytes(RequiredClues);
            bool played = reader.ReadBoolean();
            if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1))
                continue;
            Tableau snapshot = Restore(clues, played);
            if (!Placed.TryGetValue(topLeft, out Tableau? current))
            {
                Placed[topLeft] = snapshot;
                continue;
            }
            for (int slot = 0; slot < RequiredClues; slot++)
                if (current.Clues[slot] == TabletClue.None)
                    current.Clues[slot] = snapshot.Clues[slot];
        }
    }

    private static Tableau Restore(byte[] clues, bool played)
    {
        var state = new Tableau();
        int index = 0;
        foreach (byte value in clues)
        {
            TabletClue clue = (TabletClue)value;
            if (IsValidClue(clue) && !state.Clues.Contains(clue))
                state.Clues[index++] = clue;
            if (index == RequiredClues)
                break;
        }
        state.BeamPlayed = state.IsFull && played;
        return state;
    }

    private static bool IsValidClue(TabletClue clue) => clue is TabletClue.Stone or TabletClue.Pendant or TabletClue.Rose;
}
