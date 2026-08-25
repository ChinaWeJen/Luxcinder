#nullable enable
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Functions.Features.Dialogue.Runtime;

public static class NpcOverheadThoughtText
{
	public static void ShowAboveNpcHead(NPC? npc, string text, Color color, float yOffsetPixels = 26f)
	{
		NPC? target = npc;
		if (target == null || !target.active)
			return;

		Vector2 worldPos = target.Top + new Vector2(0f, -yOffsetPixels);
		var rect = new Rectangle((int)worldPos.X, (int)worldPos.Y, 1, 1);
		_ = CombatText.NewText(rect, color, text, dramatic: true, dot: false);
	}

	public static void ShowAboveClosestNpcHead(int npcType, Vector2 nearWorldPos, string text, Color color, float maxDistancePixels = 1600f, float yOffsetPixels = 26f)
	{
		NPC? best = null;
		float bestDistSq = maxDistancePixels * maxDistancePixels;

		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!n.active || n.type != npcType)
				continue;

			float d = Vector2.DistanceSquared(n.Center, nearWorldPos);
			if (d >= bestDistSq)
				continue;

			bestDistSq = d;
			best = n;
		}

		ShowAboveNpcHead(best, text, color, yOffsetPixels);
	}
}
