#nullable enable
using Luxcinder.Functions.Features.Missions.Core;
using Terraria;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

internal sealed class SiayShimmerPurificationCondition : BiomeCondition
{
    private const string PurifiedKey = "Purified";

    private bool _purified;
    private int _requiredItemType;

    public SiayShimmerPurificationCondition()
        : base("Shimmer")
    {
    }

    public SiayShimmerPurificationCondition(int requiredItemType)
        : this()
    {
        _requiredItemType = requiredItemType;
    }

    public override bool NeedUIRepresentation => false;

    public override bool IsAccomplished(Player player)
    {
        if (_purified)
            return true;

        if (player == null || !player.active || !player.ZoneShimmer || !HasRequiredItem(player))
            return false;

        _purified = true;
        return true;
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
