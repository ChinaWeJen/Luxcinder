#nullable enable
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private bool _skillImmediateVelocityXActive;
    private float _skillImmediateVelocityX;

    private bool _slashOverridesArmed;
    private int _slashWindupTicksCurrent;
    private float _slashDamageMultiplierCurrent = 1f;

    private void ResetSkillPerTickOverrides()
    {
        _skillImmediateVelocityXActive = false;
        _skillImmediateVelocityX = 0f;
        _hideHealthBar = false;
    }

    private void ArmNextSlashOverrides(int windupTicks, float damageMultiplier)
    {
        _slashOverridesArmed = true;
        _slashWindupTicksCurrent = System.Math.Max(1, windupTicks);
        _slashDamageMultiplierCurrent = MathHelper.Clamp(damageMultiplier, 1f, 5f);
    }

    private void ConsumeSlashOverridesOrDefaults()
    {
        if (_slashOverridesArmed)
        {
            _slashOverridesArmed = false;
            return;
        }

        _slashWindupTicksCurrent = SlashWindupTicks;
        _slashDamageMultiplierCurrent = 1f;
    }
}
