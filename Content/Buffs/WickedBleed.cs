using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs
{
	/// <summary>邪恶血匕突刺造成的裂伤：每秒 6 HP，持续 4 秒（刷新不叠层）。</summary>
	public sealed class WickedBleed : ModBuff
	{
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

			npc.life = System.Math.Max(0, npc.life - 6);
			CombatText.NewText(npc.getRect(), new Color(230, 60, 60), 6);

			if (npc.life <= 0)
				npc.checkDead();
		}
	}
}
