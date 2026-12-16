using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

public sealed class EyeballBat : ModNPC
{
    private const int FrameCount = 6;
    private const int FlyingFrameStart = 0;
    private const int FlyingFrameEnd = 2;
    private const int GroundIdleFrame = 3;
    private const int GroundMoveStart = 4;
    private const int GroundMoveEnd = 5;

    private const int FlyingLife = 30;
    private const int GroundLife = 20;
    private const float FlyingSpeed = 6f;
    private const float FlyingLerp = 0.05f;
    private const float GroundSpeed = 2.2f;
    private const float GroundLerp = 0.08f;
    private const float GroundGravity = 0.35f;
    private const float GroundMaxFall = 8f;
    private const float SeparationRadius = 64f;
    private const float SeparationStrength = 0.35f;
    private const float TurnSmoothing = 0.15f;
    private const float MaxTiltRadians = 0.6f;
    private const float ScaleMin = 0.9f;
    private const float ScaleMax = 1.05f;
    private const float ScaleSpeedMax = 8f;

    private const int StateFlying = 0;
    private const int StateGround = 1;

    private int State
    {
        get => (int)NPC.ai[0];
        set => NPC.ai[0] = value;
    }

    private int FrameCounter
    {
        get => (int)NPC.ai[1];
        set => NPC.ai[1] = value;
    }

    private int ParentLairId => (int)NPC.ai[3];

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/RottenLair/EyeballBat";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = FrameCount;
    }

    public override void SetDefaults()
    {
        NPC.width = 32;
        NPC.height = 32;
        NPC.lifeMax = FlyingLife;
        NPC.damage = 4;   // 旧 20 × 0.2；引擎会在专家/大师再 ×2/×3
        NPC.defense = 0;
        NPC.knockBackResist = 0.5f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.hide = true;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
    }

    public override void AI()
    {
        if (!HasAliveParentLair())
        {
            NPC.velocity = Vector2.Zero;
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        if (State == StateFlying)
        {
            EnsureFlyingForm();
            DoFlyingAI();
        }
        else
        {
            EnsureGroundForm();
            DoGroundAI();
        }
    }

    private bool HasAliveParentLair()
    {
        if (ParentLairId < 0 || ParentLairId >= Main.maxNPCs)
            return false;

        NPC parent = Main.npc[ParentLairId];
        return parent.active && parent.type == ModContent.NPCType<RottenLair>();
    }

    private void EnsureFlyingForm()
    {
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        if (NPC.lifeMax != FlyingLife)
            NPC.lifeMax = FlyingLife;
        if (NPC.life > NPC.lifeMax)
            NPC.life = NPC.lifeMax;
    }

    private void EnsureGroundForm()
    {
        NPC.noGravity = false;
        NPC.noTileCollide = false;
        if (NPC.lifeMax != GroundLife)
            NPC.lifeMax = GroundLife;
        if (NPC.life > NPC.lifeMax)
            NPC.life = NPC.lifeMax;
    }

    private void DoFlyingAI()
    {
        Vector2 separation = GetSeparationVector();
        if (TryGetTarget(out Player target))
        {
            Vector2 toTarget = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            Vector2 desired = toTarget * FlyingSpeed + separation;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desired, FlyingLerp);
        }
        else if (separation.LengthSquared() > 0.001f)
        {
            NPC.velocity = Vector2.Lerp(NPC.velocity, separation, FlyingLerp);
        }

        NPC.ai[2] += 0.1f;
        NPC.velocity.Y += (float)Math.Sin(NPC.ai[2]) * 0.04f;

        if (NPC.velocity.X < -0.01f)
            NPC.spriteDirection = -1;
        else if (NPC.velocity.X > 0.01f)
            NPC.spriteDirection = 1;

        UpdateRotationAndScale();
    }

    private void DoGroundAI()
    {
        Vector2 separation = GetSeparationVector();
        if (TryGetTarget(out Player target))
        {
            float dir = Math.Sign(target.Center.X - NPC.Center.X);
            float desiredX = dir * GroundSpeed + separation.X;
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, desiredX, GroundLerp);
        }
        else if (separation.LengthSquared() > 0.001f)
        {
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, separation.X, GroundLerp);
        }

        NPC.velocity.Y = Math.Min(NPC.velocity.Y + GroundGravity, GroundMaxFall);

        if (NPC.velocity.X < -0.01f)
            NPC.spriteDirection = -1;
        else if (NPC.velocity.X > 0.01f)
            NPC.spriteDirection = 1;

        UpdateRotationAndScale();
    }

    private bool TryGetTarget(out Player target)
    {
        if (!NPC.HasValidTarget)
            NPC.TargetClosest(false);

        if (!NPC.HasValidTarget || (uint)NPC.target >= Main.maxPlayers)
        {
            target = null;
            return false;
        }

        target = Main.player[NPC.target];
        return target.active && !target.dead;
    }

    public override void FindFrame(int frameHeight)
    {
        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        int frameWidth = texture.Width / FrameCount;
        int actualHeight = texture.Height;
        int frame = frameWidth > 0 ? NPC.frame.X / frameWidth : 0;

        if (State == StateFlying)
        {
            FrameCounter++;
            if (FrameCounter >= 6)
            {
                FrameCounter = 0;
                frame++;
                if (frame < FlyingFrameStart || frame > FlyingFrameEnd)
                    frame = FlyingFrameStart;
            }
        }
        else
        {
            if (Math.Abs(NPC.velocity.X) < 0.1f)
            {
                FrameCounter = 0;
                frame = GroundIdleFrame;
            }
            else
            {
                FrameCounter++;
                if (FrameCounter >= 8)
                {
                    FrameCounter = 0;
                    if (frame < GroundMoveStart || frame > GroundMoveEnd)
                        frame = GroundMoveStart;
                    else
                        frame++;
                    if (frame > GroundMoveEnd)
                        frame = GroundMoveStart;
                }
            }
        }

        NPC.frame = new Rectangle(frameWidth * frame, 0, frameWidth, actualHeight);
        SyncHitboxToFrame(frameWidth, actualHeight);
    }

    public override bool CheckDead()
    {
        if (State == StateFlying)
        {
            State = StateGround;
            NPC.lifeMax = GroundLife;
            NPC.life = NPC.lifeMax;
            NPC.ai[2] = 0f;
            FrameCounter = 0;
            NPC.netUpdate = true;
            return false;
        }

        return true;
    }

    public override void DrawBehind(int index)
    {
        Main.instance.DrawCacheNPCProjectiles.Add(index);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame.Width > 0 && NPC.frame.Height > 0
            ? NPC.frame
            : new Rectangle(0, 0, texture.Width, texture.Height);
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 pos = NPC.Center - screenPos + new Vector2(0f, NPC.gfxOffY);
        SpriteEffects effects = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        spriteBatch.Draw(texture, pos, frame, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, effects, 0f);
        return false;
    }

    private void SyncHitboxToFrame(int frameWidth, int frameHeight)
    {
        Vector2 center = NPC.Center;
        NPC.width = frameWidth;
        NPC.height = frameHeight;
        NPC.Center = center;
    }

    private Vector2 GetSeparationVector()
    {
        Vector2 sep = Vector2.Zero;
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC other = Main.npc[i];
            if (other == null || !other.active || other.type != Type || other.whoAmI == NPC.whoAmI)
                continue;

            Vector2 diff = NPC.Center - other.Center;
            float dist = diff.Length();
            if (dist <= 0.001f || dist > SeparationRadius)
                continue;

            float strength = (SeparationRadius - dist) / SeparationRadius;
            sep += diff.SafeNormalize(Vector2.UnitX) * strength;
            count++;
        }

        if (count == 0)
            return Vector2.Zero;

        sep /= count;
        return sep * SeparationStrength * FlyingSpeed;
    }

    private void UpdateRotationAndScale()
    {
        if (NPC.velocity.LengthSquared() > 0.01f)
        {
            float desired = NPC.velocity.ToRotation();
            if (NPC.spriteDirection == -1)
                desired = MathHelper.WrapAngle(desired + MathHelper.Pi);
            desired = MathHelper.Clamp(desired, -MaxTiltRadians, MaxTiltRadians);
            if (NPC.spriteDirection == -1)
                desired = MathHelper.WrapAngle(desired - MathHelper.Pi);
            NPC.rotation = Utils.AngleLerp(NPC.rotation, desired, TurnSmoothing);
        }

        float speed = NPC.velocity.Length();
        float t = MathHelper.Clamp(speed / ScaleSpeedMax, 0f, 1f);
        NPC.scale = MathHelper.Lerp(ScaleMin, ScaleMax, t);
    }
}