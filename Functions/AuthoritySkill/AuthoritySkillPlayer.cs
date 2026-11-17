using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed class AuthoritySkillPlayer : ModPlayer
{
    public override void SetControls()
    {
        AuthoritySkillSystem.SuppressConnectionItemUse(Player);
    }

    public override void PreUpdateMovement() => AuthoritySkillSystem.ConstrainParticipant(Player);
    public override void PostUpdate() => AuthoritySkillSystem.ConstrainParticipant(Player);

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot) => !AuthoritySkillSystem.IsParticipant(Player.whoAmI);
    public override bool CanBeHitByProjectile(Projectile projectile) => !AuthoritySkillSystem.IsParticipant(Player.whoAmI);
    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable)
        => AuthoritySkillSystem.IsProtectedParticipant(Player.whoAmI);

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == Terraria.ID.NetmodeID.Server && newPlayer)
            AuthoritySkillSystem.BroadcastSnapshot(toWho);
    }
}
