#nullable enable
using Luxcinder.Common.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.RuinsBuilding;

public sealed class RuinsRestorationVisualSystem : ModSystem
{
    public override void PostUpdateWorld()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        foreach (RuinsSiteId id in System.Enum.GetValues<RuinsSiteId>())
        {
            if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site) ||
                site.Phase is RuinsRestorationPhase.RewardAvailable or RuinsRestorationPhase.RewardClaimed)
            {
                continue;
            }

            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
            Vector2 position = GetRewardDrawPosition(info, site);
            float reveal = GetRevealProgress(site);
            Vector3 color = Vector3.Lerp(new Vector3(0.12f, 0.08f, 0.16f), new Vector3(0.34f, 0.25f, 0.46f), reveal);
            Lighting.AddLight(position, color * 0.45f);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        DrawBoundRewards();
    }

    private static void DrawBoundRewards()
    {
        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);
        try
        {
            foreach (RuinsSiteId id in System.Enum.GetValues<RuinsSiteId>())
            {
                if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site) ||
                    site.Phase is RuinsRestorationPhase.RewardAvailable or RuinsRestorationPhase.RewardClaimed)
                {
                    continue;
                }

                DrawBoundReward(RuinsBuildingShared.GetInfo(id), site);
            }
        }
        finally
        {
            Main.spriteBatch.End();
        }

        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.Additive,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);
        try
        {
            foreach (RuinsSiteId id in System.Enum.GetValues<RuinsSiteId>())
            {
                if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site) ||
                    site.Phase is RuinsRestorationPhase.RewardAvailable or RuinsRestorationPhase.RewardClaimed)
                {
                    continue;
                }

                DrawRewardGlow(RuinsBuildingShared.GetInfo(id), site);
            }
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    private static void DrawBoundReward(RuinsSiteInfo info, RuinsSiteState site)
    {
        if (site.Phase == RuinsRestorationPhase.Locked)
            return;

        Texture2D texture = TextureAssets.Item[info.RewardItemType].Value;
        Rectangle frame = Main.itemAnimations[info.RewardItemType]?.GetFrame(texture) ?? texture.Frame();
        Vector2 position = GetRewardDrawPosition(info, site) - Main.screenPosition;
        if (!Main.drawToScreen)
            position += new Vector2(Main.offScreenRange);
        Vector2 origin = frame.Size() * 0.5f;
        float reveal = GetRevealProgress(site);

        Main.spriteBatch.Draw(texture, position, frame, Color.Black, 0f, origin, 1f, SpriteEffects.None, 0f);
        if (site.Phase == RuinsRestorationPhase.Restoring && site.Timer >= RuinsRestorationWorldSystem.BuildingRevealTicks)
        {
            float rewardProgress = MathHelper.Clamp(
                (site.Timer - RuinsRestorationWorldSystem.BuildingRevealTicks) /
                (float)(RuinsRestorationWorldSystem.RewardReleaseTicks - RuinsRestorationWorldSystem.BuildingRevealTicks),
                0f, 1f);
            Main.spriteBatch.Draw(texture, position, frame, Color.White * rewardProgress, 0f, origin, 1f, SpriteEffects.None, 0f);
        }
    }

    private static void DrawRewardGlow(RuinsSiteInfo info, RuinsSiteState site)
    {
        if (site.Phase == RuinsRestorationPhase.Locked ||
            (site.Phase == RuinsRestorationPhase.Restoring && site.Timer < RuinsRestorationWorldSystem.BuildingRevealTicks))
            return;

        float reveal = GetRevealProgress(site);
        RuinsRewardGlow.Draw(
            Main.spriteBatch,
            GetRewardDrawPosition(info, site),
            MathHelper.Lerp(0.32f, 0.85f, reveal),
            Color.Lerp(new Color(58, 42, 72), new Color(205, 178, 238), reveal),
            Color.Lerp(new Color(35, 28, 45), Color.White, reveal));
    }

    private static Vector2 GetRewardDrawPosition(RuinsSiteInfo info, RuinsSiteState site)
    {
        Vector2 position = RuinsBuildingShared.GetRewardWorldPosition(site.TopLeft, info);
        float time = Main.GlobalTimeWrappedHourly;
        if (site.Phase == RuinsRestorationPhase.Locked)
            return position + new Vector2(0f, System.MathF.Sin(time * 2.1f + (int)info.Id) * 1.5f);

        if (site.Timer < RuinsRestorationWorldSystem.BuildingRevealTicks)
            return position;
        if (site.Timer < RuinsRestorationWorldSystem.RewardShakeEndTicks)
        {
            float shakeProgress = (site.Timer - RuinsRestorationWorldSystem.BuildingRevealTicks) /
                (float)(RuinsRestorationWorldSystem.RewardShakeEndTicks - RuinsRestorationWorldSystem.BuildingRevealTicks);
            float shake = System.MathF.Sin(site.Timer * 1.75f) * MathHelper.Lerp(1.8f, 0.35f, shakeProgress);
            return position + new Vector2(shake, 0f);
        }

        float riseProgress = (site.Timer - RuinsRestorationWorldSystem.RewardShakeEndTicks) /
            (float)(RuinsRestorationWorldSystem.RewardReleaseTicks - RuinsRestorationWorldSystem.RewardShakeEndTicks);
        riseProgress = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(riseProgress, 0f, 1f));
        return position - new Vector2(0f, riseProgress * 12f);
    }

    private static float GetRevealProgress(RuinsSiteState site)
    {
        if (site.Phase == RuinsRestorationPhase.Locked)
            return 0f;
        return MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(site.Timer / (float)RuinsRestorationWorldSystem.BuildingRevealTicks, 0f, 1f));
    }
}
