using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    public sealed class OlympusRangePlayer : ModPlayer
    {
        public const int TitleDurationTicks = 240;

        // Re-entry display tuning. Keep separate enter/exit thresholds to prevent edge flicker.
        private const int TitleCooldownTicks = 20 * 60;
        private const float EnterThreshold = 0.55f;
        private const float ExitThreshold = 0.12f;

        private int _titleTicksRemaining;
        private int _titleCooldownRemaining;
        private bool _insideRange;

        internal int TitleTicksRemaining => _titleTicksRemaining;

        public override void Initialize()
        {
            _titleTicksRemaining = 0;
            _titleCooldownRemaining = 0;
            _insideRange = false;
        }

        public override void PostUpdate()
        {
            if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
                return;

            if (_titleTicksRemaining > 0)
                _titleTicksRemaining--;
            if (_titleCooldownRemaining > 0)
                _titleCooldownRemaining--;

            float presence = OlympusRangeSceneEffect.CalculateTargetBlend(Player);
            if (_insideRange)
            {
                if (presence <= ExitThreshold)
                    _insideRange = false;
                return;
            }

            if (presence < EnterThreshold)
                return;

            _insideRange = true;
            if (_titleCooldownRemaining > 0)
                return;

            _titleTicksRemaining = TitleDurationTicks;
            _titleCooldownRemaining = TitleCooldownTicks;
        }
    }
}
