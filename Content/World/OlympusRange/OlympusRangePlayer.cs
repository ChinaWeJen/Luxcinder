using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange
{
    public sealed class OlympusRangePlayer : ModPlayer
    {
        private const string IntroText = "从未见过的景象...";
        private bool _seenOlympusIntro;

        public override void SaveData(TagCompound tag)
        {
            if (_seenOlympusIntro)
                tag["OlympusRangeIntroSeen"] = true;
        }

        public override void LoadData(TagCompound tag)
        {
            _seenOlympusIntro = tag.GetBool("OlympusRangeIntroSeen");
        }

        public override void OnRespawn()
        {
            TryTriggerIntro();
        }

        public override void PostUpdate()
        {
            TryTriggerIntro();
        }

        private void TryTriggerIntro()
        {
            if (_seenOlympusIntro)
                return;
            if (Main.netMode == NetmodeID.Server)
                return;
            if (Player.whoAmI != Main.myPlayer)
                return;
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX))
                return;

            const int MarginTiles = 40;
            int playerX = (int)(Player.Center.X / 16f);
            if (playerX < startX - MarginTiles || playerX > endX + MarginTiles)
                return;

            _seenOlympusIntro = true;
            CombatText.NewText(Player.Hitbox, new Color(230, 230, 230), IntroText, dramatic: true);
        }
    }
}

