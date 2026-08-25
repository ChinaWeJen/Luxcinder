using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Cinematics.MysticScroll;

public sealed class LuxMysticScrollSceneEffect : ModSceneEffect
{
    public override void SetStaticDefaults()
    {
        int slot = MusicLoader.GetMusicSlot(Mod, LuxMysticScrollCinematicSystem.MusicPath);
        MusicID.Sets.SkipsVolumeRemap[slot] = true;
    }

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

    public override int Music => MusicLoader.GetMusicSlot(Mod, LuxMysticScrollCinematicSystem.MusicPath);

    public override bool IsSceneEffectActive(Player player)
    {
        return player.whoAmI == Main.myPlayer && LuxMysticScrollCinematicSystem.WantsMusic;
    }
}
