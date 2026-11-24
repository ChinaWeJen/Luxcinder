using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs
{
	/// <summary>深度创伤（腐牙匕首处决附带）：每秒损失 8 点生命，持续 6 秒，刷新不叠层。</summary>
	public sealed class DeepWound : ModBuff
	{
		public const int DamagePerSecond = 8;

		public override string Texture => "Luxcinder/Content/Buffs/BloodboneFangBuff";

		public override void SetStaticDefaults()
		{
			Main.debuff[Type] = true;
			Main.pvpBuff[Type] = true;
		}

		public override void Update(NPC npc, ref int buffIndex)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || npc.life <= 0)
				return;

			if (Main.GameUpdateCount % 60 != 0)
				return;

			npc.life = Math.Max(0, npc.life - DamagePerSecond);
			CombatText.NewText(npc.getRect(), new Color(210, 50, 70), DamagePerSecond);

			if (npc.life <= 0)
				npc.checkDead();
		}
	}
}
