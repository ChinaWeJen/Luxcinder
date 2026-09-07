using System.Collections.Generic;
using Luxcinder.Functions.Features.GloomMessenger;
using Terraria;
using Luxcinder.Functions.Features.LockedItems;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission;

public sealed class WitheredStrangePlant : ModItem, ILuxLockedItem
{
    private const float ShakeCycleSeconds = 0.58f;
    private static readonly UIErrorShakeSettings ShakeSettings = new()
    {
        Duration = 0.38f,
        HorizontalAmplitude = 5f,
        VerticalAmplitude = 1.4f,
        Oscillations = 4f
    };

    public override string Texture => "Luxcinder/Content/Items/Mission/Zero/WitheredStrangePlant";
    public bool IsLocked => !LuxcinderWorld.ancientDeepLightPortalActivated;

    public override void SetDefaults()
    {
        Item.width = 30;
        Item.height = 60;
        Item.maxStack = 1;
        Item.consumable = true;
        Item.rare = ItemRarityID.Quest;
        Item.value = 0;
        Item.questItem = true;
    }

    public override bool CanRightClick()
        => CanRevive(Main.LocalPlayer);

    public override void RightClick(Player player)
    {
        if (!CanRevive(player))
            return;

        player.GetModPlayer<GloomMessengerPlayer>().TryReviveGloomMessenger();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (!CanRevive(Main.LocalPlayer))
            return;

        tooltips.RemoveAll(line => line.Mod == "Terraria" && line.Name.StartsWith("Tooltip"));
        tooltips.Add(new TooltipLine(Mod, "ReviveHint",
            Language.GetTextValue("Mods.Luxcinder.Items.WitheredStrangePlant.ReviveHint")));
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        if (!CanRevive(Main.LocalPlayer))
            return true;

        float cycleTime = Main.GlobalTimeWrappedHourly % ShakeCycleSeconds;
        Vector2 shake = UIErrorShakeAnimation.Sample(cycleTime, ShakeSettings) * scale;
        spriteBatch.Draw(TextureAssets.Item[Type].Value, position + shake, frame, drawColor, 0f,
            origin, scale, SpriteEffects.None, 0f);
        return false;
    }

    private static bool CanRevive(Player player)
        => LuxcinderWorld.ancientDeepLightPortalActivated &&
           player != null &&
           player.active &&
           !player.GetModPlayer<GloomMessengerPlayer>().IsGloomMessengerRevived;
}
