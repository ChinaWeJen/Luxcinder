using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    /// <summary>2-3 曼陀罗发射后坐：往发射方向的反侧弹一下再回位（纯视觉，客户端按同步的时间戳算）。</summary>
    private Vector2 GetMandalaRecoilOffset()
    {
        if (_mandalaRecoilStart < 0 || _mandalaRecoilDir == 0)
            return Vector2.Zero;

        int since = (int)Main.GameUpdateCount - _mandalaRecoilStart;
        if (since < 0 || since >= MandalaRecoilTicks)
            return Vector2.Zero;

        float t = since / (float)MandalaRecoilTicks;
        float amount = MathF.Sin(t * MathF.PI) * MandalaRecoilPixels;
        return new Vector2(-_mandalaRecoilDir * amount, 0f);
    }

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

        if (_awakeningStarted && !_awakeningComplete && _awakeningTicks <= AwakeningShriekTicks)
        {
            float decay = 1f - _awakeningTicks / (float)AwakeningShriekTicks;
            offset += MathF.Sin(_awakeningTicks * 1.1f) * 5f * decay;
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
        DrawInfiniteNightmareFog(spriteBatch, foreground: false);

        bool laserVisualActive = IsEyeAwake && IsLaserVisualActive;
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
        Vector2 deathBodyOffset = GetDeathBodyDrawOffset();
        Vector2 deathEyeOffset = GetDeathEyeDrawOffset();
        Vector2 castRecoilOffset = GetMandalaRecoilOffset();
        Vector2 drawPos = NPC.Center - screenPos + new Vector2(BossDrawOffsetX, BossDrawOffsetY + heartbeatOffsetY) + deathBodyOffset + castRecoilOffset;
        Texture2D underTexture = ModContent.Request<Texture2D>(UnderLayerTexturePath).Value;
        Vector2 underOrigin = new Vector2(underTexture.Width, underTexture.Height) * 0.5f;
        Vector2 underPos = NPC.Center - screenPos + new Vector2(UnderLayerOffsetX, UnderLayerOffsetY + heartbeatOffsetY) + deathBodyOffset + castRecoilOffset;
        Texture2D eyeBallTexture = ModContent.Request<Texture2D>(EyeBallTexturePath).Value;
        Vector2 eyeBallOrigin = new Vector2(eyeBallTexture.Width, eyeBallTexture.Height) * 0.5f;
        Vector2 eyeBallPos = NPC.Center - screenPos + new Vector2(BossDrawOffsetX + EyeBallBaseOffsetX, BossDrawOffsetY + EyeBallBaseOffsetY + heartbeatOffsetY) + EyeBallOffset + deathEyeOffset + castRecoilOffset;

        bool useFullPupil = _pupilFullActive;
        bool useSnipePupil = _pupilSnipeActive && !useFullPupil;
        bool useWormholePupil = useFullPupil || useSnipePupil;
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
        else
        {
            pupilOrigin = new Vector2(pupilTexture.Width, pupilTexture.Height) * 0.5f;
        }
        Vector2 pupilPos = NPC.Center - screenPos + new Vector2(BossDrawOffsetX + PupilBaseOffsetX, BossDrawOffsetY + PupilBaseOffsetY + heartbeatOffsetY) + PupilOffset - deathEyeOffset * 1.35f + castRecoilOffset;

        spriteBatch.Draw(underTexture, underPos, null, NPC.GetAlpha(drawColor), NPC.rotation, underOrigin, UnderLayerScale * NPC.scale, effects, 0f);
        if (!_deathEyesDetached)
        {
            spriteBatch.Draw(eyeBallTexture, eyeBallPos, null, NPC.GetAlpha(drawColor), NPC.rotation, eyeBallOrigin, NPC.scale, effects, 0f);
            if (_pupilEmergence > 0f)
            {
                float pupilScale = NPC.scale;
                Color pupilColor = NPC.GetAlpha(drawColor);
                if (_pupilEmergence < 1f)
                {
                    float eased = MathHelper.SmoothStep(0f, 1f, _pupilEmergence);
                    pupilColor *= MathHelper.Clamp(_pupilEmergence * 12f, 0f, 1f);
                    pupilPos += new Vector2(0f, (1f - eased) * -PupilSlideInDistance);
                }
                spriteBatch.Draw(pupilTexture, pupilPos, pupilSource, pupilColor, NPC.rotation, pupilOrigin, pupilScale, effects, 0f);
            }
        }
        else
        {
            int ticksAfter = _deathSequenceTimer - DeathEyesDetachTick;
            if (ticksAfter >= 0 && ticksAfter < 15)
            {
                float fade = 1f - ticksAfter / 15f;
                Color eyeFade = NPC.GetAlpha(drawColor) * fade;
                spriteBatch.Draw(eyeBallTexture, eyeBallPos, null, eyeFade, NPC.rotation, eyeBallOrigin, NPC.scale * (1f - ticksAfter * 0.02f), effects, 0f);
                if (_pupilEmergence > 0f)
                    spriteBatch.Draw(pupilTexture, pupilPos, pupilSource, eyeFade, NPC.rotation, pupilOrigin, NPC.scale * (1f - ticksAfter * 0.02f), effects, 0f);
            }
        }
        spriteBatch.Draw(texture, drawPos, sourceRect, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, effects, 0f);

        if (!_blinkEyeOpened)
        {
            Texture2D blinkTexture = ModContent.Request<Texture2D>(BlinkEyeTexturePath).Value;
            int blinkFrameWidth = blinkTexture.Width / BlinkEyeFrameCount;
            int blinkFrame = Math.Clamp(_blinkEyeFrame, 0, BlinkEyeFrameCount - 1);
            Vector2 blinkPos = drawPos;
            Vector2 blinkOrigin = new Vector2(blinkFrameWidth, blinkTexture.Height) * 0.5f;
            Rectangle blinkRect = new Rectangle(blinkFrame * blinkFrameWidth, 0, blinkFrameWidth, blinkTexture.Height);
            spriteBatch.Draw(blinkTexture, blinkPos, blinkRect, NPC.GetAlpha(drawColor), NPC.rotation, blinkOrigin, NPC.scale, effects, 0f);
        }

        DrawInfiniteNightmareFog(spriteBatch, foreground: true);
        return false;
    }
}
