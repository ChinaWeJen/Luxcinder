#nullable enable
using Luxcinder.Functions.Defs;
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public class FleshIchorBubble : ModNPC
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.GoldenShowerFriendly;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.CantTakeLunchMoney[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.ImmuneToAllBuffs[Type] = true;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 20;
        NPC.height = 20;
        NPC.damage = 0;
        NPC.defense = 0;
        NPC.lifeMax = Main.masterMode ? 90 : Main.expertMode ? 75 : 60;
        NPC.knockBackResist = 0.4f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.Item14;
        NPC.value = 0;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override bool CheckActive() => false;

    public override void AI()
    {
        int ownerIndex = (int)NPC.ai[0];
        if (ownerIndex < 0 || ownerIndex >= Main.maxNPCs)
        {
            NPC.active = false;
            return;
        }

        NPC owner = Main.npc[ownerIndex];
        if (!owner.active)
        {
            NPC.active = false;
            return;
        }

        Player target = Main.player[owner.target];
        if (!target.active || target.dead)
        {
            NPC.TargetClosest(faceTarget: false);
            target = Main.player[NPC.target];
        }

        FleshSacrificedFangBubblesDef bubbles = new();
        if (FleshSacrificedFangBossDefStore.TryGet(Mod, out FleshSacrificedFangBossDefFile? def, out _) && def != null)
            bubbles = def.Bubbles ?? bubbles;

        Vector2 to = target.Center - NPC.Center;
        float dist = to.Length();
        float desiredSpeed = MathHelper.Clamp(dist * bubbles.SpeedFactor, bubbles.MinSpeed, bubbles.MaxSpeed);
        Vector2 desiredVel = dist < 0.001f ? Vector2.Zero : to * (desiredSpeed / dist);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.08f);

        NPC.rotation = NPC.velocity.ToRotation() + MathHelper.PiOver2;
        NPC.alpha = 40;

        if (Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.IchorTorch);
            d.noGravity = true;
            d.velocity *= 0.2f;
        }
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        FleshSacrificedFangBubblesDef bubbles = new();
        if (FleshSacrificedFangBossDefStore.TryGet(Mod, out FleshSacrificedFangBossDefFile? def, out _) && def != null)
            bubbles = def.Bubbles ?? bubbles;

        if (!bubbles.Enabled || bubbles.ExplosionDamage <= 0)
            return;

        float radiusPx = bubbles.ExplosionRadiusTiles * 16f;
        int damage = bubbles.ExplosionDamage;
        int ichorSec = bubbles.IchorBuffSeconds;

        Projectile.NewProjectile(
            NPC.GetSource_Death(),
            NPC.Center,
            Vector2.Zero,
            ModContent.ProjectileType<FleshIchorBubbleExplosion>(),
            damage,
            2f,
            Main.myPlayer,
            radiusPx,
            ichorSec
        );
    }
}
