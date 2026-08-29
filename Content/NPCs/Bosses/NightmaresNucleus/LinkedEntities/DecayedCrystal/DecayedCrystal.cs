using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

public sealed class DecayedCrystal : ModNPC
{
    private const int FrameCount = 63;
    private const int FloatFrameEnd = 58;
    private const int RiseStartFrame = 59;
    private const int FrameTicks = 6; // 中等速度
    private const float FloatAmplitudeY = 10f;
    private const float FloatAmplitudeX = 4f;
    private const float FloatSpeedY = 0.04f;
    private const float FloatSpeedX = 0.03f;
    private const float RiseMinSpeed = 0.3f;
    private const float RiseMaxSpeed = 80f;
    private const int RiseRampTicks = 240;
    private const float RiseAccelMultiplier = 1.8f;
    private const float OffscreenExtra = 300f;

    private int _frameCounter;
    private int _frame;
    private float _floatTimer;
    private bool _anchored;

    private Vector2 AnchorPosition
    {
        get => new Vector2(NPC.ai[0], NPC.ai[1]);
        set
        {
            NPC.ai[0] = value.X;
            NPC.ai[1] = value.Y;
        }
    }

    private float RiseTimer
    {
        get => NPC.ai[2];
        set => NPC.ai[2] = value;
    }

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DecayedCrystal/DecayedCrystalAppears";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    public override void SetDefaults()
    {
        NPC.width = 64;
        NPC.height = 64;
        NPC.lifeMax = 180000;
        NPC.damage = 0;
        NPC.defense = 500;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
    }

    public override void AI()
    {
        if (!_anchored)
        {
            AnchorPosition = NPC.Center;
            _anchored = true;
            NPC.netUpdate = true;
        }

        bool rising = RiseTimer > 0f || _frame >= RiseStartFrame;
        if (rising && RiseTimer <= 0f)
        {
            RiseTimer = 1f;
            NPC.netUpdate = true;
        }

        if (!rising)
            DoFloat();
        else
            DoRise();
    }

    private void DoFloat()
    {
        NPC.velocity = Vector2.Zero;
        _floatTimer += 1f;
        float offsetY = (float)Math.Sin(_floatTimer * FloatSpeedY) * FloatAmplitudeY;
        float offsetX = (float)Math.Sin(_floatTimer * FloatSpeedX) * FloatAmplitudeX;
        NPC.Center = AnchorPosition + new Vector2(offsetX, offsetY);
    }

    private void DoRise()
    {
        RiseTimer += 1f;
        float t = MathHelper.Clamp((RiseTimer / RiseRampTicks) * RiseAccelMultiplier, 0f, 1f);
        float speed = MathHelper.Lerp(RiseMinSpeed, RiseMaxSpeed, t);
        NPC.velocity = new Vector2(0f, -speed);

        if (ShouldDespawn())
        {
            NPC.active = false;
            NPC.netUpdate = true;
        }
    }

    private bool ShouldDespawn()
    {
        if (Main.netMode != NetmodeID.Server)
        {
            return NPC.Center.Y < Main.screenPosition.Y - OffscreenExtra;
        }

        return NPC.position.Y + NPC.height < -1000f;
    }

    public override void FindFrame(int frameHeight)
    {
        _frameCounter++;
        if (_frameCounter >= FrameTicks)
        {
            _frameCounter = 0;
            if (_frame < FrameCount - 1)
                _frame++;
        }

        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        int frameWidth = texture.Width / FrameCount;
        NPC.frame = new Rectangle(frameWidth * _frame, 0, frameWidth, texture.Height);
        SyncHitboxToFrame(frameWidth, texture.Height);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        int frameWidth = texture.Width / FrameCount;
        Rectangle frame = NPC.frame;
        if (frame.Width <= 0 || frame.Width >= texture.Width)
            frame = new Rectangle(0, 0, frameWidth, texture.Height);
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 pos = NPC.Center - screenPos + new Vector2(0f, NPC.gfxOffY);
        spriteBatch.Draw(texture, pos, frame, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, SpriteEffects.None, 0f);
        return false;
    }

    private void SyncHitboxToFrame(int frameWidth, int frameHeight)
    {
        Vector2 center = NPC.Center;
        NPC.width = frameWidth;
        NPC.height = frameHeight;
        NPC.Center = center;
    }
}
