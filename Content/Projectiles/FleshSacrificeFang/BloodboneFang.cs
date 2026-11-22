using Luxcinder.Content.Buffs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

public sealed class BloodboneFang : ModProjectile
{
    public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/Bloodfang";

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.minion = true;
        Projectile.netImportant = true;
        Projectile.minionSlots = 1f;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 30;
    }

    public override bool MinionContactDamage() => true;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        int buff = ModContent.BuffType<BloodboneFangBuff>();
        if (!owner.active || owner.dead || !owner.HasBuff(buff))
        {
            if (owner.dead) owner.ClearBuff(buff);
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;

        if (Projectile.owner == Main.myPlayer)
        {
            if (Vector2.DistanceSquared(Projectile.Center, owner.Center) > 1600f * 1600f)
            {
                Projectile.Center = owner.Center;
                Projectile.velocity = Vector2.Zero;
                Projectile.netUpdate = true;
            }

            int targetIndex = FindTarget(owner);
            if (Projectile.ai[0] != targetIndex + 1)
            {
                Projectile.ai[0] = targetIndex + 1;
                Projectile.netUpdate = true;
            }
        }

        int index = (int)Projectile.ai[0] - 1;
        NPC target = index >= 0 && index < Main.maxNPCs && Main.npc[index].CanBeChasedBy()
            ? Main.npc[index] : null;
        Projectile.friendly = target != null;
        Vector2 destination = target?.Center ?? owner.Center + new Vector2(
            -owner.direction * (40f + Projectile.minionPos * 24f), -48f);
        Vector2 offset = destination - Projectile.Center;
        float speed = target != null ? 10f : 8f;
        Vector2 desired = offset.SafeNormalize(Vector2.Zero) * MathHelper.Min(speed, offset.Length() * 0.12f);
        Projectile.velocity = (Projectile.velocity * 14f + desired) / 15f;
        if (Projectile.velocity.LengthSquared() > 0.1f)
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
    }

    private int FindTarget(Player owner)
    {
        if (owner.HasMinionAttackTargetNPC)
        {
            int designated = owner.MinionAttackTargetNPC;
            if (designated >= 0 && designated < Main.maxNPCs && IsTargetInRange(Main.npc[designated], owner))
                return designated;
        }

        int result = -1;
        float nearest = 700f * 700f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            float distance = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distance < nearest && IsTargetInRange(npc, owner))
            {
                result = i;
                nearest = distance;
            }
        }
        return result;
    }

    private bool IsTargetInRange(NPC npc, Player owner)
        => npc.CanBeChasedBy() && Vector2.DistanceSquared(npc.Center, owner.Center) < 1000f * 1000f
            && Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height,
                npc.position, npc.width, npc.height);
}
