#nullable enable
using Luxcinder.Functions.Defs;
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.LinkedEntities;

public class FleshIchorBubble : ModNPC
{
    private const int BubbleSizeTiles = 4;
    private const float BubbleSizePx = BubbleSizeTiles * 16f;
    private const float BubbleRadiusPx = BubbleSizePx * 0.5f;

    public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/CarnageGloves";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.CantTakeLunchMoney[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.ImmuneToAllBuffs[Type] = true;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = (int)BubbleSizePx;
        NPC.height = (int)BubbleSizePx;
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

    public override void FindFrame(int frameHeight)
    {
        NPC.frame = Terraria.GameContent.TextureAssets.Npc[Type].Value.Frame();
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D tex = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        Rectangle frame = tex.Bounds;

        Vector2 origin = frame.Size() * 0.5f;
        Vector2 pos = NPC.Center - screenPos;

        Color baseColor = NPC.GetAlpha(drawColor);
        float scale = BubbleSizePx / MathF.Max(1f, MathF.Max(frame.Width, frame.Height));

        spriteBatch.Draw(tex, pos, frame, baseColor, NPC.rotation, origin, scale, SpriteEffects.None, 0f);
        return false;
    }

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

        // 贴图口径：左下->右上这条对角线是“朝向”，右上为正面朝向玩家。
        if (to.LengthSquared() > 0.001f)
            NPC.rotation = to.ToRotation() + MathHelper.PiOver4;
        NPC.alpha = 40;

        if (Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Blood, Alpha: 140);
            d.noGravity = true;
            d.velocity *= 0.2f;
            d.scale = Main.rand.NextFloat(0.80f, 1.15f);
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
            BubbleRadiusPx,
            ichorSec
        );
    }
}
