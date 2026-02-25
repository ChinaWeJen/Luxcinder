using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private static int _manualDevourerDrawFrame = -1;

    private float GetHeartbeatOffsetY()
    {
        int t = (int)(Main.GameUpdateCount % HeartbeatCycleTicks);
        float offset = 0f;

        if (t < HeartbeatPrimaryTicks)
        {
            float p = t / (float)HeartbeatPrimaryTicks;
            offset += (float)Math.Sin(p * Math.PI) * HeartbeatAmplitude;
        }

        if (t >= HeartbeatSecondaryStart && t < HeartbeatSecondaryStart + HeartbeatSecondaryTicks)
        {
            float p = (t - HeartbeatSecondaryStart) / (float)HeartbeatSecondaryTicks;
            offset += (float)Math.Sin(p * Math.PI) * HeartbeatSecondaryAmplitude;
        }

        return offset;
    }

    public override void FindFrame(int frameHeight)
    {
        if (NPC.frame.Width != FrameWidth || NPC.frame.Height != FrameHeight)
        {
            NPC.frame = new Rectangle(0, 0, FrameWidth, FrameHeight);
        }

        NPC.frameCounter++;
        if (NPC.frameCounter >= FrameTicks)
        {
            NPC.frameCounter = 0;
            int frame = NPC.frame.X / FrameWidth;
            frame = (frame + 1) % FrameCount;
            NPC.frame = new Rectangle(frame * FrameWidth, 0, FrameWidth, FrameHeight);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        NightmaresNucleusGrasp.DrawManualGrasps();
        NightmareLaserTelegraph.DrawManualTelegraphs();
        NightmareLaserBeam.DrawManualLasers();
        bool laserVisualActive = IsLaserVisualActive;
        bool useReviveBase = !laserVisualActive && !_reviveEyeOpened;
        Texture2D texture = laserVisualActive
            ? ModContent.Request<Texture2D>(LaserAttackTexturePath).Value
            : (useReviveBase
                ? ModContent.Request<Texture2D>(ReviveEyeTexturePath).Value
                : TextureAssets.Npc[Type].Value);
        SpriteEffects effects = NPC.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Rectangle sourceRect;
        Vector2 origin;
        if (laserVisualActive)
        {
            int frameWidth = texture.Width / LaserAttackFrameCount;
            int frame = (_laserAnimCounter / LaserAttackFrameTicks) % LaserAttackFrameCount;
            sourceRect = new Rectangle(frameWidth * frame, 0, frameWidth, texture.Height);
            origin = new Vector2(frameWidth, texture.Height) * 0.5f;
        }
        else if (useReviveBase)
        {
            int frameWidth = texture.Width / ReviveEyeFrameCount;
            int frame = Math.Clamp(_reviveEyeFrame, 0, ReviveEyeFrameCount - 1);
            sourceRect = new Rectangle(frameWidth * frame, 0, frameWidth, texture.Height);
            origin = new Vector2(frameWidth, texture.Height) * 0.5f;
        }
        else
        {
            sourceRect = NPC.frame;
            origin = new Vector2(NPC.frame.Width, NPC.frame.Height) * 0.5f;
        }
        float heartbeatOffsetY = GetHeartbeatOffsetY();
        Vector2 drawPos = NPC.Center - screenPos + new Vector2(DrawOffsetX, DrawOffsetY + heartbeatOffsetY);
        Texture2D underTexture = ModContent.Request<Texture2D>(UnderLayerTexturePath).Value;
        Vector2 underOrigin = new Vector2(underTexture.Width, underTexture.Height) * 0.5f;
        Vector2 underPos = NPC.Center - screenPos + new Vector2(UnderLayerOffsetX, UnderLayerOffsetY + heartbeatOffsetY);
        Texture2D eyeBallTexture = ModContent.Request<Texture2D>(EyeBallTexturePath).Value;
        Vector2 eyeBallOrigin = new Vector2(eyeBallTexture.Width, eyeBallTexture.Height) * 0.5f;
        Vector2 eyeBallPos = NPC.Center - screenPos + new Vector2(DrawOffsetX + EyeBallBaseOffsetX, DrawOffsetY + EyeBallBaseOffsetY + heartbeatOffsetY) + EyeBallOffset;
        bool useFullPupil = _pupilFullActive;
        bool useSnipePupil = _pupilSnipeActive && !useFullPupil;
        bool useWormholePupil = useFullPupil || useSnipePupil || UseWormholePupil;
        Texture2D pupilTexture = ModContent.Request<Texture2D>(
            useWormholePupil ? WormholePupilTexturePath : PupilTexturePath).Value;
        Rectangle? pupilSource = null;
        Vector2 pupilOrigin;
        if (useFullPupil && WormholePupilFrameCount > 0)
        {
            int frameWidth = pupilTexture.Width / WormholePupilFrameCount;
            int frame = Math.Clamp(_pupilFullFrame, 0, WormholePupilFrameCount - 1);
            pupilSource = new Rectangle(frameWidth * frame, 0, frameWidth, pupilTexture.Height);
            pupilOrigin = new Vector2(frameWidth, pupilTexture.Height) * 0.5f;
        }
        else if (useSnipePupil && WormholePupilSnipeFrameCount > 0)
        {
            int frameWidth = pupilTexture.Width / WormholePupilSnipeFrameCount;
            int seqIndex = Math.Clamp(_pupilSnipeFrameIndex, 0, WormholePupilSnipeSequence.Length - 1);
            int frame = Math.Clamp(WormholePupilSnipeSequence[seqIndex], 0, WormholePupilSnipeFrameCount - 1);
            pupilSource = new Rectangle(frameWidth * frame, 0, frameWidth, pupilTexture.Height);
            pupilOrigin = new Vector2(frameWidth, pupilTexture.Height) * 0.5f;
        }
        else if (UseWormholePupil && WormholePupilFrameCount > 0)
        {
            int frameWidth = pupilTexture.Width / WormholePupilFrameCount;
            int frame = (int)(Main.GameUpdateCount / WormholePupilFrameTicks) % WormholePupilFrameCount;
            pupilSource = new Rectangle(frameWidth * frame, 0, frameWidth, pupilTexture.Height);
            pupilOrigin = new Vector2(frameWidth, pupilTexture.Height) * 0.5f;
        }
        else
        {
            pupilOrigin = new Vector2(pupilTexture.Width, pupilTexture.Height) * 0.5f;
        }
        Vector2 pupilPos = NPC.Center - screenPos + new Vector2(DrawOffsetX + PupilBaseOffsetX, DrawOffsetY + PupilBaseOffsetY + heartbeatOffsetY) + PupilOffset;
        spriteBatch.Draw(underTexture, underPos, null, NPC.GetAlpha(drawColor), NPC.rotation, underOrigin, UnderLayerScale * NPC.scale, effects, 0f);
        spriteBatch.Draw(eyeBallTexture, eyeBallPos, null, NPC.GetAlpha(drawColor), NPC.rotation, eyeBallOrigin, NPC.scale, effects, 0f);
        spriteBatch.Draw(pupilTexture, pupilPos, pupilSource, NPC.GetAlpha(drawColor), NPC.rotation, pupilOrigin, NPC.scale, effects, 0f);
        spriteBatch.Draw(texture, drawPos, sourceRect, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, effects, 0f);

        if (!_blinkEyeOpened)
        {
            Texture2D blinkTexture = ModContent.Request<Texture2D>(BlinkEyeTexturePath).Value;
            int blinkFrameWidth = blinkTexture.Width / BlinkEyeFrameCount;
            int blinkFrame = Math.Clamp(_blinkEyeFrame, 0, BlinkEyeFrameCount - 1);
            Rectangle blinkRect = new Rectangle(blinkFrameWidth * blinkFrame, 0, blinkFrameWidth, blinkTexture.Height);
            Vector2 blinkOrigin = new Vector2(blinkFrameWidth, blinkTexture.Height) * 0.5f;
            spriteBatch.Draw(blinkTexture, drawPos, blinkRect, NPC.GetAlpha(drawColor), NPC.rotation, blinkOrigin, NPC.scale, effects, 0f);
        }
        DrawManualDevourers(spriteBatch);
        return false;
    }

    private static void DrawManualDevourers(SpriteBatch spriteBatch)
    {
        int frame = (int)Main.GameUpdateCount;
        if (_manualDevourerDrawFrame == frame)
            return;

        _manualDevourerDrawFrame = frame;
        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[NPCID.EaterofSouls].Value;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != NPCID.EaterofSouls)
                continue;

            var devourer = npc.GetGlobalNPC<EaterOfSoulsGrowGlobalNPC>();
            if (!devourer.SpawnedByNucleus || !devourer.CastActive)
                continue;

            Rectangle frameRect = npc.frame.Width > 0 && npc.frame.Height > 0
                ? npc.frame
                : new Rectangle(0, 0, texture.Width, texture.Height);
            Vector2 origin = frameRect.Size() * 0.5f;
            Vector2 pos = npc.Center - Main.screenPosition + new Vector2(0f, npc.gfxOffY);
            SpriteEffects effects = npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Color lightColor = Lighting.GetColor((int)(npc.Center.X / 16f), (int)(npc.Center.Y / 16f));
            spriteBatch.Draw(texture, pos, frameRect, npc.GetAlpha(lightColor), npc.rotation, origin, npc.scale, effects, 0f);
        }
    }
}
