using System.Text;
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
        if (stacks > 10)
            stacks = 10;

        tip = BuildTip(stacks);
    }

    private static string BuildTip(int stacks)
    {
        bool zh = Language.ActiveCulture.Name.StartsWith("zh");
        if (zh)
            return BuildTipZh(stacks);

        return BuildTipEn(stacks);
    }

    private static string BuildTipZh(int stacks)
    {
        string current = stacks switch
        {
            <= 0 => "当前：无效果",
            <= 3 => "当前：移速-5%",
            <= 5 => "当前：伤害-10%",
            _ => "当前：即将引爆"
        };

        var sb = new StringBuilder();
        sb.Append($"层数：{stacks}/10\n");
        sb.Append($"{current}\n");
        sb.Append("1-3层：移速-5%\n");
        sb.Append("4-5层：伤害-10%\n");
        sb.Append("6-9层：即将引爆\n");
        sb.Append("10层：在激光起点召唤噩梦虫并造成20真实伤害，随后清零\n");
        sb.Append("激光命中刷新20秒，时间到清零");
        return sb.ToString();
    }

    private static string BuildTipEn(int stacks)
    {
        string current = stacks switch
        {
            <= 0 => "Current: none",
            <= 3 => "Current: -5% move speed",
            <= 5 => "Current: -10% damage",
            _ => "Current: nearing detonation"
        };

        var sb = new StringBuilder();
        sb.Append($"Stacks: {stacks}/10\n");
        sb.Append($"{current}\n");
        sb.Append("1-3: -5% move speed\n");
        sb.Append("4-5: -10% damage\n");
        sb.Append("6-9: nearing detonation\n");
        sb.Append("10: spawns a Nightmare Grasp at the laser origin and deals 20 true damage, then clears\n");
        sb.Append("Laser hits refresh 20s, expires clears stacks");
        return sb.ToString();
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

