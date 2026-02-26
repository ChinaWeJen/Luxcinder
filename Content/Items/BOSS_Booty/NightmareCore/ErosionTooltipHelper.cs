using System;
using Terraria.Localization;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    internal static class ErosionTooltipHelper
    {
        private const string StatusBaseKey = "Mods.Luxcinder.Items.Erosion.StatusBase";
        private const string StatusRagingKey = "Mods.Luxcinder.Items.Erosion.StatusRaging";
        private const string StatusDualKey = "Mods.Luxcinder.Items.Erosion.StatusDual";
        private const string DescKey = "Mods.Luxcinder.Items.Erosion.Desc";

        internal static string BuildStatus(float erosionValue, bool isRaging, bool isDualUnlocked)
        {
            string status = string.Format(
                GetText(StatusBaseKey, "侵蚀值: {0}%", "Erosion: {0}%"),
                erosionValue);

            if (isRaging)
                status += GetText(StatusRagingKey, " [狂暴中]", " [Enraged]");
            else if (isDualUnlocked)
                status += GetText(StatusDualKey, " [双刀解锁]", " [Dual Blades]");

            return status;
        }

        internal static string GetDescription() =>
            GetText(
                DescKey,
                "攻击增加侵蚀值，50%解锁双刀，100%进入狂暴",
                "Attacks build erosion. 50% unlocks dual blades; 100% enters rage.");

        private static string GetText(string key, string zhFallback, string enFallback)
        {
            string value = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
                return Language.ActiveCulture.Name.StartsWith("zh") ? zhFallback : enFallback;

            return value;
        }
    }
}
