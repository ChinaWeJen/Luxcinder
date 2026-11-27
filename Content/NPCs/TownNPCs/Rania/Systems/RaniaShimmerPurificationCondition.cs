#nullable enable
using System.Collections.Generic;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Functions.Features.Missions.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal sealed class RaniaShimmerPurificationCondition : BiomeCondition, IMissionWorldObjective
{
    private const string PurifiedKey = "Purified";
    private const string ItemTypeKey = "ItemType";
    private const int SoakTicksRequired = 180;

    private bool _purified;
    private int _requiredItemType;
    private readonly record struct Soak(Item Entity, ModItem? ModEntity, ulong StartedAt, ulong LastSeenAt);
    private static readonly Dictionary<int, Soak> Soaks = new();

    public RaniaShimmerPurificationCondition()
        : base("Shimmer")
    {
    }

    public RaniaShimmerPurificationCondition(int requiredItemType)
        : this()
    {
        _requiredItemType = requiredItemType;
    }

    public override bool NeedUIRepresentation => false;

    public static void ClearShimmerTicks()
    {
        Soaks.Clear();
    }

    public override bool IsAccomplished(Player player) => _purified;

    public void UpdateWorld()
    {
        if (_purified || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // An older save can construct the condition before resolving its required item.
        if (_requiredItemType <= 0)
            _requiredItemType = ModContent.ItemType<Lostancientpendant>();

        ulong now = Main.GameUpdateCount;
        for (int slot = 0; slot < Main.maxItems; slot++)
        {
            Item item = Main.item[slot];
            if (!item.active || item.type != _requiredItemType || item.stack <= 0 ||
                !Collision.WetCollision(item.position, item.width, item.height) || !Collision.shimmer)
            {
                Soaks.Remove(slot);
                continue;
            }

            ModItem? modItem = item.ModItem;
            if (!Soaks.TryGetValue(slot, out Soak soak) ||
                !ReferenceEquals(item, soak.Entity) || !ReferenceEquals(modItem, soak.ModEntity) ||
                now - soak.LastSeenAt > 1)
            {
                Soaks[slot] = new Soak(item, modItem, now, now);
                continue;
            }

            if (now - soak.StartedAt < SoakTicksRequired)
            {
                Soaks[slot] = soak with { LastSeenAt = now };
                continue;
            }

            _purified = true;
            Soaks.Clear();
            LaunchPurifiedPendant(item, slot);
            return;
        }
    }

    private static void LaunchPurifiedPendant(Item item, int slot)
    {
        Vector2 effectPosition = item.Center;
        EmergeFromShimmer(item);
        item.noGrabDelay = 30;

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncItemsWithShimmer, number: slot);
            NetMessage.SendData(MessageID.ShimmerActions, number: 0,
                number2: effectPosition.X, number3: effectPosition.Y);
            return;
        }

        for (int d = 0; d < 8; d++)
        {
            Dust.NewDustPerfect(effectPosition, DustID.ShimmerSpark,
                new Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-2.5f, -0.5f)), 0, default, 1.2f);
        }
        SoundEngine.PlaySound(SoundID.ShimmerWeak1 with { Pitch = 0.15f }, effectPosition);
    }

    /// <summary>
    /// 把吊坠从微光里“弹”到液面之上。只给一个向上速度不够——液体里位移按 wetVelocity 衰减，
    /// 浸泡中的物品还会被液面反复压回去，玩家会看到它永远浮不上来。
    /// </summary>
    private static void EmergeFromShimmer(Item item)
    {
        int tileX = (int)(item.Center.X / 16f);
        int surfaceTileY = (int)(item.Center.Y / 16f);

        for (int y = surfaceTileY; y > surfaceTileY - 60; y--)
        {
            if (!WorldGen.InWorld(tileX, y, 12))
                break;

            Tile tile = Main.tile[tileX, y];
            bool submerged = tile != null && tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Shimmer;
            if (submerged)
                continue;

            item.position.Y = y * 16f + 16f - item.height;
            item.velocity = new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), -2.4f);
            item.wet = false;
            item.shimmerWet = false;
            item.shimmerTime = 0f;
            return;
        }

        item.velocity.Y = -3.5f;
    }

    public override void Save(TagCompound tag)
    {
        base.Save(tag);
        tag[PurifiedKey] = _purified;
        tag[ItemTypeKey] = _requiredItemType;
    }

    public override void Load(TagCompound tag)
    {
        base.Load(tag);

        // 反序列化走的是 Activator 无参构造，必须把物品类型从存档读回来。
        if (tag.ContainsKey(ItemTypeKey))
            _requiredItemType = tag.GetInt(ItemTypeKey);

        _purified = tag.ContainsKey(PurifiedKey) && tag.GetBool(PurifiedKey);
    }
}