using Luxcinder.Content.Buffs.Vowrose;
using Terraria.ModLoader;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>誓约玫瑰双圈：增益/减益判定 + 蔷薇裁决 + 双圈霓虹绘制。</summary>
	public sealed partial class VowroseAuraSystem : ModSystem
	{
		public override void PostUpdateNPCs()
		{
			if (Main.gameMenu)
				return;

			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead)
					continue;
				if (!VowroseAuraRules.IsWearing(player))
					continue;

				var vp = player.GetModPlayer<VowrosePlayer>();
				VowroseClass cls = VowroseAuraRules.GetClass(player);
				float outerR = vp.OuterRadiusPx;
				float innerR = vp.InnerRadiusPx;
				float outerSq = outerR * outerR;
				float innerSq = innerR * innerR;

				int outerBuff = VowroseAuraRules.OuterDebuff(cls);
				int innerBuff = VowroseAuraRules.InnerBuff(cls);
				int dodgeBuffType = ModContent.BuffType<VowroseOathDodge>();   // 召唤系内圈增益 = 消耗型闪避

				// 荧光光尘：整条圈线随机点出生，往圈内飘 + 微上浮（纯视觉，客户端本地，带屏外剔除；饰品设为不可见时不发）
				if (!Main.dedServ && !vp.VanityHidden)
				{
					float dustCull = MathF.Max(outerR, 900f);
					Vector2 rel = player.Center - Main.screenPosition;
					if (rel.X > -dustCull && rel.X < Main.screenWidth + dustCull && rel.Y > -dustCull && rel.Y < Main.screenHeight + dustCull)
					{
						VowroseAuraPalette.GetColors(cls, out Color dustOuter, out Color dustInner);
						EmitRingDust(player.Center, outerR, dustOuter, 0.30f, 2.2f);
						EmitRingDust(player.Center, innerR, dustInner, 0.18f, 1.6f);
						// Phantom Boss 同款小方块光尘（混合）：双色随机交替（对应 cyan/hotpink）
						EmitRingSquares(player.Center, outerR, dustOuter, dustInner, 0.22f);
						EmitRingSquares(player.Center, innerR, dustInner, dustOuter, 0.12f);
					}
				}

				// NPC debuff：由服务器或佩戴者本人客户端施加（各自同步，幂等）
				bool canApplyNpc = Main.dedServ || player.whoAmI == Main.myPlayer;
				// 玩家内圈增益：仅本人客户端施加
				bool canApplyInner = player.whoAmI == Main.myPlayer;
				bool innerApplied = false;
				bool isRanged = cls == VowroseClass.Ranged;

				// 靶心名额（2026-12-14，DxP）：内圈里只给离玩家最近的 3 个敌人发靶心，
				// 多敌人时也只有这 3 个有，免得一群怪头顶挂满靶心。
				if (canApplyInner && isRanged)
					CollectBullseyeSlots(player, innerSq);
				else
					_allowedBullseyes.Clear();

				foreach (NPC npc in Main.ActiveNPCs)
				{
					if (npc.friendly || npc.townNPC || npc.life <= 0 || npc.damage <= 0)
						continue;

					float distSq = Vector2.DistanceSquared(player.Center, npc.Center);
					bool inOuter = distSq <= outerSq;
					bool inInner = distSq <= innerSq;

					// ===== 远程靶心（2026-11-15）：纯本地状态（视觉 + 回血都在本人客户端）=====
					// 生成条件 = 「刚跨进内圈」这一刻（出圈即消失，被射中后 10s 冷却，且必须重新进圈才会再浮现）
					if (canApplyInner)
					{
						VowroseGNPC gnpc = npc.GetGlobalNPC<VowroseGNPC>();

						if (npc.realLife >= 0)
						{
							// 蠕虫类（头/身/尾是多个独立 NPC，共用 realLife 头索引）：这里只做清场，
							// 生成/归属统一交给 UpdateWormBullseyes —— 否则一条虫进内圈会同时冒出十几个靶心（DxP 2026-11-19）
							if (!inOuter || !isRanged || !inInner)
							{
								gnpc.BullseyeActive = false;
								gnpc.WasInInner = false;
							}
						}
						else if (!inOuter || !isRanged)
						{
							// 跑出大圈 / 换掉远程职业：靶心消失，并清"曾在内圈"标记
							gnpc.BullseyeActive = false;
							gnpc.WasInInner = false;
						}
						else if (inInner)
						{
							if (_allowedBullseyes.Contains(npc.whoAmI))
							{
								if (!gnpc.WasInInner && !gnpc.BullseyeActive && gnpc.BullseyeCooldown <= 0)
									SpawnBullseye(npc, gnpc);
								gnpc.WasInInner = true;
							}
							else
							{
								// 名额被更近的 3 个占了：熄灭靶心。
								// 冷却中照旧锁入场沿（必须重新进圈）；只是被挤掉的保持未入场，空出名额能立刻补上。
								gnpc.BullseyeActive = false;
								gnpc.WasInInner = gnpc.BullseyeCooldown > 0;
							}
						}
						else
						{
							gnpc.BullseyeActive = false;   // 退回环带 = 离开内圈，靶心消失
							gnpc.WasInInner = false;
						}
					}

					if (!inOuter)
						continue;

					// 内圈：外圈减益立即失效（小圈是敌人的庇护区）；环带（inner < r ≤ outer）才刷新减益
					if (canApplyNpc)
					{
						if (inInner)
						{
							if (VowroseAuraRules.ClearAllOuter(npc))
								npc.netUpdate = true;
						}
						else
						{
							VowroseAuraRules.ClearOtherOuter(npc, cls);   // 先清他系：切换=换效果，堵换武器白嫖
							npc.AddBuff(outerBuff, VowroseAuraRules.BuffDuration);
							npc.netUpdate = true;
						}
					}

					// 蔷薇裁决（职业外外圈附赠）：只在环带生效，敌人躲进内圈同样失效
					if (cls == VowroseClass.Other && !inInner)
						TryExecuteJudgement(npc);

					// 小圈（r ≤ inner）：任一敌人即给固定强度内圈增益（先清他系：切换=换效果，堵换武器白嫖）
					if (canApplyInner && !innerApplied && inInner)
					{
						VowroseAuraRules.ClearOtherInner(player, cls);

						// 誓约闪避是消耗品：闪避成功即被 ConsumableDodge 删掉，且冷却期间
						// **即使敌人重新进内圈也不补发**（DxP 2026-11-15）——冷却归零后才恢复给。
						// 其余四系内圈增益照常续杯，不受此闸影响。
						bool dodgeBlocked = innerBuff == dodgeBuffType
							&& vp.OathDodgeCooldown > 0;
						if (!dodgeBlocked)
							player.AddBuff(innerBuff, VowroseAuraRules.BuffDuration);

						innerApplied = true;
					}
				}

				// 蠕虫类：一条虫只让「离玩家最近的体节」持有靶心
				// （清场已在上面做过，这里统一整理归属：转移 / 生成）
				if (canApplyInner && isRanged)
					UpdateWormBullseyes(player, innerSq);
			}
		}

		/// <summary>本帧登记过的蠕虫根索引（复用容器，避免每帧分配；只在主线程用）。</summary>
		private static readonly HashSet<int> _wormRootsScratch = new();

		/// <summary>靶心同时最多几个（2026-12-14，DxP）：只给离玩家最近的 3 个敌人。</summary>
		private const int MaxBullseyes = 3;

		/// <summary>本帧拿到靶心名额的 NPC 索引（每帧重建；只在主线程用）。</summary>
		private static readonly HashSet<int> _allowedBullseyes = new();

		/// <summary>名额排序用的候选（距离平方, NPC 索引）。</summary>
		private static readonly List<(float DistSq, int WhoAmI)> _bullseyeCandidates = new();

		/// <summary>蠕虫按整条虫算一个名额：暂存每个 root 在内圈里离玩家最近的那一节。</summary>
		private static readonly Dictionary<int, (float DistSq, int WhoAmI)> _wormNearestScratch = new();

		/// <summary>
		/// 选出本帧该有靶心的敌人：内圈里、不在靶心冷却中的敌人按到玩家的距离排序，取最近的 <see cref="MaxBullseyes"/> 个。
		/// 蠕虫按「一条虫」算一个名额，取它在内圈里离玩家最近的那一节（与 <see cref="UpdateWormBullseyes"/> 的归属一致）。
		/// </summary>
		private static void CollectBullseyeSlots(Player player, float innerSq)
		{
			_allowedBullseyes.Clear();
			_bullseyeCandidates.Clear();
			_wormNearestScratch.Clear();

			Vector2 playerCenter = player.Center;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.townNPC || npc.life <= 0 || npc.damage <= 0)
					continue;

				float distSq = Vector2.DistanceSquared(playerCenter, npc.Center);
				if (distSq > innerSq)
					continue;

				if (npc.GetGlobalNPC<VowroseGNPC>().BullseyeCooldown > 0)
					continue;

				if (npc.realLife >= 0)
				{
					if (!_wormNearestScratch.TryGetValue(npc.realLife, out var best) || distSq < best.DistSq)
						_wormNearestScratch[npc.realLife] = (distSq, npc.whoAmI);
					continue;
				}

				_bullseyeCandidates.Add((distSq, npc.whoAmI));
			}

			foreach (var worm in _wormNearestScratch.Values)
				_bullseyeCandidates.Add(worm);

			_bullseyeCandidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));

			int count = Math.Min(MaxBullseyes, _bullseyeCandidates.Count);
			for (int i = 0; i < count; i++)
				_allowedBullseyes.Add(_bullseyeCandidates[i].WhoAmI);
		}

		/// <summary>
		/// 蠕虫类敌人的靶心归属整理（2026-11-19，DxP 报告"一条虫冒出一堆靶心"）：
		/// 蠕虫的头/身/尾是<b>多个独立 NPC</b>，共用同一个 <c>realLife</c>（头索引）——
		/// 原来每个体节各自走一遍"刚进内圈"判定，一条虫就会同时生成十几个靶心。
		/// 这里统一按<b>一条虫</b>处理：只允许<b>离玩家最近的体节</b>持有靶心。
		/// <para>
		/// 归属<b>转移</b>不算重新生成——不吃冷却、也不吃"必须重新进圈"的闸；
		/// 真正的重新生成仍要求：最近体节的冷却归零 + 它这一帧之前还没在内圈里（<see cref="VowroseGNPC.WasInInner"/>）。
		/// </para>
		/// <para>调用点在内圈清的循环之后、同一条 <c>PostUpdateNPCs</c> 里；清场（出圈/换职业）由主循环负责。</para>
		/// </summary>
		private static void UpdateWormBullseyes(Player player, float innerSq)
		{
			_wormRootsScratch.Clear();
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC seg = Main.npc[i];
				if (!seg.active || seg.realLife < 0)
					continue;
				if (seg.friendly || seg.townNPC || seg.life <= 0 || seg.damage <= 0)
					continue;
				_wormRootsScratch.Add(seg.realLife);
			}
			if (_wormRootsScratch.Count == 0)
				return;

			Vector2 playerCenter = player.Center;

			foreach (int root in _wormRootsScratch)
			{
				int closestIdx = -1;
				float closestSq = float.MaxValue;
				bool closestWasInside = false;
				int holderIdx = -1;

				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC seg = Main.npc[i];
					if (!seg.active || seg.realLife != root)
						continue;
					if (seg.friendly || seg.townNPC || seg.life <= 0 || seg.damage <= 0)
						continue;

					VowroseGNPC segGnpc = seg.GetGlobalNPC<VowroseGNPC>();
					if (segGnpc.BullseyeActive)
						holderIdx = seg.whoAmI;

					float distSq = Vector2.DistanceSquared(playerCenter, seg.Center);
					if (distSq > innerSq)
						continue;

					if (distSq < closestSq)
					{
						closestSq = distSq;
						closestIdx = seg.whoAmI;
						closestWasInside = segGnpc.WasInInner;   // 先取旧值，下面再置 true
					}

					segGnpc.WasInInner = true;
				}

				if (closestIdx < 0)
					continue;   // 这条虫没有体节在内圈（清场由主循环处理）

				VowroseGNPC closestGnpc = Main.npc[closestIdx].GetGlobalNPC<VowroseGNPC>();

				if (!_allowedBullseyes.Contains(closestIdx))
				{
					// 靶心名额（最近 3 个）没轮到这条虫：熄灭已有靶心。
					// 冷却中照旧锁入场沿；只是被挤掉的保持未入场，空出名额能立刻补上。
					if (holderIdx >= 0)
						Main.npc[holderIdx].GetGlobalNPC<VowroseGNPC>().BullseyeActive = false;
					if (closestGnpc.BullseyeCooldown <= 0)
						closestGnpc.WasInInner = false;
					continue;
				}

				if (holderIdx >= 0 && holderIdx != closestIdx)
				{
					// 最近体节换人了：旧体节的靶心熄灭，最近体节直接接过来（不撒金尘、不看冷却）
					Main.npc[holderIdx].GetGlobalNPC<VowroseGNPC>().BullseyeActive = false;
					SpawnBullseye(Main.npc[closestIdx], closestGnpc, spawnDust: false);
				}
				else if (holderIdx < 0 && !closestWasInside && closestGnpc.BullseyeCooldown <= 0)
				{
					// 正常生成：只有"刚跨进内圈"的最近体节才配新靶心
					SpawnBullseye(Main.npc[closestIdx], closestGnpc);
				}
			}
		}

		/// <summary>靶心：落在敌人命中箱内的随机点（存相对 <c>npc.Center</c> 的偏移，敌人移动时跟着走）。
		/// 命中箱 ≠ 可受击区的敌人（如只有眼睛能打的 Boss）实现 <see cref="IVowroseBullseyeAnchor"/>，靶心改落在它给的圆里。</summary>
		/// <param name="spawnDust">false = 只做归属转移（不撒金尘、不出生反馈）。</param>
		private static void SpawnBullseye(NPC npc, VowroseGNPC gnpc, bool spawnDust = true)
		{
			if (npc.ModNPC is IVowroseBullseyeAnchor anchor && anchor.BullseyeAnchorRadius > 6f)
			{
				// 自定义受击区（例：梦魇核心只有眼睛能打）：靶心只落在能打到的圆内，
				// 否则会画在躯干上、远程永远射不中（DxP 2026-11-19）
				float radius = anchor.BullseyeAnchorRadius * 0.55f;
				// sqrt 让点在圆内均匀分布（否则会往圆心堆）
				float r = radius * MathF.Sqrt(Main.rand.NextFloat());
				Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
				gnpc.BullseyeOffset = anchor.BullseyeAnchorCenter + dir * r - npc.Center;
			}
			else
			{
				Rectangle hitbox = npc.Hitbox;
				gnpc.BullseyeOffset = new Vector2(
					Main.rand.NextFloat(-0.34f, 0.34f) * hitbox.Width,
					Main.rand.NextFloat(-0.34f, 0.34f) * hitbox.Height);
			}
			gnpc.BullseyeActive = true;

			if (Main.dedServ || !spawnDust)
				return;

			Vector2 pos = npc.Center + gnpc.BullseyeOffset;
			for (int i = 0; i < 8; i++)
			{
				float ang = MathHelper.TwoPi * i / 8f;
				Dust dust = Dust.NewDustDirect(pos, 1, 1, DustID.GoldCoin,
					MathF.Cos(ang) * 2f, MathF.Sin(ang) * 2f, 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		private static void TryExecuteJudgement(NPC npc)
		{
			// 执行权：单人 = 本地；服务器 = 服务器端；多人客户端不执行
			if (Main.netMode == NetmodeID.MultiplayerClient)
				return;
			if (npc.life <= 0)
				return;
			if (npc.boss || npc.dontTakeDamage || npc.type == NPCID.TargetDummy)
				return;
			if (npc.life > npc.lifeMax * 0.03f)
				return;

			// 黑蔷薇爆散
			for (int i = 0; i < 16; i++)
			{
				float angle = Main.rand.NextFloat(MathHelper.TwoPi);
				float speed = Main.rand.NextFloat(2f, 6f);
				Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height,
					DustID.Corruption, MathF.Cos(angle) * speed, MathF.Sin(angle) * speed,
					100, default, 1.2f);
				dust.noGravity = true;
			}

			npc.SimpleStrikeNPC(npc.life, 0, false, 0f, null, false, 0, true);
		}
	}
}
