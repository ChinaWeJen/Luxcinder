using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed class AquariusLaserFence : ModProjectile
{
    private int _waitingForOwner;
    public override string Texture => "Terraria/Images/MagicPixel";
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;
    private AquariusMirus Owner
    {
        get
        {
            int id = (int)Projectile.ai[0] - 1;
            return (uint)id < Main.maxNPCs && Main.npc[id].active && Main.npc[id].ModNPC is AquariusMirus boss
                && boss.IsLaserFenceActive && boss.FenceSerial == (int)Projectile.ai[1] ? boss : null;
        }
    }
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.hostile = true; Projectile.tileCollide = false; Projectile.ignoreWater = true;
        Projectile.penetrate = -1; Projectile.timeLeft = 600; Projectile.netImportant = true;
        // All edges are one projectile and share the ordinary player immunity slot.
        CooldownSlot = ImmunityCooldownID.General;
    }
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        AquariusMirus boss = Owner;
        if (boss == null)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient || ++_waitingForOwner > 60) Projectile.Kill();
            return;
        }
        _waitingForOwner = 0;
        Projectile.Center = boss.NPC.Center;
        Projectile.timeLeft = 120;
    }
    public override bool? CanDamage()
    {
        AquariusMirus boss = Owner;
        if (boss == null || boss.FenceReturning) return false;
        for (int edge = 0; edge < 6; edge++)
            if (LaserFenceRules.BeamActive(boss.FenceRoundTick, edge, boss.FenceFast)) return true;
        return false;
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        AquariusMirus boss = Owner;
        if (boss == null || boss.FenceReturning) return false;
        for (int edge = 0; edge < 6; edge++)
        {
            if (!LaserFenceRules.BeamActive(boss.FenceRoundTick, edge, boss.FenceFast)
                || !boss.TryGetFenceEdge(edge, out Vector2 from, out Vector2 to)) continue;
            float distance = 0;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), from, to, LaserFenceRules.HitWidth, ref distance)) return true;
        }
        return false;
    }
    public override bool PreDraw(ref Color lightColor) => false;
}
