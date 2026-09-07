#nullable enable
using Luxcinder.Functions.Features.Missions.Core;
using Terraria;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal sealed class RaniaShimmerPurificationCondition : BiomeCondition
{
    private const string PurifiedKey = "Purified";

    private bool _purified;
    private int _requiredItemType;
    private static readonly System.Collections.Generic.Dictionary<int,int> _shimmerTicks = new();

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
        _shimmerTicks.Clear();
    }

    public override bool IsAccomplished(Player player)
    {
        if (_purified)
            return true;

        if (player == null || !player.active)
            return false;

        bool anyInShimmer = false;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (!it.active || it.type != _requiredItemType || it.stack <= 0)
                continue;
            if (it.shimmerWet)
            {
                anyInShimmer = true;
                int t = 0;
                _shimmerTicks.TryGetValue(i, out t);
                t++;
                _shimmerTicks[i] = t;
                if (t >= 300)
                {
                    _purified = true;
                    return true;
                }
            }
            else
            {
                _shimmerTicks.Remove(i);
            }
        }
        if (!anyInShimmer)
        {
            for (int k = _shimmerTicks.Count - 1; k >= 0; k--)
            {
                var key = new System.Collections.Generic.List<int>(_shimmerTicks.Keys)[k];
                if (key < 0 || key >= Main.maxItems || !Main.item[key].active || Main.item[key].type != _requiredItemType)
                    _shimmerTicks.Remove(key);
            }
        }
        return false;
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

    private bool HasRequiredItem(Player player)
        => ContainsItem(player.inventory);

    private bool ContainsItem(Item[] items)
    {
        if (_requiredItemType <= 0 || items == null)
            return false;

        for (int i = 0; i < items.Length; i++)
        {
            Item item = items[i];
            if (item != null && item.type == _requiredItemType && item.stack > 0)
                return true;
        }

        return false;
    }
}
