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
            string status = Language.GetTextValue(StatusBaseKey, erosionValue);

            if (isRaging)
                status += Language.GetTextValue(StatusRagingKey);
            else if (isDualUnlocked)
                status += Language.GetTextValue(StatusDualKey);

            return status;
        }

        internal static string GetDescription() => Language.GetTextValue(DescKey);
    }
}
