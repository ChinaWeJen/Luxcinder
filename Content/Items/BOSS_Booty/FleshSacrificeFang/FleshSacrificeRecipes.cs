using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;

public sealed class FleshSacrificeRecipes : ModSystem
{
    public override void AddRecipes()
    {
        Recipe.Create(ModContent.ItemType<BloodthirstyBlade>())
            .AddIngredient<Bloodfang>(12).AddIngredient<EvilBlood>(8).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<WickedBloodDagger>())
            .AddIngredient<Bloodfang>(8).AddIngredient<EvilBlood>(12).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<BloodfangAxe>())
            .AddIngredient<Bloodfang>(12).AddIngredient<FleshCrystal>(8).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<BloodiedBoneBow>())
            .AddIngredient<Bloodfang>(10).AddIngredient<FleshCrystal>(10).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<BloodInvokingBoneStaff>())
            .AddIngredient<EvilBlood>(10).AddIngredient<FleshCrystal>(10).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<BloodMangledBones>())
            .AddIngredient<FleshCrystal>(12).AddIngredient<Bloodfang>(8).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<CarnageGloves>())
            .AddIngredient<EvilBlood>(12).AddIngredient<Bloodfang>(8).AddTile(TileID.Anvils).Register();
        Recipe.Create(ModContent.ItemType<RotfangDagger>())
            .AddIngredient<Bloodfang>(10).AddIngredient<EvilBlood>(8).AddTile(TileID.Anvils).Register();
    }
}
