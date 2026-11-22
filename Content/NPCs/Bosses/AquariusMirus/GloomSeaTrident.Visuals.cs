using System;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class GloomSeaTrident
{
    private int _lastVisualTick = -1;
    private TridentState _lastVisualState = TridentState.Emerging;
    private bool _slamImpactVisualPlayed;
    private int _lastEmbeddedVisualTick = -1;

    private void UpdateEmergenceVisuals()
    {
        if (Main.dedServ || (int)Clock <= _lastVisualTick) return;
        int tick = (int)Clock;
        if (tick < GloomSeaTridentTimeline.RiseEnd && tick % 5 == 0)
        {
            ScreenShakeSystem.ShakeAt(_ground, 1.6f, 1500f);
            StoneBurst(_ground, 3, 2.5f);
        }
        if (_lastVisualTick < GloomSeaTridentTimeline.RiseEnd && tick >= GloomSeaTridentTimeline.RiseEnd)
        {
            ScreenShakeSystem.ShakeAt(_ground, 6f, 1800f);
            StoneBurst(_ground, 18, 4f);
            SoundEngine.PlaySound(SoundID.Dig with { Pitch = -.35f }, _ground);
        }
        if (tick >= GloomSeaTridentTimeline.RetreatEnd && tick < GloomSeaTridentTimeline.ImpactTick && tick % 3 == 0)
            ScreenShakeSystem.ShakeAt(_ground, 2.5f, 1800f);
        if (_lastVisualTick < GloomSeaTridentTimeline.ImpactTick && tick >= GloomSeaTridentTimeline.ImpactTick)
        {
            ScreenShakeSystem.ShakeAt(_ground, 13f, 2200f);
            StoneBurst(_ground, 55, 8f);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -.5f, Volume = .7f }, _ground);
        }
        _lastVisualTick = tick;
    }

    private void UpdateAttackVisuals()
    {
        if (Main.dedServ) return;
        if (_lastVisualState != State)
        {
            _lastEmbeddedVisualTick = -1;
            if (State == TridentState.Dashing) SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -.3f }, NPC.Center);
            if (State == TridentState.Embedded && _grounded)
            {
                Vector2 tip = NPC.Center + _aim * 142f;
                ScreenShakeSystem.ShakeAt(tip, 7f, 1500f);
                StoneBurst(tip, 24, 5f);
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = -.3f }, tip);
            }
            if (State == TridentState.PlantedRemnant)
            {
                Vector2 tip = _phaseOrigin + _aim * GloomSeaTridentTimeline.TipOffset;
                StoneBurst(tip, 22, 4f);
                ScreenShakeSystem.ShakeAt(tip, 5f, 1400f);
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = -.4f }, tip);
            }
            if (State == TridentState.Sweeping)
            {
                _slamImpactVisualPlayed = Clock >= GloomSeaTridentTimeline.SlamImpactTick;
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -.6f }, NPC.Center);
            }
            _lastVisualState = State;
        }
        if (State == TridentState.Embedded && _grounded)
        {
            int tick = (int)Clock;
            Vector2 surface = _phaseOrigin + _aim * GloomSeaTridentTimeline.TipOffset;
            if (tick >= GloomSeaTridentTimeline.EmbeddedHoldEnd && tick < GloomSeaTridentTimeline.PulloutStart)
                ScreenShakeSystem.ShakeAt(surface, 2f, 1200f);
            if (_lastEmbeddedVisualTick < GloomSeaTridentTimeline.PulloutStart && tick >= GloomSeaTridentTimeline.PulloutStart)
            {
                StoneBurst(surface, 18, 4f);
                ScreenShakeSystem.ShakeAt(surface, 5f, 1400f);
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = -.2f }, surface);
            }
            _lastEmbeddedVisualTick = tick;
        }
        if (State == TridentState.Sweeping && Clock >= GloomSeaTridentTimeline.SlamImpactTick && !_slamImpactVisualPlayed)
        {
            _slamImpactVisualPlayed = true;
            ScreenShakeSystem.ShakeAt(_sweepTarget, 10f, 1800f);
            StoneBurst(_sweepTarget, 35, 6f);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -.6f, Volume = .65f }, _sweepTarget);
        }
        Lighting.AddLight(NPC.Center, new Vector3(.12f, .3f, .4f) * NPC.Opacity);
    }

    private static void StoneBurst(Vector2 position, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = new(Main.rand.NextFloat(-speed, speed), Main.rand.NextFloat(-speed, -.8f));
            Dust dust = Dust.NewDustPerfect(position + new Vector2(Main.rand.NextFloat(-42f, 42f), -4f), DustID.Stone, velocity, 0, default, Main.rand.NextFloat(.8f, 1.6f));
            dust.noGravity = false;
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!_initialized) return false;
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Color color = drawColor * NPC.Opacity;
        if (State == TridentState.Emerging && Clock < GloomSeaTridentTimeline.BreakEnd)
        {
            // Crop the buried section rather than showing the sprite through ruin tiles.
            Vector2 top = NPC.Center - new Vector2(0f, GloomSeaTridentTimeline.Length * .5f);
            int visible = Math.Clamp((int)(_ground.Y - top.Y), 0, texture.Height);
            if (visible > 0) spriteBatch.Draw(texture, top - screenPos, new Rectangle(0, 0, texture.Width, visible),
                color, 0f, new Vector2(texture.Width * .5f, 0f), 1f, SpriteEffects.None, 0f);
            return false;
        }

        Vector2 origin = texture.Size() * .5f;
        // Draw the body once with ordinary premultiplied alpha. Alpha-zero tinted
        // duplicates add RGB over the background and create detached bright edges.
        spriteBatch.Draw(texture, NPC.Center - screenPos, null, color, NPC.rotation, origin, 1f, SpriteEffects.None, 0f);
        TridentShaderRenderer.DrawNpc(spriteBatch, NPC, State, Clock, _aim, _sweepTarget,
            _phaseOrigin, _attackTarget, _attackHome, _slamSide, screenPos);
        return false;
    }
}