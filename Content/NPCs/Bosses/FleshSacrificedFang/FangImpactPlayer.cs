using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Apply a successful dash's directional impulse after vanilla finishes assigning knockback.</summary>
public sealed class FangImpactPlayer : ModPlayer
{
    private bool pending;
    private int sourceNpc;
    private Vector2 impulse;

    internal void Queue(int npc, Vector2 velocity)
    {
        pending = true; sourceNpc = npc; impulse = velocity;
    }

    public override void ResetEffects() => pending = false;

    public override void PostHurt(Player.HurtInfo info)
    {
        if (!pending || info.DamageSource.SourceNPCIndex != sourceNpc) return;
        pending = false;
        if (!Player.dead && !Player.noKnockback && info.Knockback > 0f) Player.velocity = impulse;
    }
}
