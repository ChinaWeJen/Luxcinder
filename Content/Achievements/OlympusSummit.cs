using Luxcinder.Content.World.OlympusRange;
using Terraria;
using Terraria.Achievements;
using Terraria.GameContent.Achievements;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Achievements;

public sealed class OlympusSummit : ModAchievement
{
    private CustomFlagCondition _reachedSummit;

    public override System.Collections.Generic.IEnumerable<Position> GetModdedConstraints()
    {
        yield return new After(ModContent.GetInstance<ShimmerPurification>());
    }

    public override bool IsLoadingEnabled(Mod mod) => ModLoader.HasMod("ModAchievements");

    public override void SetStaticDefaults()
    {
        Achievement.SetCategory(AchievementCategory.Explorer);
        _reachedSummit = AddCondition();
    }

    internal void CheckPlayer(Player player)
    {
        if (Achievement.IsCompleted || player.dead || player.ghost || player.velocity.Y != 0f)
            return;

        if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX) ||
            !OlympusRangeWorldSystem.TryGetVerticalBounds(out int peakY, out _))
            return;

        // The saved crest height comes from the generated mountain profile. Check the
        // ground under the player's feet and allow one row for the edge of the crest.
        int floorY = (int)((player.Bottom.Y + 2f) / 16f);
        if (floorY < peakY || floorY > peakY + 1)
            return;

        int left = Math.Max(startX, (int)((player.Left.X + 1f) / 16f));
        int right = Math.Min(endX, (int)((player.Right.X - 1f) / 16f));
        for (int x = left; x <= right; x++)
        {
            if (!WorldGen.SolidOrSlopedTile(x, floorY))
                continue;

            _reachedSummit.Complete();
            return;
        }
    }
}

internal sealed class OlympusSummitPlayer : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ && ModLoader.HasMod("ModAchievements");

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
            ModContent.GetInstance<OlympusSummit>().CheckPlayer(Player);
    }
}
