using Luxcinder.Content.Players;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs;

public abstract class RottingFearBase : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        int stacks = RottingFearPlayer.GetStacks(Main.LocalPlayer);
        if (stacks < 0)
            stacks = 0;
        if (stacks > 6)
            stacks = 6;

        tip = BuildTip(stacks);
    }

    private static string BuildTip(int stacks)
    {
        const string root = "Mods.Luxcinder.Buffs.RottingFear.";
        string effect = stacks switch
        {
            <= 0 => "None",
            <= 3 => "Slow",
            <= 5 => "Weakened",
            _ => "Detonation",
        };
        return Language.GetTextValue(root + "StackTooltip", stacks, Language.GetTextValue(root + "Current." + effect));
    }
}

public sealed class RottingFearLow : RottingFearBase
{
    public override string Texture => "Luxcinder/Content/Buffs/RottingFear/RottingFear1";
}

public sealed class RottingFearMid : RottingFearBase
{
    public override string Texture => "Luxcinder/Content/Buffs/RottingFear/RottingFear2";
}

public sealed class RottingFearHigh : RottingFearBase
{
    public override string Texture => "Luxcinder/Content/Buffs/RottingFear/RottingFear3";
}

internal static class RottingFearBuffTypes
{
    public static int Low => ModContent.BuffType<RottingFearLow>();
    public static int Mid => ModContent.BuffType<RottingFearMid>();
    public static int High => ModContent.BuffType<RottingFearHigh>();

    public static int[] All => new[] { Low, Mid, High };
}

