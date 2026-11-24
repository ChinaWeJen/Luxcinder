using Luxcinder.Content.Buffs.Vowrose;
using Terraria.ModLoader;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>逐 NPC 数据：锁定符号层数（刷新 9 秒）+ 远程靶心状态（本地）。</summary>
	public sealed class VowroseGNPC : GlobalNPC
	{
		public override bool InstancePerEntity => true;

		public int LockStacks;
		public int LockTimer;

		/// <summary>远程靶心是否浮现（纯客户端本地状态，不参与网络同步）。</summary>
		public bool BullseyeActive;

		/// <summary>靶心相对 <c>npc.Center</c> 的偏移（生成时取命中箱内随机点，敌人移动时随动）。</summary>
		public Vector2 BullseyeOffset;

		/// <summary>靶心冷却（帧）：被射中后 10 秒（600f）内不再生成。</summary>
		public int BullseyeCooldown;

		/// <summary>上一帧是否位于内圈：用于"必须重新进圈才刷新靶心"的入场沿检测。</summary>
		public bool WasInInner;

		/// <summary>魔力余波：对该目标的魔法暴击累计层数（满 <see cref="VowrosePlayer.ManaCritsToBurst"/> 触发爆炸）。</summary>
		public int ManaCritStacks;

		/// <summary>破誓之痕：近战命中叠层（上限 5），<see cref="TornTimer"/> 归零即清零。</summary>
		public int TornStacks;
		public int TornTimer;

		public override void PostAI(NPC npc)
		{
			if (LockTimer > 0)
			{
				LockTimer--;
				if (LockTimer == 0)
					LockStacks = 0;
			}

			if (BullseyeCooldown > 0)
				BullseyeCooldown--;

			// 魔力余波计数只在目标仍带外圈标记时有效（出圈/减益断掉即清零）
			if (ManaCritStacks > 0 && !npc.HasBuff<VowroseManaAftermath>())
				ManaCritStacks = 0;

			// 破誓之痕：9 秒（540f）没有新近战命中就清零
			if (TornTimer > 0)
			{
				TornTimer--;
				if (TornTimer == 0)
					TornStacks = 0;
			}
		}

		/// <summary>
		/// 破誓之痕（2026-11-16 改版，取代百分比流血）：每次近战命中叠 1 层（上限 5），
		/// 每层让目标受到的近战伤害 +4%（满层 +20%）；9 秒内没有新命中则清零重数。
		/// </summary>
		private void ApplyTornOathStacks(NPC npc, ref NPC.HitModifiers modifiers)
		{
			if (!npc.HasBuff<VowroseTornOath>())
				return;

			if (TornTimer <= 0)
				TornStacks = 0;
			TornStacks = Math.Min(TornStacks + 1, 5);
			TornTimer = 540;

			modifiers.FinalDamage *= 1f + 0.04f * TornStacks;
		}

		public override void ModifyHitByItem(NPC npc, Terraria.Player player, Terraria.Item item, ref NPC.HitModifiers modifiers)
		{
			// 魔力侵蚀：3 秒内无视该目标 5% 防御（只动减伤环节，不额外加伤害）
			if (npc.HasBuff<VowroseManaPierce>())
				modifiers.ScalingArmorPenetration += 0.05f;

			if (item.CountsAsClass(Terraria.ModLoader.DamageClass.Melee))
				ApplyTornOathStacks(npc, ref modifiers);
		}

		public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
		{
			// 魔力侵蚀：3 秒内无视该目标 5% 防御（任何伤害来源都吃）
			if (npc.HasBuff<VowroseManaPierce>())
				modifiers.ScalingArmorPenetration += 0.05f;

			if (projectile.CountsAsClass(Terraria.ModLoader.DamageClass.Melee))
			{
				ApplyTornOathStacks(npc, ref modifiers);
			}
			else if (projectile.CountsAsClass(Terraria.ModLoader.DamageClass.Ranged))
			{
				// 靶心命中：回 20 生命 + 10s 冷却（命中不额外增伤，奖励是回血）
				if (BullseyeActive)
					TryPopBullseye(npc, projectile);

				if (!npc.HasBuff<VowroseAimLock>())
					return;

				if (LockTimer <= 0)
					LockStacks = 0;
				LockStacks = Math.Min(LockStacks + 1, 5);
				LockTimer = 540;

				modifiers.FinalDamage *= 1f + 0.04f * LockStacks;
			}
			else if (projectile.CountsAsClass(Terraria.ModLoader.DamageClass.Summon))
			{
				// 灵魂标记（2026-11-16）：召唤物对标记目标伤害 ×1.2（FinalDamage 最末端倍率 = 乘算）；
				// 对称的代价（自己受伤 ×1.2）在 VowrosePlayer.ModifyHurt。
				if (npc.HasBuff<VowroseSoulMark>())
					modifiers.FinalDamage *= 1.2f;
			}
		}

		/// <summary>
		/// 靶心命中判定（2026-11-15）：见 <see cref="BullseyeHit"/>。
		/// <para>
		/// 命中奖励是<b>回 20 生命</b>，不额外增伤。命中后进入 10s 冷却，并清掉 <see cref="WasInInner"/>：
		/// 即使冷却结束，敌人也必须<b>重新跨进内圈</b>才会再浮现靶心。
		/// </para>
		/// </summary>
		private void TryPopBullseye(NPC npc, Projectile projectile)
		{
			if (projectile.owner != Main.myPlayer)
				return;

			Player owner = Main.player[projectile.owner];
			if (owner is null || !owner.active || owner.dead)
				return;
			if (!VowroseAuraRules.IsWearing(owner) || VowroseAuraRules.GetClass(owner) != VowroseClass.Ranged)
				return;

			Vector2 bullseye = npc.Center + BullseyeOffset;
			float radius = 14f + MathF.Max(projectile.width, projectile.height) * 0.5f;
			// 沿飞行方向最多往前追"敌人直径 + 32px"：大体积敌人深处的靶心也够得着，又不至于隔空命中
			float maxAhead = MathF.Max(npc.Hitbox.Width, npc.Hitbox.Height) + 32f;
			if (!BullseyeHit(projectile, bullseye, radius, maxAhead))
				return;

			// 蠕虫类：整条虫一起进冷却（头/身/尾是多个 NPC，只冷却被射中的那一节
			// 会让别的体节下一帧立刻又冒出靶心）
			if (npc.realLife >= 0)
			{
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC seg = Main.npc[i];
					if (!seg.active || seg.realLife != npc.realLife)
						continue;

					VowroseGNPC segGnpc = seg.GetGlobalNPC<VowroseGNPC>();
					segGnpc.BullseyeActive = false;
					segGnpc.BullseyeCooldown = Math.Max(segGnpc.BullseyeCooldown, 600);
					segGnpc.WasInInner = false;   // 强制"整条虫重新进圈"才重生
				}
			}
			else
			{
				BullseyeActive = false;
				BullseyeCooldown = 600;   // 10 秒 @60fps
				WasInInner = false;       // 强制"重新进圈"才重生
			}

			if (owner.statLife < owner.statLifeMax2)
			{
				int heal = Math.Min(20, owner.statLifeMax2 - owner.statLife);
				owner.Heal(heal);   // 自带绿字与多人同步（比手改 statLife 稳）
			}

			if (Main.dedServ)
				return;

			for (int i = 0; i < 12; i++)
			{
				Vector2 vel = (MathHelper.TwoPi * i / 12f).ToRotationVector2() * 3f;
				Dust dust = Dust.NewDustDirect(bullseye, 1, 1, DustID.GoldCoin, vel.X, vel.Y, 100, default, 1.25f);
				dust.noGravity = true;
			}
		}

		/// <summary>
		/// 靶心命中几何（2026-11-15 修正）：
		/// <list type="number">
		/// <item>投射物中心落在靶心判定圈内 —— 穿透弹、贴脸、慢速弹走这条；</item>
		/// <item>否则沿飞行方向做射线，靶心到<b>射线</b>的垂距在判定圈内 —— 修正<b>非穿透弹药</b>：
		/// 它们在敌人表皮就消失（结算点停在命中箱边缘），中心永远到不了靶心，只靠距离判定等于永远打不中。</item>
		/// </list>
		/// <para>
		/// 投影距离限制在 [-24, maxAhead]：允许高速弹结算点略越过靶心，但不允许命中身后的靶心或隔空命中。
		/// </para>
		/// </summary>
		private static bool BullseyeHit(Projectile projectile, Vector2 bullseye, float radius, float maxAhead)
		{
			Vector2 center = projectile.Center;
			float radiusSq = radius * radius;

			if (Vector2.DistanceSquared(center, bullseye) <= radiusSq)
				return true;

			Vector2 velocity = projectile.velocity;
			if (velocity.LengthSquared() < 0.01f)
				return false;

			Vector2 dir = Vector2.Normalize(velocity);
			float along = Vector2.Dot(bullseye - center, dir);
			const float BackTolerance = 24f;
			if (along < -BackTolerance || along > maxAhead)
				return false;

			Vector2 closest = center + dir * MathF.Max(along, 0f);
			return Vector2.DistanceSquared(closest, bullseye) <= radiusSq;
		}
	}
}
