using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;

public sealed class SolarChariotA : ModNPC
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.SolarChariot;
    private const float HoverAngularSpeed = 0.035f;
    private const float HorizontalHoverRadius = 2.5f;
    private const float VerticalHoverRadius = 8f;

    private ref float HoverPhase => ref NPC.ai[0];
    private ref float AnchorX => ref NPC.ai[1];
    private ref float AnchorY => ref NPC.ai[2];
    private ref float IsInitialized => ref NPC.ai[3];

    private bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.TrailCacheLength[Type] = 5;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 80;
        NPC.height = 80;
        NPC.damage = 0;
        NPC.defense = 100;
        NPC.lifeMax = 20;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.value = 0f;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (IsAuthority)
            InitializeHover();
    }

    public override void AI()
    {
        if (IsInitialized == 0f)
        {
            if (IsAuthority)
                InitializeHover();

            NPC.velocity = Vector2.Zero;
            return;
        }

        RefreshTarget();

        HoverPhase += HoverAngularSpeed;
        if (HoverPhase >= MathHelper.TwoPi)
            HoverPhase -= MathHelper.TwoPi;

        Vector2 hoverOffset = new(
            MathF.Cos(HoverPhase) * HorizontalHoverRadius,
            MathF.Sin(HoverPhase) * VerticalHoverRadius);

        NPC.Center = new Vector2(AnchorX, AnchorY) + hoverOffset;
        NPC.velocity = Vector2.Zero;

        if (Main.netMode != NetmodeID.Server)
            UpdateVisualEffects();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void OnKill()
    {
        if (!IsAuthority)
            return;

        int bossType = ModContent.NPCType<SolarChariot>();
        if (NPC.AnyNPCs(bossType))
            return;

        NPC chariot = NPC.NewNPCDirect(
            NPC.GetSource_Death(),
            (int)NPC.Center.X,
            (int)NPC.Center.Y,
            bossType);
        chariot.netUpdate = true;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureCache.Get(Texture);
        Vector2 drawOrigin = texture.Size() * 0.5f;
        Main.EntitySpriteDraw(
            texture,
            NPC.Center - screenPos,
            null,
            Color.White,
            NPC.rotation,
            drawOrigin,
            NPC.scale,
            SpriteEffects.None,
            0f);
        return false;
    }

    private void InitializeHover()
    {
        HoverPhase = Main.rand.NextFloat(MathHelper.TwoPi);
        AnchorX = NPC.Center.X;
        AnchorY = NPC.Center.Y;
        IsInitialized = 1f;
        NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;
    }

    private void RefreshTarget()
    {
        if (IsAuthority && !NPC.HasValidTarget)
            NPC.TargetClosest(faceTarget: false);

        if (!NPC.HasValidTarget)
            return;

        Player target = Main.player[NPC.target];
        if (!target.active || target.dead)
            return;

        NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.spriteDirection = NPC.direction;
    }

    private void UpdateVisualEffects()
    {
        Lighting.AddLight(NPC.Center, 1f, 0.9f, 0.1f);

        if (!Main.rand.NextBool(8))
            return;

        Vector2 dustPosition = new(
            NPC.position.X + Main.rand.NextFloat(NPC.width),
            NPC.Bottom.Y);
        Dust dust = Dust.NewDustPerfect(
            dustPosition,
            DustID.GoldFlame,
            new Vector2(0f, Main.rand.NextFloat(1f, 3f)),
            Scale: 1.5f);
        dust.noGravity = true;
    }
}
