#nullable enable

using Luxcinder.Functions.Features.Dialogue.UI.Portraits;
using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;
using Terraria;
using Terraria.ModLoader;
using NightmaresNucleusBoss = Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.NightmaresNucleus;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

public sealed class NightmaresNucleusDialogueProfileSystem : ModSystem
{
    private const string ProfileId = nameof(NightmaresNucleusBoss) + ".Dialogue";
    private const string BossPortrait = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmaresNucleusHead";
    private const string BossDialoguePanel = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Dialogue/NightmareCoreDialogueBox";

    public override void Load()
    {
        PortraitProfileRegistry.Register(new DialoguePortraitProfile(
            id: ProfileId,
            matchesDialogue: Matches,
            defaultAvatarPath: BossPortrait,
            expressionRoot: null,
            headerStyle: new DialogueHeaderStyle(),
            typewriterKind: DialogueTypewriterKind.Boss,
            dialoguePanelTexturePath: BossDialoguePanel,
            useCenterStretchPanel: true,
            priority: 200));
    }

    public override void Unload() => PortraitProfileRegistry.Unregister(ProfileId);

    private static bool Matches(NPC? npc, string? scriptSourcePath)
        => npc?.type == ModContent.NPCType<NightmaresNucleusBoss>()
            || scriptSourcePath?.Replace('\\', '/').Contains(
                "/Content/NPCs/Bosses/NightmaresNucleus/",
                StringComparison.OrdinalIgnoreCase) == true;
}
