using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug
{
    /// <summary>
    /// 调试道具：用于对全屏怪物造成可调节的伤害
    /// 左键减少计数，右键增加计数，范围 0-1000
    /// 持有时每秒对全屏怪物造成 n 点伤害
    /// </summary>
    public class DamageDebugger : ModItem
    {
        // 使用原版铜斧贴图
        public override string Texture => "Terraria/Images/Item_" + ItemID.CopperAxe;

        // 伤害计数器，范围 0-1000
        public int DamageCounter { get; set; } = 0;

        // 用于控制每秒伤害的计时器
        private int _damageTimer = 0;
        private const int DAMAGE_INTERVAL = 60; // 60 帧 = 1 秒

        // 伤害范围常量
        private const int MIN_DAMAGE = 0;
        private const int MAX_DAMAGE = 1000;

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Expert;
            // 使用较快的速度，但仍有限制
            Item.useTime = 2;
            Item.useAnimation = 5;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.autoReuse = true; // 允许按住连续调节
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI != Main.myPlayer)
                return null;

            if (player.altFunctionUse == 2)
            {
                // 右键：重置计数
                DamageCounter = 0;
                Main.NewText(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.DamageCount", DamageCounter), Color.LimeGreen);
            }
            else
            {
                // 左键：增加计数，最大 1000
                if (DamageCounter < MAX_DAMAGE)
                {
                    DamageCounter++;
                    Main.NewText(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.DamageCount", DamageCounter), Color.Orange);
                }
            }

            return true;
        }

        public override void HoldItem(Player player)
        {
            // 仅在本地玩家处理
            if (player.whoAmI != Main.myPlayer)
                return;
            if (DamageCounter <= 0)
                return;

            // 计时器递增
            _damageTimer++;
            if (_damageTimer >= DAMAGE_INTERVAL)
            {
                _damageTimer = 0;
                DealDamageToAllNPCs(player);
            }
        }

        /// <summary>
        /// 对全屏所有敌对 NPC 造成伤害
        /// </summary>
        private void DealDamageToAllNPCs(Player player)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                // 仅对有效的、活着的、敌对的非蠕虫 NPC 造成伤害
                if (npc.active && !npc.friendly && npc.lifeMax > 5 && (npc.realLife == -1 || npc.realLife == npc.whoAmI))
                {
                    var vec = npc.Center - player.Center;
                    vec = new Vector2(Math.Abs(vec.X), Math.Abs(vec.Y));
                    if (vec.X < Main.screenWidth / 2 && vec.Y < Main.screenHeight / 2)
                    {
                        // 使用 StrikeNPC 造成伤害
                        npc.SimpleStrikeNPC(DamageCounter, 0, crit: false, noPlayerInteraction: true);
                    }
                }
            }
        }

        public override void AddRecipes()
        {
            // 调试道具不提供配方，需要通过作弊获取
        }
    }
}
