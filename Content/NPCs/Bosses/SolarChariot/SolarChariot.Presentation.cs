using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot;

public sealed partial class SolarChariot
{
    private readonly DampedSpring2D _recoil = new(0.055f, 0.8f, Vector2.Zero);
    private ChariotState _visualState;
    private int _visualPattern = -1;
    private int _shotMask;
    private int _visualPhase = 1;
    private bool _presentationInitialized;

    private Vector2 GetMuzzle(bool central, int index)
        => NPC.Center + (central ? new Vector2(0f, 62f)
            : new Vector2(index % 2 == 0 ? -205f : 205f, 32f)).RotatedBy(NPC.rotation);

    private void UpdatePresentation()
    {
        // Mark each shot once per attack, including corrections that skip or rewind event ticks.
        int pattern = (int)PatternCounter;
        if (State == ChariotState.Barrage)
        {
            if (_visualPattern != pattern || _visualState != State)
            {
                _visualPattern = pattern;
                _shotMask = 0;
            }
            for (int shot = 0; shot < (_phase >= 3 ? 3 : 2); shot++)
            {
                int bit = 1 << shot;
                if (StateTimer < 1f + shot * 18f || (_shotMask & bit) != 0) continue;
                _shotMask |= bit;
                if (_presentationInitialized) PresentShot(shot == 0);
            }
        }
        if (_presentationInitialized && _visualPhase < _phase)
        {
            for (int i = 0; i < 24; i++)
            {
                Vector2 offset = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 24f);
                Dust dust = Dust.NewDustPerfect(NPC.Center + offset * 110f, DustID.GoldFlame,
                    offset * 4f, 90, default, 1.3f);
                dust.noGravity = true;
            }
        }
        _presentationInitialized = true;
        _visualState = State;
        _visualPhase = _phase;
        _recoil.Update(Vector2.Zero, 1f);

        if ((int)_motionClock % (State == ChariotState.Ram ? 2 : 5) == 0)
        {
            float thrust = MathHelper.Clamp(_flight.Acceleration.Length() + NPC.velocity.Length() / 30f, 0.15f, 1.7f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 engine = NPC.Center + new Vector2(side * 245f, 5f).RotatedBy(NPC.rotation);
                Vector2 exhaust = -_flight.Acceleration * 3f - NPC.velocity * 0.12f;
                Dust dust = Dust.NewDustPerfect(engine, DustID.GoldFlame,
                    exhaust + Main.rand.NextVector2Circular(0.8f, 0.8f), 100, default, 0.8f + thrust * 0.5f);
                dust.noGravity = true;
            }
        }
    }

    private void PresentShot(bool central)
    {
        _recoil.AddVelocityImpulse(new Vector2(0f, central ? -1.1f : -0.6f));
        PlayBarrageShot(central);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = texture.Frame(1, 1, 0, 0);
        Vector2 origin = frame.Size() * 0.5f;
        const float scale = 1.0f;
        float alpha = NPC.Opacity;
        Vector2 offset = PhysicsMotion2D.ClampMagnitude(_recoil.Position, 3f);
        Vector2 center = NPC.Center + offset - screenPos;

        if (State == ChariotState.RamWindup && _ramLocked)
            DrawRamTelegraph(screenPos);
        if (State == ChariotState.BarrageWindup)
        {
            float charge = MathHelper.Clamp(StateTimer / BarrageWindupDuration, 0f, 1f);
            DrawChargePoint(GetMuzzle(true, 0) - screenPos, charge);
            DrawChargePoint(GetMuzzle(false, 0) - screenPos, charge * 0.8f);
            DrawChargePoint(GetMuzzle(false, 1) - screenPos, charge * 0.8f);
        }

        if (State == ChariotState.Arrival || State == ChariotState.Ram)
        {
            int count = State == ChariotState.Arrival ? 7 : 4;
            for (int i = count; i >= 1; i--)
            {
                Vector2 old = NPC.oldPos[Math.Min(i, NPC.oldPos.Length - 1)];
                if (old == Vector2.Zero || Vector2.DistanceSquared(old + NPC.Size * 0.5f, NPC.Center) > 500f * 500f) continue;
                float trailAlpha = alpha * (1f - i / (float)(count + 1)) * 0.18f;
                Main.EntitySpriteDraw(texture, old + NPC.Size * 0.5f - screenPos, frame,
                    new Color(255, 160, 42, 0) * trailAlpha, NPC.rotation, origin, scale, SpriteEffects.None);
            }
        }
        Main.EntitySpriteDraw(texture, center, frame, drawColor * alpha,
            NPC.rotation, origin, scale, SpriteEffects.None);
        float glow = (_contactEnabled ? 0.13f : 0.035f) + MathHelper.Clamp(_flight.Acceleration.Length() * 0.025f, 0f, 0.04f);
        Main.EntitySpriteDraw(texture, center, frame, new Color(255, 180, 50, 0) * (glow * alpha),
            NPC.rotation, origin, scale, SpriteEffects.None);
        return false;
    }

    private void DrawRamTelegraph(Vector2 screenPos)
    {
        Vector2 direction = new(_ramDirectionX, _ramDirectionY);
        Vector2 normal = new(-direction.Y, direction.X);
        float halfWidth = 0f, front = 0f;
        Vector2 x = Vector2.UnitX.RotatedBy(NPC.rotation), y = Vector2.UnitY.RotatedBy(NPC.rotation);
        for (int part = 0; part < ChariotHull.Count; part++)
        {
            Vector2 half = ChariotHull.HalfSize(part);
            float projection = MathF.Abs(Vector2.Dot(ChariotHull.LocalCenter(part).RotatedBy(NPC.rotation), normal))
                + half.X * MathF.Abs(Vector2.Dot(x, normal)) + half.Y * MathF.Abs(Vector2.Dot(y, normal));
            halfWidth = Math.Max(halfWidth, projection);
            float ahead = Vector2.Dot(ChariotHull.LocalCenter(part).RotatedBy(NPC.rotation), direction)
                + half.X * MathF.Abs(Vector2.Dot(x, direction)) + half.Y * MathF.Abs(Vector2.Dot(y, direction));
            front = Math.Max(front, ahead);
        }
        halfWidth += 20f;
        float length = Math.Max(0f, Vector2.Dot(_ramAimPoint - NPC.Center, direction));
        Vector2 start = NPC.Center - screenPos, end = start + direction * (length + front + 30f);
        float charge = MathHelper.Clamp((StateTimer - RamLockTick) / (RamWindupDuration - RamLockTick), 0f, 1f);
        Color color = new Color(255, 165, 50, 0) * (0.3f + charge * 0.45f);
        DrawLine(start, end, color * 0.06f, halfWidth * 2f);
        DrawLine(start + normal * halfWidth, end + normal * halfWidth, color, 2f);
        DrawLine(start - normal * halfWidth, end - normal * halfWidth, color, 2f);
        DrawLine(start, end, color * 0.6f, 1f);
    }

    private static void DrawChargePoint(Vector2 position, float charge)
    {
        float radius = 4f + charge * 8f;
        Color color = new Color(255, 200, 80, 0) * charge;
        DrawLine(position - Vector2.UnitX * radius, position + Vector2.UnitX * radius, color, 2f);
        DrawLine(position - Vector2.UnitY * radius, position + Vector2.UnitY * radius, color, 2f);
    }

    private static void DrawLine(Vector2 start, Vector2 end, Color color, float width)
    {
        Vector2 delta = end - start;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), color, delta.ToRotation(),
            new Vector2(0f, 0.5f), new Vector2(delta.Length(), width), SpriteEffects.None);
    }
}
