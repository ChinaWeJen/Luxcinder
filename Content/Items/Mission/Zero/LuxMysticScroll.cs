using System.Collections.Generic;
using System.IO;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Players;
using Luxcinder.Functions.Features.Cinematics.MysticScroll;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Items.Mission;

public sealed class LuxMysticScroll : ModItem
{
    private const string ReadSaveKey = "HasBeenRead";

    public bool HasBeenRead { get; private set; }

    public override string Texture => "Luxcinder/Content/Items/Mission/Zero/LuxMysticScroll";

    public override void SetDefaults()
    {
        Item.width = 60;
        Item.height = 42;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Quest;
        Item.value = 0;
        Item.questItem = true;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 36;
        Item.useAnimation = 36;
        Item.noUseGraphic = true;
        Item.consumable = true;
        Item.UseSound = SoundID.Item29;
        Item.shoot = ModContent.ProjectileType<LuxMysticScrollAscensionProjectile>();
        Item.shootSpeed = 0f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        return player.altFunctionUse == 2 && !LuxMysticScrollCinematicSystem.IsActive;
    }

    public override bool? UseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.whoAmI == Main.myPlayer)
        {
            player.GetModPlayer<LuxMysticScrollPlayer>().BeginCinematicReturn();
            LuxMysticScrollCinematicSystem.Start(player);
        }

        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        Vector2 startPosition = player.MountedCenter;
        Projectile.NewProjectile(
            source,
            startPosition,
            Vector2.Zero,
            type,
            0,
            0f,
            player.whoAmI,
            ai1: startPosition.X,
            ai2: startPosition.Y);
        return false;
    }

    public override void UpdateInventory(Player player)
    {
        ApplyReadState();
        if (!HasBeenRead)
            Item.favorited = true;
    }

    public override void SaveData(TagCompound tag)
    {
        if (HasBeenRead)
            tag[ReadSaveKey] = true;
    }

    public override void LoadData(TagCompound tag)
    {
        HasBeenRead = tag.GetBool(ReadSaveKey);
        ApplyReadState();
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(HasBeenRead);
    }

    public override void NetReceive(BinaryReader reader)
    {
        HasBeenRead = reader.ReadBoolean();
        ApplyReadState();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (!HasBeenRead)
            return;

        tooltips.Add(new TooltipLine(
            Mod,
            "Viewed",
            Language.GetTextValue("Mods.Luxcinder.Items.LuxMysticScroll.Viewed"))
        {
            OverrideColor = Color.White,
        });
    }

    internal void MarkAsRead()
    {
        HasBeenRead = true;
        ApplyReadState();
    }

    private void ApplyReadState()
    {
        if (HasBeenRead)
        {
            Item.questItem = false;
            Item.rare = ItemRarityID.White;
            Item.value = Item.buyPrice(silver: 1);
            return;
        }

        Item.questItem = true;
        Item.rare = ItemRarityID.Quest;
        Item.value = 0;
    }
}
