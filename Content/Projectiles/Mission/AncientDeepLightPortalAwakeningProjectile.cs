#nullable enable
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class AncientDeepLightPortalAwakeningProjectile : ModProjectile
{
    public const int FirstContactDurationTicks = 300;
    public const int RepeatContactDurationTicks = 165;

    private const int FirstLineTimeLeft = 282;
    private const int SecondLineTimeLeft = 185;
    private const int RepeatLineTimeLeft = 150;
    private const int BossSummonTimeLeft = 15;

    private const string FirstLineKey = "Mods.Luxcinder.World.AncientDeepLightPortal.TouchColdStone";
    private const string SecondLineKey = "Mods.Luxcinder.World.AncientDeepLightPortal.RecognizingPresence";
    private const string RepeatLineKey = "Mods.Luxcinder.World.AncientDeepLightPortal.DeepFriction";

    private bool _firstLineShown;
    private bool _secondLineShown;
    private bool _repeatLineShown;

    private bool IsFirstContact => Projectile.ai[0] >= 0.5f;
    private Point PortalTopLeft => new((int)Projectile.ai[1], (int)Projectile.ai[2]);

    public override string Texture => "Terraria/Images/Projectile_0";

    public override void SetDefaults()
    {
        Projectile.width = 2;
        Projectile.height = 2;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.damage = 0;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.hide = true;
        Projectile.timeLeft = FirstContactDurationTicks;
    }

    public override void AI()
    {
        Player? player = ResolveTriggeringPlayer();
        if (player == null)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Projectile.Kill();
            return;
        }

        Projectile.Center = player.Center;

        if (Main.netMode != NetmodeID.Server)
            TryShowText(player);

        if (Projectile.timeLeft == BossSummonTimeLeft &&
            Main.netMode != NetmodeID.MultiplayerClient &&
            AncientDeepLightPortalAwakeningSequence.CanSummonAt(PortalTopLeft))
        {
            AncientDeepLightPortalBossBattle.TrySpawnAfterAwakening(player, PortalTopLeft);
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;

    private void TryShowText(Player player)
    {
        if (IsFirstContact)
        {
            if (!_firstLineShown && Projectile.timeLeft <= FirstLineTimeLeft)
            {
                _firstLineShown = true;
                ShowAbovePlayer(
                    player,
                    FirstLineKey,
                    "你触碰了冰冷的石面。",
                    "You touch the cold stone surface.");
            }

            if (!_secondLineShown && Projectile.timeLeft <= SecondLineTimeLeft)
            {
                _secondLineShown = true;
                ShowAbovePlayer(
                    player,
                    SecondLineKey,
                    "某种沉睡已久的结构，正在辨认你的存在。",
                    "A structure dormant for ages is trying to recognize your presence.");
            }

            return;
        }

        if (!_repeatLineShown && Projectile.timeLeft <= RepeatLineTimeLeft)
        {
            _repeatLineShown = true;
            ShowAbovePlayer(
                player,
                RepeatLineKey,
                "遗迹深处传来沉重的摩擦声。",
                "A heavy grinding sound rises from deep within the ruins.");
        }
    }

    private static void ShowAbovePlayer(Player player, string key, string zhFallback, string enFallback)
    {
        string text = Language.GetTextValue(key);
        if (string.IsNullOrWhiteSpace(text) || string.Equals(text, key, System.StringComparison.Ordinal))
            text = LuxcinderLanguageSystem.CultureName.StartsWith("zh") ? zhFallback : enFallback;

        CombatText.NewText(player.Hitbox, new Color(205, 218, 230), text, dramatic: true, dot: false);
    }

    private Player? ResolveTriggeringPlayer()
    {
        int owner = Projectile.owner;
        if (owner < 0 || owner >= Main.maxPlayers)
            return null;

        Player player = Main.player[owner];
        return player != null && player.active ? player : null;
    }
}
