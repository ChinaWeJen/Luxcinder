using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Common.GlobalInstance.Items
{
    public class LuxRecipeGroup : ModSystem
    {
        public static string AnyCopperBar;
        public static string AnyGoldBar;
        public static string AnyEvilBar;
        public static string AnyEvilBow;
        public static string AnyIronAnvil;
        public override void AddRecipeGroups()
        {
            AnyCopperBar = CreateRecipeGroup(nameof(AnyCopperBar), ItemID.CopperBar,ItemID.TinBar);
            AnyGoldBar = CreateRecipeGroup(nameof(AnyGoldBar), ItemID.PlatinumBar,ItemID.GoldBar);
            AnyEvilBow = CreateRecipeGroup(nameof(AnyEvilBow), ItemID.TendonBow,ItemID.DemonBow);
            AnyEvilBar = CreateRecipeGroup(nameof(AnyEvilBar), ItemID.CrimtaneBar, ItemID.DemoniteBar);
            AnyIronAnvil = CreateRecipeGroup(nameof(AnyIronAnvil), ItemID.IronAnvil, ItemID.LeadAnvil);

        }
        public override void Unload()
        {
            AnyCopperBar = null;
            AnyGoldBar = null;
            AnyEvilBow = null;
            AnyEvilBar= null;
            AnyIronAnvil= null;
        }
        public static string CreateRecipeGroup(string name, params int[] AllItem)
        {
            Func<string> getName = () => Language.GetTextValue("LegacyMisc.37") + " " + Lang.GetItemNameValue(AllItem[0]);
            RecipeGroup rec = new RecipeGroup(getName, AllItem);
            string realName = "Lux:" + name;
            RecipeGroup.RegisterGroup(realName, rec);
            return realName;
        }
    }
}
