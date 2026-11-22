using System;
using System.IO;
using Luxcinder.Functions.AuthoritySkill;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private float _ruinWidth = 640f, _ruinHeight = 360f;
    private bool _phaseTransitionStarted;
    private int _phaseTick, _phaseVisualTick = -1;
    private Vector2 _phaseFrom, _phaseReturnFrom, _phaseReturnTarget;
    internal bool IsPhaseTransition => NPC.ai[3] == 4f;
    internal float PhaseCameraWeight => AquariusPhaseTimeline.CameraWeight(_phaseTick);
    internal Vector2 PhaseCameraFocus => Vector2.Lerp(NPC.Center, IntroOrigin - new Vector2(0f, _ruinHeight * .35f), .35f);

    private bool UpdatePhaseTransition(Player target)
    {
        if (!IsPhaseTransition)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || _phaseTransitionStarted || !CanStartAuthoritySkill
                || NPC.life <= 0 || (long)NPC.life * 100 > (long)NPC.lifeMax * 60 || AuthoritySkillSystem.IsActive || (FindOwnedTrident()?.BlocksNextRitual ?? false)) return false;
            _phaseTransitionStarted = true;
            _phaseFrom = NPC.Center;
            _phaseTick = 0;
            _phaseVisualTick = -1;
            NPC.ai[3] = 4f;
            NPC.netUpdate = true;
        }

        NPC.velocity = Vector2.Zero;
        NPC.noTileCollide = true;
        NPC.dontTakeDamage = true;
        NPC.rotation *= .9f;
        Vector2 hover = AquariusPhaseTimeline.RuinHover(IntroOrigin, _ruinHeight);
        if (_phaseTick < AquariusPhaseTimeline.Arrival)
            NPC.Center = Vector2.Lerp(_phaseFrom, hover, AquariusPhaseTimeline.Smooth(_phaseTick / (float)AquariusPhaseTimeline.Arrival));
        else if (_phaseTick < AquariusPhaseTimeline.ReturnStart)
            NPC.Center = hover;
        else
        {
            if (_phaseTick == AquariusPhaseTimeline.ReturnStart && Main.netMode != NetmodeID.MultiplayerClient)
            {
                _phaseReturnFrom = NPC.Center;
                _phaseReturnTarget = target.Center + new Vector2(0f, -190f);
                NPC.netUpdate = true;
            }
            // The server supplies the endpoint; clients never derive it from another player's prediction.
            if (_phaseReturnTarget != Vector2.Zero)
                NPC.Center = Vector2.Lerp(_phaseReturnFrom, _phaseReturnTarget,
                    AquariusPhaseTimeline.Smooth((_phaseTick - AquariusPhaseTimeline.ReturnStart) / (float)(AquariusPhaseTimeline.End - AquariusPhaseTimeline.ReturnStart)));
        }
        if (_phaseTick >= AquariusPhaseTimeline.TridentLaunch) UpdateTridentCompanion();
        UpdatePillarFormation();
        UpdatePhaseSmokeVisuals();
        _phaseTick++;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (_phaseTick >= AquariusPhaseTimeline.End)
            {
                NPC.ai[3] = 2f;
                NPC.ai[0] = 1f;
                NPC.ai[2] = AquariusIntroTimeline.Duration + 60f;
                NPC.dontTakeDamage = false;
                ResetFenceInterval();
                NPC.netUpdate = true;
            }
            else if (_phaseTick % 30 == 0) NPC.netUpdate = true;
        }
        return true;
    }

    private void UpdatePhaseSmokeVisuals()
    {
        if (Main.dedServ || _phaseTick <= _phaseVisualTick) return;
        if (_phaseVisualTick < AquariusPhaseTimeline.Arrival && _phaseTick >= AquariusPhaseTimeline.Arrival)
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -.7f, Volume = .65f }, NPC.Center);
        if (_phaseVisualTick < AquariusPhaseTimeline.SmokeEnd && _phaseTick >= AquariusPhaseTimeline.SmokeEnd)
        {
            ScreenShakeSystem.ShakeAt(IntroOrigin, 3f, 2200f);
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -.85f, Volume = .55f }, IntroOrigin);
        }
        _phaseVisualTick = _phaseTick;
    }

    private void DrawPhaseBlackSmoke(SpriteBatch batch, Vector2 screenPos)
        => AquariusSmokeRenderer.Draw(batch, NPC, IntroOrigin, _ruinWidth, _phaseTick, screenPos);
    private void WritePhaseTransition(BinaryWriter writer)
    {
        writer.Write(_ruinWidth); writer.Write(_ruinHeight); writer.Write(_phaseTransitionStarted); writer.Write(_phaseTick);
        writer.Write(_phaseFrom.X); writer.Write(_phaseFrom.Y);
        writer.Write(_phaseReturnFrom.X); writer.Write(_phaseReturnFrom.Y);
        writer.Write(_phaseReturnTarget.X); writer.Write(_phaseReturnTarget.Y);
    }

    private void ReadPhaseTransition(BinaryReader reader)
    {
        bool started = _phaseTransitionStarted;
        _ruinWidth = reader.ReadSingle(); _ruinHeight = reader.ReadSingle();
        _phaseTransitionStarted = reader.ReadBoolean(); _phaseTick = reader.ReadInt32();
        _phaseFrom = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _phaseReturnFrom = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _phaseReturnTarget = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        if (!started) _phaseVisualTick = _phaseTick;
    }
}
