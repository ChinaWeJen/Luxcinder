#nullable enable

using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.UI;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private bool _dialogueHealthRatioInitialized;
    private float _dialogueLastHealthRatio;
    private bool _dialogue70Triggered;
    private bool _dialogue40Triggered;

    private void UpdateCombatDialogue()
    {
        float ratio = NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 1f;
        if (!_dialogueHealthRatioInitialized)
        {
            _dialogueHealthRatioInitialized = true;
            _dialogueLastHealthRatio = ratio;
            return;
        }

        if (!_dialogue70Triggered && _dialogueLastHealthRatio > 0.70f && ratio <= 0.70f)
        {
            _dialogue70Triggered = true;
            NightmaresNucleusCombatDialogueSystem.Show(
                NPC, "Mods.Luxcinder.NightmaresNucleus.CombatDialogue.Health70");
        }
        if (!_dialogue40Triggered && _dialogueLastHealthRatio > 0.40f && ratio <= 0.40f)
        {
            _dialogue40Triggered = true;
            NightmaresNucleusCombatDialogueSystem.Show(
                NPC, "Mods.Luxcinder.NightmaresNucleus.CombatDialogue.Health40");
        }

        _dialogueLastHealthRatio = ratio;
    }

    private void ShowDeathDialogue()
    {
        NightmaresNucleusCombatDialogueSystem.Show(
            NPC, "Mods.Luxcinder.NightmaresNucleus.CombatDialogue.Death", interrupt: true);
    }
}
