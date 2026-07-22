using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission;

public sealed class LuxMysticScroll2 : ModItem
{
    private const string StoryLinePrefix = "StoryLine";

    public override void SetDefaults()
    {
        Item.width = 60;
        Item.height = 42;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.White;
        Item.value = Item.buyPrice(silver: 1);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.RemoveAll(line =>
            line.Mod == "Terraria" &&
            line.Name.StartsWith("Tooltip", StringComparison.Ordinal));

        for (int i = 1; i <= 5; i++)
        {
            tooltips.Add(new TooltipLine(
                Mod,
                StoryLinePrefix + i,
                Language.GetTextValue($"Mods.Luxcinder.Items.LuxMysticScroll2.{StoryLinePrefix}{i}")));
        }

        tooltips.Add(new TooltipLine(
            Mod,
            "Viewed",
            Language.GetTextValue("Mods.Luxcinder.Items.LuxMysticScroll2.Viewed"))
        {
            OverrideColor = Color.White,
        });
    }

    public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
    {
        if (line.Mod != Mod.Name ||
            !line.Name.StartsWith(StoryLinePrefix, StringComparison.Ordinal) ||
            !int.TryParse(line.Name.AsSpan(StoryLinePrefix.Length), out int storyIndex))
        {
            return true;
        }

        float time = Main.GlobalTimeWrappedHourly;
        float phase = storyIndex * 1.734f;
        float contamination = MathF.Pow(MathF.Max(0f, MathF.Sin(time * 2.65f + phase * 1.91f)), 10f);
        float driftX = MathF.Sin(time * 1.35f + phase) * 1.8f;
        float driftY = MathF.Sin(time * 0.93f + phase * 1.37f) * 1.25f;
        driftX += MathF.Sin(time * 8.4f + phase) * contamination * 1.6f;
        driftY -= contamination * 0.8f;

        float whiteness = 0.22f +
                          (0.5f + 0.5f * MathF.Sin(time * 1.08f + phase * 0.83f)) * 0.68f;
        whiteness = MathHelper.Clamp(whiteness + contamination * 0.10f, 0f, 1f);
        Color pollutedGray = new(118, 123, 132);
        Color textColor = Color.Lerp(pollutedGray, Color.White, whiteness);
        float scale = (line.BaseScale.X + line.BaseScale.Y) * 0.5f;
        Utils.DrawBorderStringFourWay(
            Main.spriteBatch,
            line.Font,
            line.Text,
            line.X + driftX,
            line.Y + driftY,
            textColor,
            Color.Black * 0.82f,
            line.Origin,
            scale);
        return false;
    }
}
