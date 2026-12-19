using System;
using Luxcinder.Content.Projectiles.Bosses;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    private bool _terrainKnown;
    private bool _wasEmbedded;
    private bool _wasAimLocked;

    private void UpdateChargeEffects()
    {
        if (Main.netMode == NetmodeID.Server || IsDying) return;
        UpdateTerrainEffects();
        bool windup = _state == AttackState.SpikeWindup;
        if (windup && _aimLocked && !_wasAimLocked)
            SoundEngine.PlaySound(SoundID.Item30 with { Pitch = 0.25f, Volume = 0.65f }, NPC.Center);
        _wasAimLocked = windup && _aimLocked;
        if (_state == AttackState.SpikeCharging && _stateTimer == 1)
            SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.30f, Volume = 0.6f }, NPC.Center);
        if (_state == AttackState.FrostOrbit && IsFrostOrbitVolleyTick(_stateTimer))
            SoundEngine.PlaySound(SoundID.Item30 with { Pitch = -0.05f, Volume = 0.5f }, NPC.Center);
        if (_state == AttackState.FrostArcDive && _stateTimer == 1)
            SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.38f, Volume = 0.55f }, NPC.Center);
        if (_state == AttackState.FrostArcDive && _stateTimer == FrostArcDiveLockTick)
            SoundEngine.PlaySound(SoundID.Item30 with { Pitch = 0.18f, Volume = 0.55f }, NPC.Center);
        if (windup && _stateTimer % 3 == 0)
        {
            float progress = ChargeReadiness;
            Vector2 radial = Main.rand.NextVector2Unit() * MathHelper.Lerp(80f, 22f, progress);
            Dust dust = Dust.NewDustPerfect(NPC.Center + radial, DustID.IceTorch,
                -radial * 0.07f, 100, new Color(155, 225, 255), 0.9f + progress * 0.5f);
            dust.noGravity = true;
        }
        if (_headContact && _stateTimer % 2 == 0)
        {
            Dust dust = Dust.NewDustPerfect(NPC.Center, DustID.IceTorch, -NPC.velocity * 0.16f,
                110, new Color(165, 230, 255), 1.1f);
            dust.noGravity = true;
        }
        if (windup || _headContact)
            Lighting.AddLight(NPC.Center, 0.18f, 0.40f, 0.62f);
    }

    private void UpdateTerrainEffects()
    {
        bool embedded = Collision.SolidCollision(NPC.Center + NPC.velocity - NPC.Size * 0.5f, NPC.width, NPC.height);
        if (_terrainKnown && embedded != _wasEmbedded)
        {
            SoundEngine.PlaySound(SoundID.Item30 with { Pitch = embedded ? -0.5f : 0.1f, Volume = 0.55f }, NPC.Center);
            for (int i = 0; i < 14; i++)
            {
                Vector2 outward = Main.rand.NextVector2Unit() * Main.rand.NextFloat(2f, 6f);
                Dust dust = Dust.NewDustPerfect(NPC.Center + NPC.velocity, i % 3 == 0 ? DustID.IceTorch : DustID.Dirt,
                    outward - NPC.velocity * 0.12f, 100, default, Main.rand.NextFloat(0.8f, 1.3f));
                dust.noGravity = i % 3 == 0;
            }
        }
        if (embedded && _stateTimer % 4 == 0)
            Dust.NewDustPerfect(NPC.Center, DustID.Dirt, -NPC.velocity * 0.18f, 110, default, 1.1f);
        _terrainKnown = true;
        _wasEmbedded = embedded;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (_state == AttackState.FrostOrbit)
            DrawFrostOrbitRing(screenPos);
        if (_state == AttackState.SpikeWindup && _chargeLength > 0f)
            DrawChargeWarning(screenPos);
        if (_state == AttackState.FrostSkyStrike
            && _stateTimer >= CurrentSkyChargeWarningStartTick
            && _stateTimer < CurrentSkyChargeStartTick)
            DrawFrostSkyChargeWarning(screenPos);
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame.Width > 0 && NPC.frame.Height > 0
            ? NPC.frame : new Rectangle(0, 0, texture.Width, texture.Height);
        Vector2 origin = frame.Size() * 0.5f;
        Color color = NPC.GetAlpha(drawColor);
        Main.EntitySpriteDraw(texture, NPC.Center - screenPos, frame, color,
            NPC.rotation, origin, NPC.scale, SpriteEffects.None);
        if (_headContact || (_state == AttackState.SpikeWindup && _aimLocked))
            Main.EntitySpriteDraw(texture, NPC.Center - screenPos, frame,
                new Color(110, 215, 255, 0) * 0.55f, NPC.rotation, origin, NPC.scale, SpriteEffects.None);
        return false;
    }

    private void DrawFrostOrbitRing(Vector2 screenPos)
    {
        if (!NPC.HasValidTarget)
            return;
        Player target = Main.player[NPC.target];
        if (target == null || !target.active || target.dead)
            return;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;

        float radius = GetFrostOrbitRadius(_stateTimer);
        Vector2 center = _frostOrbitCenter - screenPos;
        int untilVolley = GetFrostOrbitTicksUntilNextVolley(_stateTimer);
        float charge = untilVolley <= 30 ? 1f - untilVolley / 30f : 0f;
        float pulse = 0.6f + 0.22f * MathF.Sin(_stateTimer * 0.16f);
        Color color = new Color(100, 200, 255, 0) * ((0.22f + 0.48f * charge) * pulse);
        const int dashes = 48;
        float step = MathHelper.TwoPi / dashes;
        for (int i = 0; i < dashes; i++)
        {
            float angle = i * step + _stateTimer * 0.004f * _orbitDirection;
            Vector2 outward = angle.ToRotationVector2();
            Vector2 tangent = new Vector2(-outward.Y, outward.X);
            float halfLength = radius * step * 0.28f;
            Vector2 from = center + outward * radius - tangent * halfLength;
            Main.EntitySpriteDraw(pixel, from, new Rectangle(0, 0, 1, 1), color,
                angle + MathHelper.PiOver2, new Vector2(0f, 0.5f),
                new Vector2(halfLength * 2f, 1.6f + 1.2f * charge), SpriteEffects.None);
        }
    }

    private void DrawFrostSkyChargeWarning(Vector2 screenPos)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;
        int elapsed = Math.Clamp(_stateTimer - CurrentSkyChargeWarningStartTick, 0, FrostSkyChargeWarningTicks - 1);
        float progress = MathHelper.Clamp((elapsed + 1f) / FrostSkyChargeWarningTicks, 0f, 1f);
        float flash = FrostWormIceSpike.WarningFlashIntensity(elapsed);
        float brightness = (0.55f + 0.45f * progress) * (0.25f + 0.75f * flash);
        Vector2 start = _skyChargeStart - screenPos;
        Vector2 toAim = _skyChargeAimTarget - _skyChargeStart;
        float distanceToAim = toAim.Length();
        float directionAngle = distanceToAim > 0.001f
            ? toAim.ToRotation()
            : MathHelper.Pi;
        // DoGChargeGate: the beam starts at the fixed portal and rotates toward Destination,
        // extending past the predicted point so the dodge line stays readable off-screen.
        float lineLength = MathF.Max(64f, distanceToAim + 3200f);
        Vector2 origin = new Vector2(0f, 0.5f);
        // Same three-layer DoG-style warning line as FrostWormIceSpike.
        Color glow = new Color(70, 165, 255, 0) * (brightness * 0.45f);
        Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), glow, directionAngle, origin,
            new Vector2(lineLength, 5f + 3f * flash), SpriteEffects.None);
        Color middle = new Color(150, 226, 255, 0) * (brightness * 0.85f);
        Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), middle, directionAngle, origin,
            new Vector2(lineLength, 1.6f + 1.2f * flash), SpriteEffects.None);
        Color core = new Color(240, 252, 255, 0) * (brightness * (0.55f + 0.45f * flash));
        Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), core, directionAngle, origin,
            new Vector2(lineLength, 0.9f + 0.6f * flash), SpriteEffects.None);
    }

    private void DrawChargeWarning(Vector2 screenPos)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 start = (_aimLocked ? _chargeOrigin : _stagingPoint) - screenPos;
        Vector2 direction = _chargeDirection;
        float progress = ChargeReadiness;
        float angle = direction.ToRotation();
        Color color = new Color(100, 208, 255, 0) * (_aimLocked ? 0.68f : 0.25f);
        if (_aimLocked)
        {
            Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), color * 0.12f, angle,
                new Vector2(0f, 0.5f), new Vector2(_chargeLength, NPC.width), SpriteEffects.None);
            Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), color, angle,
                new Vector2(0f, 0.5f), new Vector2(_chargeLength, 2f + progress), SpriteEffects.None);
        }
        else
        {
            for (float distance = 0f; distance < _chargeLength; distance += 52f)
                Main.EntitySpriteDraw(pixel, start + direction * distance, new Rectangle(0, 0, 1, 1), color, angle,
                    new Vector2(0f, 0.5f), new Vector2(Math.Min(26f, _chargeLength - distance), 1.5f), SpriteEffects.None);
        }
        float radius = MathHelper.Lerp(62f, 23f, progress);
        for (int i = 0; i < 24; i++)
        {
            float a = i * MathHelper.TwoPi / 24f;
            float b = (i + 1) * MathHelper.TwoPi / 24f;
            Vector2 from = NPC.Center - screenPos + a.ToRotationVector2() * radius;
            Vector2 edge = (b.ToRotationVector2() - a.ToRotationVector2()) * radius;
            Main.EntitySpriteDraw(pixel, from, new Rectangle(0, 0, 1, 1), color, edge.ToRotation(),
                Vector2.Zero, new Vector2(edge.Length(), 2f), SpriteEffects.None);
        }
    }

    private float ChargeReadiness => _aimLocked
        ? 0.75f + 0.25f * MathHelper.Clamp(_lockedAimTicks / (float)_profile.LockTicks, 0f, 1f)
        : 0.75f * MathHelper.Clamp(_stateTimer / (float)(_profile.WindupTicks - _profile.LockTicks), 0f, 1f);
}
