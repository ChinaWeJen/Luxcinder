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
    private static readonly Dictionary<int, ulong> _soakStartTicks = new();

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
        _soakStartTicks.Clear();
    }

    public override bool IsAccomplished(Player player) => _purified;

    public void UpdateWorld()
    {
        if (_purified)
            return;

        // 兜底：经 Activator 无参构造重建（MissionPlayer 反序列化路径）时类型会丢成 0。
        if (_requiredItemType <= 0)
            _requiredItemType = ModContent.ItemType<Lostancientpendant>();

        ulong now = Main.GameUpdateCount;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it.active && it.type == _requiredItemType)
                LogDiag(i, it, now);
            if (!it.active || it.type != _requiredItemType || it.stack <= 0)
                continue;

            if (it.shimmerWet)
            {
                if (!_soakStartTicks.TryGetValue(i, out ulong start))
                {
                    _soakStartTicks[i] = now;
                }
                else if (now - start >= SoakTicksRequired)
                {
                    _purified = true;
                    _soakStartTicks.Remove(i);
                    ModContent.GetInstance<Luxcinder>().Logger.Info(
                        $"[PendantDiag] PURIFIED after {now - start} ticks (idx={i})");
                    LaunchPurifiedPendant(it);
                    return;
                }
            }
        }
        List<int> keys = new(_soakStartTicks.Keys);
        for (int k = 0; k < keys.Count; k++)
        {
            int key = keys[k];
            if (key < 0 || key >= Main.maxItems || !Main.item[key].active || Main.item[key].type != _requiredItemType || !Main.item[key].shimmerWet)
                _soakStartTicks.Remove(key);
        }
    }

    // 诊断：临时打点，定位「丢进微光不完成」；定案后删除。
    private static ulong _diagLastTick;

    private void LogDiag(int index, Item it, ulong now)
    {
        if (now - _diagLastTick < 60)
            return;
        _diagLastTick = now;

        long soak = _soakStartTicks.TryGetValue(index, out ulong s) ? (long)(now - s) : -1;
        ModContent.GetInstance<Luxcinder>().Logger.Info(
            $"[PendantDiag] t={now} idx={index} type={it.type} want={_requiredItemType} wet={it.wet} " +
            $"shimmerWet={it.shimmerWet} shimmered={it.shimmered} vel={it.velocity} center={it.Center} soak={soak}");
    }

    private static void LaunchPurifiedPendant(Item item)
    {
        if (item == null || !item.active)
            return;

        for (int d = 0; d < 8; d++)
        {
            Dust.NewDustPerfect(item.Center, DustID.ShimmerSpark,
                new Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-2.5f, -0.5f)), 0, default, 1.2f);
        }
        SoundEngine.PlaySound(SoundID.ShimmerWeak1 with { Pitch = 0.15f }, item.Center);

        EmergeFromShimmer(item);
        item.noGrabDelay = 30;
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