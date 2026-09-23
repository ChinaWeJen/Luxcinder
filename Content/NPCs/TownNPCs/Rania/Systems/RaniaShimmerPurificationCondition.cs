#nullable enable
using System.Collections.Generic;
using Luxcinder.Functions.Features.Missions.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal sealed class RaniaShimmerPurificationCondition : BiomeCondition
{
    private const string PurifiedKey = "Purified";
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

    public override bool IsAccomplished(Player player)
    {
        if (_purified)
            return true;

        if (player == null || !player.active)
            return false;

        ulong now = Main.GameUpdateCount;
        bool anyInShimmer = false;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (!it.active || it.type != _requiredItemType || it.stack <= 0)
                continue;

            if (it.shimmerWet)
            {
                anyInShimmer = true;
                if (!_soakStartTicks.TryGetValue(i, out ulong start))
                {
                    _soakStartTicks[i] = now;
                }
                else if (now - start >= SoakTicksRequired)
                {
                    _purified = true;
                    _soakStartTicks.Remove(i);
                    LaunchPurifiedPendant(it);
                    return true;
                }
            }
        }
        List<int> keys = new(_soakStartTicks.Keys);
        for (int k = 0; k < keys.Count; k++)
        {
            int key = keys[k];
            if (key < 0 || key >= Main.maxItems || !Main.item[key].active || Main.item[key].type != _requiredItemType)
                _soakStartTicks.Remove(key);
        }
        return false;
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

        item.velocity.Y = -3.5f;
        item.noGrabDelay = 30;
    }

    public override void Save(TagCompound tag)
    {
        base.Save(tag);
        tag[PurifiedKey] = _purified;
    }

    public override void Load(TagCompound tag)
    {
        base.Load(tag);
        _purified = tag.ContainsKey(PurifiedKey) && tag.GetBool(PurifiedKey);
    }
}