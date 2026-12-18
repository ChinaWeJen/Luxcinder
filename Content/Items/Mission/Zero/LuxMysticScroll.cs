using Luxcinder.Functions.Features.LockedItems;
using System;
using System.Collections.Generic;
using System.IO;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Players;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Functions.Features.Cinematics.MysticScroll;
using Microsoft.Xna.Framework;
using SubworldLibrary;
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
        if (HasBeenRead)
        {
            tooltips.Add(new TooltipLine(Mod, "Viewed", GetLocalizedValue("Viewed"))
            {
                OverrideColor = Color.White,
            });
        }

        Player player = Main.LocalPlayer;
        if (Main.gameMenu || player is not { active: true } || SubworldSystem.AnyActive() ||
            LuxcinderWorld.ancientDeepLightPortalActivated || LuxcinderWorld.raniaArrived)
            return;

        if (!LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int x, out int y))
        {
            tooltips.Add(new TooltipLine(Mod, "PortalLocation", GetLocalizedValue("PortalUnmapped")));
            return;
        }

        Point topLeft = new(x, y);
        bool portalRepaired = LuxcinderWorld.portalRepaired;
        int right = x + AncientDeepLightPortalShared.Width - 1;
        int bottom = y + AncientDeepLightPortalShared.Height - 1;
        if (!WorldGen.InWorld(x, y, 0) || !WorldGen.InWorld(right, bottom, 0))
        {
            tooltips.Add(new TooltipLine(Mod, "PortalLocation", GetLocalizedValue("PortalUnmapped")));
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient || Main.sectionManager?.TilesLoaded(x, y, right, bottom) == true)
        {
            if (!LuxcinderWorld.TryGetAncientDeepLightPortalRepairState(x, y, out portalRepaired))
            {
                tooltips.Add(new TooltipLine(Mod, "PortalLocation", GetLocalizedValue("PortalUnmapped")));
                return;
            }
        }

        float horizontalTiles = (AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft).X - player.Center.X) / 16f;
        int distanceTiles = (int)Math.Round(Math.Abs(horizontalTiles));
        string location;
        if (AncientDeepLightPortalShared.DistanceToBounds(topLeft, player.Center) <= AncientDeepLightPortalShared.InteractionRangePixels)
            location = GetLocalizedValue("PortalNearby");
        else if (distanceTiles == 0)
            location = GetLocalizedValue("PortalAligned");
        else
            location = GetLocalizedValue(horizontalTiles > 0f ? "PortalEast" : "PortalWest", distanceTiles);

        tooltips.Add(new TooltipLine(Mod, "PortalLocation", location));
        tooltips.Add(new TooltipLine(Mod, "PortalNextStep", GetPortalNextStep(player, topLeft, portalRepaired)));
    }

    private static string GetLocalizedValue(string name, params object[] args)
        => Language.GetTextValue($"Mods.Luxcinder.Items.LuxMysticScroll.{name}", args);

    private static string GetPortalNextStep(Player player, Point topLeft, bool portalRepaired)
    {
        if (LuxcinderWorld.IsRaniaArrivalPending || AncientDeepLightPortalActivationSystem.IsAnimating(topLeft))
            return Language.GetTextValue("Mods.Luxcinder.World.AncientDeepLightPortal.ArrivalPending");

        bool hasStone = LuxLockedItemPlayer.HasRelicOrInventoryItem(player, ModContent.ItemType<StrangeStone>());
        if (portalRepaired)
            return GetLocalizedValue(hasStone ? "PortalActivate" : "PortalFindStone");

        if (hasStone)
            return GetLocalizedValue("PortalRepair", AncientDeepLightPortalShared.RequiredStone, AncientDeepLightPortalShared.RequiredWood);

        return GetLocalizedValue("PortalInvestigate");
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
