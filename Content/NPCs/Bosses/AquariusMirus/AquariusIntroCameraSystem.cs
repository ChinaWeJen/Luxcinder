using Microsoft.Xna.Framework;
using Luxcinder.Functions.AuthoritySkill;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

// No retained camera lock or looping audio: removing the NPC releases the camera immediately.
public sealed class AquariusIntroCameraSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void ModifyScreenPosition()
    {
        if (Main.gameMenu || Main.LocalPlayer.dead || !Main.LocalPlayer.active || AuthoritySkillSystem.IsLocalParticipant) return;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC actor = Main.npc[i];
            if (!actor.active || actor.ModNPC is not AquariusMirus phaseBoss || !phaseBoss.IsPhaseTransition) continue;
            if (actor.target != Main.myPlayer && Vector2.DistanceSquared(Main.LocalPlayer.Center, actor.Center) > 2400f * 2400f) continue;
            Vector2 view = phaseBoss.PhaseCameraFocus - new Vector2(Main.screenWidth, Main.screenHeight) * .5f;
            Main.screenPosition = Vector2.Lerp(Main.screenPosition, view, phaseBoss.PhaseCameraWeight);
            return;
        }
        AquariusMirus nearest = null;
        float nearestDistance = 1800f * 1800f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.ModNPC is not AquariusMirus boss || !boss.IsIntroducing || !boss.HasIntroAnchor)
                continue;
            float distance = Vector2.DistanceSquared(Main.LocalPlayer.Center, boss.IntroOrigin);
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = boss;
        }
        if (nearest == null) return;

        float tick = nearest.IntroTick;
        float blend = AquariusIntroTimeline.Smooth(tick / 36f)
            * (1f - AquariusIntroTimeline.Smooth((tick - AquariusIntroTimeline.FormationEnd) /
                (AquariusIntroTimeline.Duration - AquariusIntroTimeline.FormationEnd)));
        float distanceFade = 1f - AquariusIntroTimeline.Smooth(
            (Vector2.Distance(Main.LocalPlayer.Center, nearest.IntroOrigin) - 900f) / 900f);
        // Bias upward while retaining the launch point in the lower half of the view.
        Vector2 focus = Vector2.Lerp(nearest.IntroOrigin, nearest.NPC.Center, 0.65f);
        Vector2 desired = focus - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, desired, blend * distanceFade * 0.65f);
    }
}
