#nullable enable
using System;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.MemoryExchange;

public sealed class MemoryExchangeDefinition
{
    public string Id { get; }
    public IReadOnlyList<int> ClueItemTypes { get; }
    public int ClueItemType => ClueItemTypes[0];
    public int ClueItemStack => 1;
    public bool ConsumeClue => false;
    public int FragmentItemType { get; }
    public int FragmentItemStack { get; }
    public string TitleKey { get; }
    public string DescriptionKey { get; }
    public Func<Player, bool>? IsAvailable { get; }

    public MemoryExchangeDefinition(
        string id,
        IReadOnlyList<int> clueItemTypes,
        int fragmentItemType,
        int fragmentItemStack,
        string titleKey,
        string descriptionKey,
        Func<Player, bool>? isAvailable = null)
    {
        Id = id;
        if (clueItemTypes == null || clueItemTypes.Count != 3 || clueItemTypes.Any(type => type <= 0))
            throw new ArgumentException("A memory reconstruction requires exactly three valid clue item types.", nameof(clueItemTypes));
        if (clueItemTypes.Distinct().Count() != 3)
            throw new ArgumentException("The three clue item types must be distinct.", nameof(clueItemTypes));
        ClueItemTypes = clueItemTypes.ToArray();
        FragmentItemType = fragmentItemType;
        FragmentItemStack = Math.Max(1, fragmentItemStack);
        TitleKey = titleKey;
        DescriptionKey = descriptionKey;
        IsAvailable = isAvailable;
    }

    public string GetTitle() => Language.GetTextValue(TitleKey);

    public string GetDescription() => Language.GetTextValue(DescriptionKey);

    public bool CanAppearFor(Player player)
        => IsAvailable?.Invoke(player) != false;

    public bool Matches(IReadOnlyList<int> itemTypes)
    {
        if (itemTypes.Count != ClueItemTypes.Count)
            return false;

        return ClueItemTypes.OrderBy(static type => type)
            .SequenceEqual(itemTypes.OrderBy(static type => type));
    }
}
