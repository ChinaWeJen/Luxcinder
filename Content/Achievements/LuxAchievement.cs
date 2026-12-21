using System.Collections.Generic;
using Terraria.Achievements;
using Terraria.GameContent.Achievements;
using Terraria.ModLoader;

namespace Luxcinder.Content.Achievements;

public abstract class LuxAchievement : ModAchievement
{
    internal static bool Enabled => ModLoader.HasMod("ModAchievements");
    protected virtual AchievementCategory Category => AchievementCategory.Challenger;
    protected virtual string[] Milestones => [];
    protected virtual string Previous => null;
    private CustomFlagCondition[] _conditions;

    public sealed override bool IsLoadingEnabled(Mod mod) => Enabled;

    public override void SetStaticDefaults()
    {
        Achievement.SetCategory(Category);
        string[] milestones = Milestones;
        _conditions = new CustomFlagCondition[System.Math.Max(1, milestones.Length)];
        if (milestones.Length == 0)
            _conditions[0] = AddCondition();
        else
            for (int i = 0; i < milestones.Length; i++)
                _conditions[i] = AddCondition(milestones[i]);
    }

    public override IEnumerable<Position> GetModdedConstraints()
    {
        if (Previous != null && Mod.TryFind(Previous, out ModAchievement previous))
            yield return new After(previous);
    }

    internal virtual void Mark(byte step)
    {
        if (step < _conditions.Length)
            _conditions[step].Complete();
    }
}

public sealed class DarkSeaDomain : LuxAchievement
{
    protected override AchievementCategory Category => AchievementCategory.Explorer;
}

public sealed class OlympusLandfall : LuxAchievement
{
    protected override AchievementCategory Category => AchievementCategory.Explorer;
    protected override string Previous => nameof(DarkSeaDomain);
}

public sealed class DeepLightAwakens : LuxAchievement
{
    protected override AchievementCategory Category => AchievementCategory.Explorer;
    protected override string Previous => nameof(OlympusLandfall);
}

public sealed class ThreeBooksForRania : LuxAchievement
{
    protected override AchievementCategory Category => AchievementCategory.Collector;
    protected override string Previous => nameof(DeepLightAwakens);
    private CustomIntCondition _books;

    public override void SetStaticDefaults()
    {
        Achievement.SetCategory(Category);
        _books = AddIntCondition(3);
    }

    internal override void Mark(byte count)
    {
        if (!Achievement.IsCompleted && _books.Value != count && count <= 3)
            _books.Value = count;
    }
}

public sealed class GlimmerShelter : LuxAchievement
{
    protected override AchievementCategory Category => AchievementCategory.Collector;
    protected override string Previous => nameof(ThreeBooksForRania);
}

public sealed class EvilInvestigation : LuxAchievement
{
    protected override string Previous => nameof(GlimmerShelter);
}

public sealed class ShimmerPurification : LuxAchievement
{
    protected override string Previous => nameof(EvilInvestigation);
}

public sealed class FourCornersOfOlympus : LuxAchievement
{
    protected override AchievementCategory Category => AchievementCategory.Explorer;
    protected override string Previous => nameof(OlympusSummit);
    protected override string[] Milestones => ["WestCoast", "Snowline", "Karst", "EastCoast"];
}

public sealed class ForgedSteelCharge : LuxAchievement
{
    protected override string Previous => nameof(FourCornersOfOlympus);
}

public sealed class KnockOnSilk : LuxAchievement
{
    protected override string Previous => nameof(ForgedSteelCharge);
}

public sealed class LastNightmare : LuxAchievement
{
    protected override string Previous => nameof(KnockOnSilk);
}

public sealed class TwoSidesOfTheDark : LuxAchievement
{
    protected override string Previous => nameof(LastNightmare);
    protected override string[] Milestones => ["Nightmare", "Fang"];
}
