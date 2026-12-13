using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

/// <summary>
/// 困梦谣言的施法冷却（2026-12-12 DxP：改成 5 秒一次），
/// 冷却走完时会「叮」一声提示（还在拿着法杖时）。
/// </summary>
public sealed class DreamRumorStaffPlayer : ModPlayer
{
    public const int CooldownFrames = 5 * 60;

    public int Cooldown;

    public override void PostUpdate()
    {
        if (Cooldown <= 0)
            return;

        Cooldown--;
        if (Cooldown > 0 || Player.whoAmI != Main.myPlayer)
            return;

        // 还握着法杖才响，免得切了武器还在耳边叮
        if (Player.HeldItem.ModItem is DreamRumorStaff)
            SoundEngine.PlaySound(SoundID.MaxMana with { Volume = 0.5f, Pitch = 0.35f }, Player.Center);
    }

    public override void OnRespawn()
    {
        Cooldown = 0;
    }
}
