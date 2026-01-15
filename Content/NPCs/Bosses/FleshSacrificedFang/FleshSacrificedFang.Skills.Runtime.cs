#nullable enable
namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private bool _skillImmediateVelocityXActive;
    private float _skillImmediateVelocityX;

    private void ResetSkillPerTickOverrides()
    {
        _skillImmediateVelocityXActive = false;
        _skillImmediateVelocityX = 0f;
        _hideHealthBar = false;
    }
}

