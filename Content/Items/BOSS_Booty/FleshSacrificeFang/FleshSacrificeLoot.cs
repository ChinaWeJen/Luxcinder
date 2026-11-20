using System;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;

internal static class FleshSacrificeLoot
{
    // Keep direct boss drops and treasure bags on the same equipment pools.
    internal static void AddDrops(Action<IItemDropRule> add, bool treasureBag)
    {
        int minimum = treasureBag ? 15 : 10;
        int maximum = treasureBag ? 25 : 15;
        add(ItemDropRule.Common(ModContent.ItemType<Bloodfang>(), 1, minimum, maximum));
        add(ItemDropRule.Common(ModContent.ItemType<EvilBlood>(), 1, minimum, maximum));
        add(ItemDropRule.Common(ModContent.ItemType<FleshCrystal>(), 1, minimum, maximum));
        add(ItemDropRule.OneFromOptions(1,
            ModContent.ItemType<BloodfangAxe>(), ModContent.ItemType<BloodiedBoneBow>(),
            ModContent.ItemType<BloodInvokingBoneStaff>(), ModContent.ItemType<BloodthirstyBlade>(),
            ModContent.ItemType<WickedBloodDagger>()));
        add(ItemDropRule.OneFromOptions(treasureBag ? 1 : 4,
            ModContent.ItemType<BloodMangledBones>(), ModContent.ItemType<CarnageGloves>()));
    }
}
