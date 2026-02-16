#nullable enable
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private bool _isPhase2;
    private bool _phase2TransitionActive;
    private int _phase2TransitionTimer;
    private int _phase2TransitionDuration;
    private int _phase2TransitionInvulnTicks;

    private bool TryStartPhase2Transition(FleshSacrificedFangSkillDef def, out string? error)
    {
        error = null;
        if (_isPhase2 || _phase2TransitionActive)
        {
            error = "phase2 transition already done/active.";
            return false;
        }

        int duration = GetSkillInt(def, "durationTicks", fallback: 120);
        int invuln = GetSkillInt(def, "invulnTicks", fallback: 60);
        duration = Math.Max(30, duration);
        invuln = Math.Clamp(invuln, 0, duration);

        _phase2TransitionDuration = duration;
        _phase2TransitionInvulnTicks = invuln;
        _phase2TransitionTimer = duration;
        _phase2TransitionActive = true;

        _contactDamageEnabled = false;
        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;
        StateTimer = 0;
        NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;

        return true;
    }

    private void UpdatePhase2TransitionSkill()
    {
        if (!_phase2TransitionActive)
            return;

        _bossScriptStopMoving = true;
        _skillImmediateVelocityXActive = true;
        _skillImmediateVelocityX = 0f;

        int elapsed = _phase2TransitionDuration - _phase2TransitionTimer;
        if (elapsed < _phase2TransitionInvulnTicks)
        {
            NPC.dontTakeDamage = true;
            _hideHealthBar = true;
        }
        else
        {
            NPC.dontTakeDamage = false;
        }

        if (Main.netMode != NetmodeID.Server && elapsed % 6 == 0)
        {
            Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Blood);
            d.noGravity = true;
            d.velocity *= 0.25f;
        }

        _phase2TransitionTimer--;
        if (_phase2TransitionTimer > 0)
            return;

        _phase2TransitionActive = false;
        _isPhase2 = true;
        NPC.dontTakeDamage = false;

        // Entering phase 2: reset bubbles so phase-2 behavior immediately "casts" and releases 3.
        _bubblesCooldownTicks = 0;
        _bubblesAliveLastTick = 0;
        DespawnCachedBubbles();

        NPC.netUpdate = true;
    }
}

