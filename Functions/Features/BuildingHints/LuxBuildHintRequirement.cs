namespace Luxcinder.Functions.Features.BuildingHints;

/// <summary>
/// 一条材料需求：物品类型 + 数量。
/// <para>这里使用 ItemType（而不是 ModItem 泛型），便于同时支持原版与 Mod 物品。</para>
/// </summary>
public readonly record struct LuxBuildHintRequirement(int ItemType, int Amount, int AlternativeItemType = 0);
