using System;
using System.IO;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private Vector2 _introOrigin;
    private Vector2 _introApex;
    private bool _introAnchorReady;
    private int _lastIntroVisualTick = -1;

    // ai[0] is the authority-skill schedule; ai[1] is the formation clock.
    // ai[2] is the intro clock; ai[3]: 0 awaiting anchor, 1 intro, 2 combat, 3 retreat.
    internal bool IsIntroducing => NPC.ai[3] < 2f;
    internal bool CanStartAuthoritySkill => NPC.ai[3] == 2f && !IsLaserFenceActive && !IsLaserLockActive && !IsSideLaserActive;
    internal bool HasIntroAnchor => _introAnchorReady;
    internal float IntroTick => NPC.ai[2];
    internal Vector2 IntroOrigin => _introOrigin;

    public override void OnSpawn(IEntitySource source) => BeginIntro(NPC.Center);

    /// <summary>Call immediately after spawning to bind the entrance to a ruin's world-space opening.</summary>
    public void BeginIntro(Vector2 ruinOrigin, float ruinWidth = 640f, float ruinHeight = 360f)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !float.IsFinite(ruinOrigin.X) || !float.IsFinite(ruinOrigin.Y))
            return;

        _introOrigin = new Vector2(Math.Clamp(ruinOrigin.X, 320f, Main.maxTilesX * 16f - 320f),
            Math.Clamp(ruinOrigin.Y, 160f, Main.maxTilesY * 16f - 160f));
        _ruinWidth = Math.Clamp(ruinWidth, 64f, 8000f);
        _ruinHeight = Math.Clamp(ruinHeight, 64f, 4000f);
        _introApex = FindIntroApex(_introOrigin);
        _introAnchorReady = true;
        _lastIntroVisualTick = -1;
        NPC.ai[2] = 0f;
        NPC.ai[3] = 1f;
        NPC.Center = _introOrigin;
        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = true;
        NPC.noTileCollide = true;
        NPC.netUpdate = true;
    }

    private Vector2 FindIntroApex(Vector2 origin)
    {
        // Test the full body at the destination; do not turn tile collision back on inside a ceiling.
        for (int step = 0; step <= 24; step++)
        {
            Vector2 candidate = origin - new Vector2(0f, 360f + step * 16f);
            if (candidate.Y < 100f) break;
            if (!Collision.SolidCollision(candidate - NPC.Size * 0.5f, NPC.width, NPC.height))
                return candidate;
        }
        return new Vector2(origin.X, Math.Max(100f, origin.Y - 360f));
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_introAnchorReady);
        writer.Write(_introOrigin.X);
        writer.Write(_introOrigin.Y);
        writer.Write(_introApex.X);
        writer.Write(_introApex.Y);
        WriteHitDialogue(writer);
        writer.Write(_tridentSummoned);
        WritePhaseTransition(writer);
        WriteFenceState(writer);
        WriteAttackCycle(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        bool wasReady = _introAnchorReady;
        _introAnchorReady = reader.ReadBoolean();
        _introOrigin = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _introApex = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        ReadHitDialogue(reader);
        _tridentSummoned = reader.ReadBoolean();
        ReadPhaseTransition(reader);
        ReadFenceState(reader);
        ReadAttackCycle(reader);
        // Joining clients start at the current pose, without replaying past sound/impact events.
        if (!wasReady) _lastIntroVisualTick = (int)IntroTick;
    }

    private bool UpdateIntro()
    {
        if (!IsIntroducing) return false;
        NPC.dontTakeDamage = true;
        NPC.noTileCollide = true;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = 0f;
        if (!_introAnchorReady) return true;

        NPC.Center = AquariusIntroTimeline.BodyPosition(IntroTick, _introOrigin, _introApex);
        UpdateIntroVisuals();
        UpdatePillarFormation();

        if (IntroTick < AquariusIntroTimeline.Duration)
            NPC.ai[2]++;
        else if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.ai[3] = 2f;
            NPC.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && (int)IntroTick % 30 == 0)
            NPC.netUpdate = true;
        return true;
    }

    private void UpdateIntroVisuals()
    {
        if (Main.dedServ) return;
        int tick = (int)IntroTick;
        if (tick <= _lastIntroVisualTick) return;

        if (tick < AquariusIntroTimeline.ChargeEnd)
        {
            float charge = tick / (float)AquariusIntroTimeline.ChargeEnd;
            if (tick % 3 == 0)
            {
                Vector2 position = _introOrigin + Main.rand.NextVector2CircularEdge(60f, 36f);
                Dust dust = Dust.NewDustPerfect(position, DustID.Water,
                    (_introOrigin - position) * (0.035f + charge * 0.045f), 100,
                    new Color(90, 210, 235), 0.9f + charge * 0.4f);
                dust.noGravity = true;
            }
            if (tick % 12 == 0) ScreenShakeSystem.ShakeAt(_introOrigin, charge * 2f, 1600f);
            if (_lastIntroVisualTick < 0)
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.55f, Pitch = -0.6f }, _introOrigin);
        }

        if (_lastIntroVisualTick < AquariusIntroTimeline.ChargeEnd && tick >= AquariusIntroTimeline.ChargeEnd)
        {
            SoundEngine.PlaySound(AquariusMirusSounds.Shockwave with { Volume = 0.7f }, _introOrigin);
            ScreenShakeSystem.ShakeAt(_introOrigin, 9f, 1800f);
            EmitRuinBurst(_introOrigin, 32);
        }
        for (int slot = 0; slot < PillarCount; slot++)
        {
            int launch = AquariusIntroTimeline.LaunchTick(slot);
            if (_lastIntroVisualTick < launch && tick >= launch)
            {
                Vector2 start = AquariusIntroTimeline.PillarStart(slot, _introOrigin);
                SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.45f, Pitch = -0.25f + slot * 0.08f }, start);
                ScreenShakeSystem.ShakeAt(start, 3.5f, 1600f);
                EmitRuinBurst(start, 14);
            }
            int arrival = launch + AquariusIntroTimeline.PillarFlightTicks;
            if (_lastIntroVisualTick < arrival && tick >= arrival)
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.5f, Pitch = -0.5f },
                    NPC.Center + FloatingStonePillar.GetFormationOffset(slot));
        }
        if (tick >= AquariusIntroTimeline.ChargeEnd && tick < AquariusIntroTimeline.RiseEnd && tick % 2 == 0)
        {
            Dust dust = Dust.NewDustPerfect(NPC.Center + Main.rand.NextVector2Circular(24f, 24f),
                DustID.Water, new Vector2(0f, 2f), 100, default, 1.3f);
            dust.noGravity = true;
        }
        Lighting.AddLight(NPC.Center, 0.12f, 0.35f, 0.42f);
        _lastIntroVisualTick = tick;
    }

    private static void EmitRuinBurst(Vector2 position, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = new(Main.rand.NextFloat(-5f, 5f), Main.rand.NextFloat(-7f, -2f));
            Dust.NewDustPerfect(position + Main.rand.NextVector2Circular(32f, 10f),
                i % 3 == 0 ? DustID.Stone : DustID.Water, velocity, 80, default, 1.2f);
        }
    }

    private Vector2 BlendIntroCombatTarget(Vector2 combatTarget)
    {
        if (!_introAnchorReady || IntroTick >= AquariusIntroTimeline.Duration + 60) return combatTarget;
        // Keep the transition on the synchronized clock, including for late joiners.
        NPC.ai[2]++;
        float blend = AquariusIntroTimeline.Smooth((IntroTick - AquariusIntroTimeline.Duration) / 60f);
        return Vector2.Lerp(_introApex, combatTarget, blend);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (IsPhaseTransition) DrawPhaseBlackSmoke(spriteBatch, screenPos);
        if (IsLaserFenceActive) LaserFenceRenderer.Draw(spriteBatch, this, screenPos);
        DrawPuzzleMarks(spriteBatch, screenPos);
        if (IsSideLaserActive) DrawSideLaser(spriteBatch, screenPos);
        if (IsLaserLockActive)
        {
            DrawLaserLockPreview(spriteBatch, screenPos);
            DrawLaserLockBody(spriteBatch, screenPos, drawColor);
            return false;
        }
        if (!IsIntroducing) return true;
        if (!_introAnchorReady || NPC.IsABestiaryIconDummy) return NPC.IsABestiaryIconDummy;
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame;
        if (frame.Width == 0 || frame.Height == 0) frame = texture.Bounds;
        Vector2 scale = new(NPC.scale);
        if (IntroTick < AquariusIntroTimeline.ChargeEnd)
        {
            float charge = AquariusIntroTimeline.Smooth(IntroTick / AquariusIntroTimeline.ChargeEnd);
            scale *= new Vector2(1f + charge * 0.1f, 1f - charge * 0.15f);
        }
        else if (IntroTick < AquariusIntroTimeline.RiseEnd)
        {
            float stretch = 1f - AquariusIntroTimeline.Smooth((IntroTick - AquariusIntroTimeline.ChargeEnd) / 30f);
            scale *= new Vector2(1f - stretch * 0.08f, 1f + stretch * 0.15f);
            for (int i = 4; i >= 1; i--)
            {
                Vector2 old = AquariusIntroTimeline.BodyPosition(Math.Max(AquariusIntroTimeline.ChargeEnd, IntroTick - i * 2), _introOrigin, _introApex);
                DrawEmergingSprite(spriteBatch, texture, frame, old, screenPos,
                    new Color(50, 160, 200, 0) * (0.1f * (5 - i)), 0f, scale,
                    _introOrigin.Y + 12f, SpriteEffects.None);
            }
        }
        DrawEmergingSprite(spriteBatch, texture, frame, NPC.Center, screenPos,
            Color.Lerp(drawColor, Color.White, 0.35f) * NPC.Opacity, 0f, scale,
            _introOrigin.Y + 12f, NPC.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        return false;
    }

    internal static void DrawEmergingSprite(SpriteBatch batch, Texture2D texture, Rectangle frame,
        Vector2 center, Vector2 screenPos, Color color, float rotation, Vector2 scale, float groundY, SpriteEffects effects)
    {
        Vector2 origin = frame.Size() * 0.5f;
        int visibleHeight = Math.Clamp((int)((groundY - center.Y) / scale.Y + origin.Y), 0, frame.Height);
        if (visibleHeight == 0) return;
        frame.Height = visibleHeight;
        batch.Draw(texture, center - screenPos, frame, color, rotation, origin, scale, effects, 0f);
    }
}
