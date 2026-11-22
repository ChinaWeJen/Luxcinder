using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Content.Buffs.Vowrose;
using Luxcinder.Functions.Utilities.Drawing;
using VowroseItem = Luxcinder.Content.Items.Mission.Vowrose;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>职业轨道：由手持武器决定（近战 > 召唤 > 远程 > 魔法 > 职业外）。</summary>
	internal enum VowroseClass : byte
	{
		Melee,
		Summon,
		Ranged,
		Magic,
		Other,
	}

	/// <summary>双圈判定规则（数值集中在此，便于后续平衡）。</summary>
	internal static class VowroseAuraRules
	{
		public const float OuterTilesStand = 50f;   // 大圈（静止）
		public const float InnerTilesStand = 25f;   // 小圈（静止）
		public const float OuterTilesMove = 55f;    // 大圈（移动，+5 格）
		public const float InnerTilesMove = 20f;    // 小圈（移动，-5 格）
		public const int BuffDuration = 180;        // 续杯时长：3 秒（在圈内持续刷新，出圈后即自然消退）

		public static bool IsWearing(Player player)
		{
			int type = ModContent.ItemType<VowroseItem>();
			var armor = player.armor;
			for (int i = 0; i < armor.Length; i++)
			{
				if (!armor[i].IsAir && armor[i].type == type)
					return true;
			}
			return false;
		}

		public static VowroseClass GetClass(Player player)
		{
			Item held = player.HeldItem;
			if (held.IsAir)
				return VowroseClass.Other;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Melee))
				return VowroseClass.Melee;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Summon))
				return VowroseClass.Summon;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Ranged))
				return VowroseClass.Ranged;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Magic))
				return VowroseClass.Magic;
			return VowroseClass.Other;
		}

		public static int OuterDebuff(VowroseClass cls) => cls switch
		{
			VowroseClass.Melee => ModContent.BuffType<VowroseTornOath>(),
			VowroseClass.Summon => ModContent.BuffType<VowroseSoulMark>(),
			VowroseClass.Ranged => ModContent.BuffType<VowroseAimLock>(),
			VowroseClass.Magic => ModContent.BuffType<VowroseManaAftermath>(),
			_ => ModContent.BuffType<VowroseJudgement>(),
		};

		public static int InnerBuff(VowroseClass cls) => cls switch
		{
			VowroseClass.Melee => ModContent.BuffType<VowroseOathHeat>(),
			VowroseClass.Summon => ModContent.BuffType<VowroseOathDodge>(),
			VowroseClass.Ranged => ModContent.BuffType<VowroseAimStance>(),
			VowroseClass.Magic => ModContent.BuffType<VowroseResonance>(),
			_ => ModContent.BuffType<VowroseRoseDefend>(),
		};

		/// <summary>
		/// 换武器漂移封堵（2026-11-13）：上 buff 前清掉同槽位其他四系的 buff——
		/// 切换武器=换效果，不叠效果。否则切武器轮换可在 3s 续杯窗口里把五系 buff 全白嫖上身。
		/// 注意：多佩戴者不同职业时外圈减益会互相顶替（每 3s 摆一次），按"一个目标同一时刻只吃一系"语义处理。
		/// </summary>
		public static void ClearOtherOuter(NPC npc, VowroseClass cls)
		{
			int keep = OuterDebuff(cls);
			for (int i = 0; i <= 4; i++)
			{
				int id = OuterDebuff((VowroseClass)i);
				if (id != keep)
				{
					int idx = npc.FindBuffIndex(id);
					if (idx != -1)
						npc.DelBuff(idx);
				}
			}
		}

		/// <summary>
		/// 内圈语义（2026-11-15）：敌人一旦踏进小圈，外圈减益<b>立即失效</b>——
		/// 小圈是敌人的庇护区（也是玩家的安全区），减益只在 inner &lt; r ≤ outer 的环带内成立。
		/// 返回是否真的清掉了东西（调用方据此决定要不要 netUpdate）。
		/// </summary>
		public static bool ClearAllOuter(NPC npc)
		{
			bool removed = false;
			for (int i = 0; i <= 4; i++)
			{
				int idx = npc.FindBuffIndex(OuterDebuff((VowroseClass)i));
				if (idx != -1)
				{
					npc.DelBuff(idx);
					removed = true;
				}
			}
			return removed;
		}

		public static void ClearOtherInner(Player player, VowroseClass cls)
		{
			int keep = InnerBuff(cls);
			for (int i = 0; i <= 4; i++)
			{
				int id = InnerBuff((VowroseClass)i);
				if (id != keep)
					player.ClearBuff(id);
			}
		}
	}

	/// <summary>双圈配色（大圈=暗警示色，小圈=亮庇护色；职业外=白银誓约系）。</summary>
	internal static class VowroseAuraPalette
	{
		public static void GetColors(VowroseClass cls, out Color outer, out Color inner)
		{
			outer = cls switch
			{
				VowroseClass.Melee => new Color(150, 30, 45),
				VowroseClass.Ranged => new Color(160, 110, 20),
				VowroseClass.Magic => new Color(110, 60, 170),
				VowroseClass.Summon => new Color(70, 140, 80),
				_ => new Color(120, 125, 135),
			};
			inner = cls switch
			{
				VowroseClass.Melee => new Color(255, 140, 90),
				VowroseClass.Ranged => new Color(255, 190, 80),
				VowroseClass.Magic => new Color(220, 160, 255),
				VowroseClass.Summon => new Color(150, 255, 130),
				_ => new Color(255, 235, 240),
			};
		}
	}

	/// <summary>佩戴者的每人状态（移动插值、热流层数）。</summary>
	public sealed class VowrosePlayer : ModPlayer
	{
		/// <summary>0~1：0=站定，1=移动。过渡约 0.4 秒，逻辑与绘制共用同一稳定值。</summary>
		public float MoveFactor;

		/// <summary>饰品在装备栏被点了"不可见"（每帧由 Vowrose.UpdateAccessory 刷新）：只藏视觉，逻辑照常。</summary>
		public bool VanityHidden;

		/// <summary>
		/// 检视中（按 Y 切换）：小圈化作<b>音乐可视化 bar 条</b>。
		/// 与冰匕/源灵弓的检视互斥——手持那两把时 Y 归它们，玫瑰不抢键。
		/// </summary>
		public bool Inspecting;

		/// <summary>检视淡入淡出 0~1（绘制层用，14 帧一档）。</summary>
		public float InspectFade;

		/// <summary>誓言热流：连续命中层数（断手 60 帧清零）。</summary>
		public int MeleeHeatStack;
		public int MeleeHeatTimer;

		/// <summary>誓约闪避冷却（帧）：70 秒一次，佩戴期间每帧递减。</summary>
		public int OathDodgeCooldown;

		/// <summary>闪避成功后的绿焰余辉帧数（世界层柔光用，0=不画）。</summary>
		public int OathDodgeFlashTime;

		public const int OathDodgeCooldownFrames = 4200;   // 70 秒一次
		public const int OathDodgeImmuneFrames = 80;      // 原版 NinjaDodge 的 80（longInvince 时 120）
		public const int OathDodgeFlashFrames = 16;

		// —— 魔法 · 魔力余波（2026-11-16）——
		public const int ManaCritsToBurst = 3;            // 同一目标累计 3 次魔法暴击触发
		public const float ManaBurstRadius = 48f;         // 爆炸半径 3 格
		public const float ManaBurstDamageRatio = 1.50f;  // 伤害 = 魔法武器面板 150%
		public const int ManaPierceDuration = 180;        // 侵蚀 3 秒

		public bool IsWearing => VowroseAuraRules.IsWearing(Player);

		public float MoveTiles => MathHelper.Lerp(0f, 5f, MoveFactor);
		public float OuterRadiusPx => (VowroseAuraRules.OuterTilesStand + MoveTiles) * 16f;
		public float InnerRadiusPx => (VowroseAuraRules.InnerTilesStand - MoveTiles) * 16f;

		public override void PostUpdate()
		{
			bool wearing = IsWearing && !Player.dead;

			// 移动插值：轻微蹭键盘即视为移动（阈值 0.25 px² 速），坐骑/飞行同样算动
			bool moving = wearing && Player.velocity.LengthSquared() > 0.25f;
			const float StepPerTick = 1f / 24f;
			if (moving)
				MoveFactor = MathF.Min(1f, MoveFactor + StepPerTick);
			else
				MoveFactor = MathF.Max(0f, MoveFactor - StepPerTick);
			if (MoveFactor <= 0.001f)
				MoveFactor = 0f;

			// 热流断手清零
			if (MeleeHeatTimer > 0)
				MeleeHeatTimer--;
			else
				MeleeHeatStack = 0;

			// 召唤 · 誓约闪避：70 秒一次的完全免伤（冷却计时 + 余辉计时）
			UpdateOathDodge();

			// 检视：小圈化作音乐可视化 bar 条（Y 切换，淡入淡出）
			UpdateInspect();
		}

		/// <summary>
		/// 键位（2026-11-21）：
		/// <list type="bullet">
		/// <item><b>U</b>（<c>VowroseMusicKeybind</c>）：播放玩家导入的本地音乐 / 逐首切歌；顺手把检视打开（bar 才有地方显示）。</item>
		/// <item><b>Shift + U</b>：再往音乐库里加一首（不打断正在放的那首）。</item>
		/// <item><b>Y</b>（<c>InspectKeybind</c>）：自定义音乐在放时 → <b>停止音乐并收起检视</b>；否则维持原来的检视切换。</item>
		/// </list>
		/// 手持冰匕 / 源灵弓时<b>不抢键也不让位</b>——它们各自的检视照常触发，玫瑰这套<b>同时打开</b>（DxP 2026-11-17）：
		/// 那两把武器的检视按 Y 只是"重新开始"（不能按 Y 取消），所以玫瑰也跟着"确保打开"，语义对齐；
		/// 想关掉玫瑰检视就先换掉武器再按 Y。
		/// </summary>
		public override void ProcessTriggers(Terraria.GameInput.TriggersSet triggersSet)
		{
			if (Main.dedServ)
				return;

			// 玫瑰音乐键（U）：有歌就切下一首，没歌就打开导入框；音乐起来后自动开检视
			if (global::Luxcinder.Luxcinder.VowroseMusicKeybind?.JustPressed == true
				&& IsWearing && !Player.dead)
			{
				bool shift =
					Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) ||
					Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);

				if (shift)
				{
					// Shift+U：追加导入（正在放的那首不打断）
					if (VowroseMusicPlayer.ImportFromDialog() && !VowroseMusicPlayer.IsActive)
						VowroseMusicPlayer.PlayNext();
				}
				else
				{
					VowroseMusicPlayer.PlayNext();
				}

				if (VowroseMusicPlayer.IsActive)
					Inspecting = true;
			}

			if (global::Luxcinder.Luxcinder.InspectKeybind?.JustPressed != true)
				return;
			if (!IsWearing || Player.dead)
				return;

			// Y = 取消音乐（同时也是检视取消键，DxP 2026-11-21）：放在挥砍锁之前，战斗中途也能停
			if (VowroseMusicPlayer.IsActive)
			{
				VowroseMusicPlayer.Stop();
				Inspecting = false;
				SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.4f, Pitch = 0.2f });
				return;
			}

			if (Player.itemAnimation > 0 || Player.itemTime > 0)
				return;

			int held = Player.HeldItem.type;
			bool holdingInspectWeapon =
				held == ModContent.ItemType<global::Luxcinder.Content.Items.Mission.IceDagger>() ||
				held == ModContent.ItemType<global::Luxcinder.Content.Items.Mission.SourceSpiritBow>();

			bool wasOn = Inspecting;
			Inspecting = holdingInspectWeapon || !Inspecting;
			if (Inspecting && !wasOn)
				SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.45f, Pitch = 0.15f }, Player.Center);
		}

		/// <summary>检视状态维护：摘饰品 / 死亡自动退出；淡入淡出只在客户端算。</summary>
		private void UpdateInspect()
		{
			if (Inspecting && (!IsWearing || Player.dead))
				Inspecting = false;

			// 摘掉玫瑰：本地音乐一起收（U 是玫瑰的键，摘了就不该继续放）；只有本机玩家管自己的播放器
			if (!IsWearing && Player.whoAmI == Main.myPlayer && VowroseMusicPlayer.IsActive)
				VowroseMusicPlayer.Stop();

			if (Main.dedServ)
				return;

			const float step = 1f / 14f;
			InspectFade = MathHelper.Clamp(InspectFade + (Inspecting ? step : -step), 0f, 1f);
		}

		/// <summary>
		/// 誓约闪避（召唤 · 内圈庇护期间可用）：<b>完全无视一次可闪避的伤害</b>，70 秒一次。
		/// <para>
		/// 蓝本 = 原版 <c>Player.NinjaDodge</c>（黑带/忍者大师装备）：<c>SetImmuneTimeForAllTypes(80)</c>
		/// 给全类型 80 帧无敌（<c>longInvince</c> 时 120），随后一次绿焰爆散。
		/// </para>
		/// <para>
		/// <b>消耗型</b>（DxP 2026-11-15）：闪避成功即 <c>ClearBuff</c> 删掉 <see cref="VowroseOathDodge"/>，
		/// 进入 4200f 冷却；冷却期间 <see cref="VowroseAuraSystem.PostUpdateNPCs"/> 的内圈增益补发被闸住——
		/// <b>敌人重新进内圈也不会把 buff 补回来</b>，冷却归零且圈内仍有敌人才恢复。
		/// </para>
		/// <para>
		/// 通道走 tML 的 <see cref="ModPlayer.ConsumableDodge"/>（原版 Hurt 顺序里排在
		/// 圣盾 / 黑带 / 混乱脑 / 免伤之后，正好对应"带冷却的消耗型闪避"）。
		/// 只在本机客户端回调；多人若要远端看见特效需自己发包（本项目当前不做）。
		/// </para>
		/// </summary>
		public override bool ConsumableDodge(Player.HurtInfo info)
		{
			if (!IsWearing || Player.dead)
				return false;
			if (!Player.HasBuff<VowroseOathDodge>())
				return false;   // 小圈庇护不在（没有敌人进内圈）→ 闪避不可用
			if (OathDodgeCooldown > 0)
				return false;

			OathDodgeCooldown = OathDodgeCooldownFrames;
			OathDodgeFlashTime = OathDodgeFlashFrames;

			// 消耗掉增益（DxP 2026-11-15）：闪避是"一次性"的，用掉即删；
			// 冷却期间 PostUpdateNPCs 的 blocked 判定也不会重新给，所以 70 秒内敌人待在内圈也没 buff。
			Player.ClearBuff(ModContent.BuffType<VowroseOathDodge>());

			// 原版样板：全类型无敌 + 免击退，玩家照常闪烁（不设 immuneNoBlink，闪烁本身就是"我躲掉了"的读感）
			Player.SetImmuneTimeForAllTypes(Player.longInvince ? 120 : OathDodgeImmuneFrames);
			Player.noKnockback = true;

			if (Main.dedServ)
				return true;

			EmitOathDodgeFlames();
			SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.60f, Pitch = 0.55f }, Player.Center);
			return true;
		}

		private void UpdateOathDodge()
		{
			if (OathDodgeCooldown > 0)
				OathDodgeCooldown--;
			if (OathDodgeFlashTime > 0)
				OathDodgeFlashTime--;
		}

		/// <summary>
		/// 闪避成功时炸一圈<b>绿色火焰</b>：诅咒焰（75）+ 绿炬焰（61）混烧，贴身一团 + 一圈向外舔的火舌，
		/// 一半浮空（noGravity）做出"魂火往上窜"的读感。颜色统一吃召唤系碧绿。
		/// </summary>
		private void EmitOathDodgeFlames()
		{
			VowroseAuraPalette.GetColors(VowroseClass.Summon, out _, out Color soul);

			// 贴身火焰团：在玩家体块内随机点火，向上飘
			for (int i = 0; i < 64; i++)
			{
				Vector2 spawn = Player.Center + Main.rand.NextVector2Circular(Player.width * 0.7f, Player.height * 0.6f);
				Vector2 vel = new(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-3.8f, -0.8f));
				int type = Main.rand.NextBool() ? DustID.CursedTorch : DustID.GreenTorch;
				Dust dust = Dust.NewDustPerfect(spawn, type, vel, 60, soul, Main.rand.NextFloat(1.2f, 2.2f));
				dust.noGravity = Main.rand.NextBool(3);
				dust.fadeIn = Main.rand.NextFloat(0.1f, 0.5f);
			}

			// 一圈向外舔的火舌：贴玩家轮廓出生，径向甩出去并带上窜速度
			for (int i = 0; i < 20; i++)
			{
				Vector2 dir = (MathHelper.TwoPi * i / 20f).ToRotationVector2();
				Vector2 spawn = Player.Center + dir * (Player.width * 0.45f);
				Vector2 vel = dir * Main.rand.NextFloat(1.6f, 3.4f) + new Vector2(0f, Main.rand.NextFloat(-3.0f, -0.8f));
				Dust dust = Dust.NewDustPerfect(spawn, DustID.CursedTorch, vel, 60, soul, Main.rand.NextFloat(1.4f, 2.6f));
				dust.noGravity = true;
				dust.fadeIn = Main.rand.NextFloat(0.2f, 0.6f);
			}

			// 中心几缕更亮的核心火苗（不走随机，保证读得出"人没了又出现"的中心）
			for (int i = 0; i < 10; i++)
			{
				Vector2 vel = Main.rand.NextVector2Circular(0.8f, 0.8f) + new Vector2(0f, Main.rand.NextFloat(-2.2f, -0.6f));
				Dust dust = Dust.NewDustPerfect(Player.Center, DustID.GreenTorch, vel, 40,
					Color.Lerp(soul, Color.White, 0.35f), Main.rand.NextFloat(1.6f, 2.8f));
				dust.noGravity = true;
			}
		}

		public override void OnHitNPCWithItem(Terraria.Item item, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (item.CountsAsClass(Terraria.ModLoader.DamageClass.Melee))
				MeleeOnHit(target);
		}

		public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (proj.CountsAsClass(Terraria.ModLoader.DamageClass.Melee))
			{
				MeleeOnHit(target);
			}
			else if (proj.CountsAsClass(Terraria.ModLoader.DamageClass.Magic))
			{
				// 魔力余波（2026-11-16）：对该目标的魔法暴击累计 3 次 → 半径 3 格爆炸
				if (target.HasBuff<VowroseManaAftermath>() && hit.Crit && Player.whoAmI == Main.myPlayer)
				{
					VowroseGNPC gnpc = target.GetGlobalNPC<VowroseGNPC>();
					gnpc.ManaCritStacks++;
					if (gnpc.ManaCritStacks >= ManaCritsToBurst)
					{
						gnpc.ManaCritStacks = 0;
						BurstManaAftermath(target, proj);
					}
				}

				// 共鸣余烬：魔法暴击时散发余烬
				if (hit.Crit && Player.HasBuff<VowroseResonance>())
				{
					for (int i = 0; i < 5; i++)
					{
						Dust dust = Dust.NewDustDirect(target.position, target.width, target.height,
							DustID.ManaRegeneration, Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(-2.5f, -0.5f),
							100, default, 1.1f);
						dust.noGravity = true;
					}
				}
			}
		}

		/// <summary>
		/// 魔力余波爆炸：在 <paramref name="target"/> 处炸开半径 <see cref="ManaBurstRadius"/>（3 格）的余波。
		/// 范围内敌人挂 3 秒 <see cref="VowroseManaPierce"/>（无视 5% 防御），并吃一次
		/// 「魔法武器面板 × <see cref="ManaBurstDamageRatio"/>」的魔法伤害。
		/// 视觉：专用 shader 弹幕 <c>VowroseManaBurst</c>（ManaAftermathBurst.fx）。
		/// </summary>
		private void BurstManaAftermath(NPC target, Projectile projectile)
		{
			// 伤害基数 = 手持魔法武器面板（吃全魔法加成）；手持的不是魔法武器时退回弹幕伤害
			Item held = Player.HeldItem;
			int panel = !held.IsAir && held.CountsAsClass(Terraria.ModLoader.DamageClass.Magic)
				? (int)Player.GetTotalDamage(Terraria.ModLoader.DamageClass.Magic).ApplyTo(held.damage)
				: projectile.damage;
			int damage = Math.Max(1, (int)(panel * ManaBurstDamageRatio));

			if (!Main.dedServ)
			{
				Projectile.NewProjectile(
					Player.GetSource_ItemUse(held),
					target.Center,
					Vector2.Zero,
					ModContent.ProjectileType<global::Luxcinder.Content.Projectiles.Vowrose.VowroseManaBurst>(),
					0, 0f, Player.whoAmI);
				SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.45f }, target.Center);
			}

			int dir = target.Center.X >= Player.Center.X ? 1 : -1;
			foreach (NPC npc in Main.ActiveNPCs)
			{
				if (npc.friendly || npc.townNPC || npc.life <= 0 || npc.dontTakeDamage)
					continue;

				float reach = ManaBurstRadius + MathF.Max(npc.width, npc.height) * 0.5f;
				if (Vector2.DistanceSquared(npc.Center, target.Center) > reach * reach)
					continue;

				npc.AddBuff(ModContent.BuffType<VowroseManaPierce>(), ManaPierceDuration);
				npc.SimpleStrikeNPC(damage, dir, false, 0f, Terraria.ModLoader.DamageClass.Magic, false, 0f, false);
			}
		}

		private void MeleeOnHit(NPC target)
		{
			if (!Player.HasBuff<VowroseOathHeat>())
				return;

			// 回 1 生命
			if (Player.statLife < Player.statLifeMax2)
			{
				Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + 1);
			}

			// 热流升层
			if (MeleeHeatStack < 5)
				MeleeHeatStack++;
			MeleeHeatTimer = 60;

			if (MeleeHeatStack >= 3 && Main.rand.NextBool(3))
			{
				Dust dust = Dust.NewDustDirect(target.position, target.width, target.height,
					DustID.SolarFlare, Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-2f, -0.5f), 100, default, 1.0f);
				dust.noGravity = true;
			}
		}

		public override void ModifyHurt(ref Player.HurtModifiers modifiers)
		{
			if (Player.whoAmI != Main.myPlayer || Player.dead)
				return;

			// 灵魂标记的代价（2026-11-16）：召唤流誓约下，自己受到的伤害也是 1.2 倍
			// （与召唤物对标记目标 1.2 倍对敌对称——风险换输出）
			if (IsWearing && VowroseAuraRules.GetClass(Player) == VowroseClass.Summon && !modifiers.PvP)
				modifiers.FinalDamage *= 1.2f;

			// 蔷薇反祝：反射 8% 来源伤害（仅本地玩家）
			if (Player.whoAmI != Main.myPlayer || Player.dead)
				return;
			if (!Player.HasBuff<VowroseRoseDefend>())
				return;
			if (modifiers.PvP)
				return;
			if (!modifiers.DamageSource.TryGetCausingEntity(out Entity src))
				return;
			if (src is not NPC attacker || !attacker.active || attacker.friendly || attacker.damage <= 0)
				return;

			int reflect = Math.Max(1, (int)(modifiers.SourceDamage.Base * 0.08f));
			attacker.SimpleStrikeNPC(reflect, 0, false, 0f, null, false, 0, true);

			for (int i = 0; i < 6; i++)
			{
				Dust dust = Dust.NewDustDirect(attacker.position, attacker.width, attacker.height,
					DustID.Crimson, Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2.5f, -0.5f), 100, default, 1.2f);
				dust.noGravity = true;
			}
		}
	}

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

	/// <summary>誓约玫瑰双圈：增益/减益判定 + 蔷薇裁决 + 双圈霓虹绘制。</summary>
	public sealed class VowroseAuraSystem : ModSystem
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
							if (!gnpc.WasInInner && !gnpc.BullseyeActive && gnpc.BullseyeCooldown <= 0)
								SpawnBullseye(npc, gnpc);
							gnpc.WasInInner = true;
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

		public override void PostDrawTiles()
		{
			if (Main.dedServ || Main.gameMenu)
				return;

			// 与 IceDaggerThrown.RenderPixelated 同配方：LuxPrimitiveTrail + RingTrail 闭合成环，零新贴图零粒子
			Effect eff = LuxShader.RingTrail;
			if (eff == null || eff.IsDisposed)
				eff = LuxShader.MaliceTrail;
			if (eff == null || eff.IsDisposed)
				return;
			Texture2D noise = ProceduralNoises.TurbulentNoise;
			if (noise == null || noise.IsDisposed)
				noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise").Value;
			if (noise == null || noise.IsDisposed)
				noise = Terraria.GameContent.TextureAssets.MagicPixel.Value;

			// 只要有人佩戴就开批：双圈吃 vanity 隐藏，靶心不吃（靶心是必须看得见的战斗标记）
			bool wearingAnyone = false;
			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead || !VowroseAuraRules.IsWearing(player))
					continue;
				wearingAnyone = true;
				break;
			}
			if (!wearingAnyone)
				return;

			// 注意：PostDrawTiles 进场时 vanilla 批为关闭状态（client.log 实证），直接 Begin，禁止 EnterShaderArea 的 End+Begin
			// LinearWrap：trail 噪声照常 wrap，且 SoftBloomCircle 缩放后不走 point 采样（防颗粒）
			Main.spriteBatch.Begin(
				SpriteSortMode.Immediate,
				BlendState.Additive,
				SamplerState.LinearWrap,
				Microsoft.Xna.Framework.Graphics.DepthStencilState.None,
				Microsoft.Xna.Framework.Graphics.RasterizerState.CullNone,
				null,
				Main.GameViewMatrix.TransformationMatrix);
			try
			{
				foreach (Player player in Main.ActivePlayers)
				{
					if (player.dead || !VowroseAuraRules.IsWearing(player))
						continue;

					var vp = player.GetModPlayer<VowrosePlayer>();
					if (vp.VanityHidden)
						continue;
					VowroseAuraPalette.GetColors(VowroseAuraRules.GetClass(player), out Color outerColor, out Color innerColor);

					float cull = MathF.Max(vp.OuterRadiusPx, 900f);
					Vector2 pos = player.Center - Main.screenPosition;
					if (pos.X < -cull || pos.X > Main.screenWidth + cull || pos.Y < -cull || pos.Y > Main.screenHeight + cull)
						continue;

					// 双盘渐变层：贴圈光带（外盘占半径 40%、内盘 32%，带内环缘亮→内缘灭，带外全透）；
					// 颜色各吃各圈的职业色。花纹玻璃彩绘版已撤；全盘坡版被"渐变太广"推翻。
					// 可调：band 常量 VowroseBandOuter/Inner（ProceduralNoises），浓度在下两处 0.26f（2026-11-13 加大30%）
					Texture2D discOuter = ProceduralNoises.VowroseDiscOuter;
					Texture2D discInner = ProceduralNoises.VowroseDiscInner;
					if (discOuter != null && !discOuter.IsDisposed)
					{
						float discScale = vp.OuterRadiusPx * 2f / discOuter.Width;
						Vector2 discOrigin = discOuter.Size() * 0.5f;
						Main.spriteBatch.Draw(discOuter, player.Center - Main.screenPosition, null,
							TintForAdditive(outerColor, 0.26f), 0f, discOrigin, discScale, SpriteEffects.None, 0);
					}
					if (discInner != null && !discInner.IsDisposed)
					{
						float discScale = vp.InnerRadiusPx * 2f / discInner.Width;
						Vector2 discOrigin = discInner.Size() * 0.5f;
						Main.spriteBatch.Draw(discInner, player.Center - Main.screenPosition, null,
							TintForAdditive(innerColor, 0.26f), 0f, discOrigin, discScale, SpriteEffects.None, 0);
					}

					// 流动感：Phantom 幽花对话框同款行波细环（外盘顺行、内盘逆行，只此层随时间动）
					DrawBandWaves(player.Center, vp.OuterRadiusPx, ProceduralNoises.VowroseBandOuter, outerColor, 1f);
					DrawBandWaves(player.Center, vp.InnerRadiusPx, ProceduralNoises.VowroseBandInner, innerColor, -1f);

					DrawTrailRing(player.Center, vp.OuterRadiusPx, outerColor, eff, noise);
					DrawTrailRing(player.Center, vp.InnerRadiusPx, innerColor, eff, noise);
				}

				DrawBullseyes();
				DrawOathDodgeGlow();
				DrawInspectEqualizer();
			}
			finally
			{
				// 画完收批即可；vanilla 后续自行开启自己的批（与 RuinsRestorationVisualSystem 同收尾惯例）
				Main.spriteBatch.End();
			}
		}

		/// <summary>
		/// 靶心绘制（远程小圈机制）：软晕 + 两圈同心锐环 + 白芯 + 4 根慢转刻度。
		/// 批次由 <see cref="PostDrawTiles"/> 统一开好（Additive + LinearWrap + GameViewMatrix），这里直接用世界坐标减屏偏。
		/// 颜色吃远程职业的内圈庇护色（源灵金系），不吃场景光。
		/// </summary>
		private static void DrawBullseyes()
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			if (mp is null || mp.IsDisposed)
				return;

			VowroseAuraPalette.GetColors(VowroseClass.Ranged, out _, out Color color);
			Texture2D bloom = ProceduralNoises.SoftBloomCircle;
			float time = Main.GlobalTimeWrappedHourly;

			foreach (NPC npc in Main.ActiveNPCs)
			{
				if (!npc.active || npc.life <= 0)
					continue;

				VowroseGNPC gnpc = npc.GetGlobalNPC<VowroseGNPC>();
				if (!gnpc.BullseyeActive)
					continue;

				Vector2 screen = npc.Center + gnpc.BullseyeOffset - Main.screenPosition;
				if (screen.X < -80f || screen.X > Main.screenWidth + 80f || screen.Y < -80f || screen.Y > Main.screenHeight + 80f)
					continue;

				float pulse = 1f + MathF.Sin(time * 6.2f) * 0.07f;
				Color rimColor = TintForAdditive(color, 0.80f);
				Color innerColor = TintForAdditive(Color.Lerp(color, Color.White, 0.55f), 0.60f);

				if (bloom is not null && !bloom.IsDisposed)
				{
					float haloScale = 26f * pulse / bloom.Width;
					Main.spriteBatch.Draw(bloom, screen, null, TintForAdditive(color, 0.28f), 0f,
						bloom.Size() * 0.5f, haloScale, SpriteEffects.None, 0f);
					float coreScale = 7f * pulse / bloom.Width;
					Main.spriteBatch.Draw(bloom, screen, null, TintForAdditive(Color.White, 0.55f), 0f,
						bloom.Size() * 0.5f, coreScale, SpriteEffects.None, 0f);
				}

				DrawSegmentCircle(mp, screen, 14f * pulse, rimColor, 56, 1.8f);
				DrawSegmentCircle(mp, screen, 7.5f * pulse, innerColor, 40, 1.4f);

				// 4 根慢转刻度：转起来才像"活的准星"
				for (int i = 0; i < 4; i++)
				{
					Vector2 dir = (time * 1.6f + MathHelper.TwoPi * i / 4f).ToRotationVector2();
					Vector2 a = screen + dir * (15.5f * pulse);
					Vector2 b = screen + dir * (20.5f * pulse);
					Vector2 diff = b - a;
					if (diff.LengthSquared() < 0.01f)
						continue;
					Main.spriteBatch.Draw(mp, a, null, TintForAdditive(color, 0.55f), diff.ToRotation(),
						Vector2.Zero, new Vector2(diff.Length(), 1.6f), SpriteEffects.None, 0f);
				}
			}
		}

		/// <summary>用 1×1 噪声贴图逐段拉伸拼圆的细环（与 DrawBandWaves 同手法，整数段保证闭合无缝）。</summary>
		private static void DrawSegmentCircle(Texture2D mp, Vector2 center, float radius, Color color, int segments, float thickness)
		{
			Vector2 prev = center + new Vector2(radius, 0f);
			for (int s = 1; s <= segments; s++)
			{
				Vector2 point = center + (MathHelper.TwoPi * s / segments).ToRotationVector2() * radius;
				Vector2 diff = point - prev;
				float len = diff.Length();
				if (len > 0.01f)
				{
					Main.spriteBatch.Draw(mp, prev, null, color, diff.ToRotation(), Vector2.Zero,
						new Vector2(len * 1.08f, thickness), SpriteEffects.None, 0f);
				}
				prev = point;
			}
		}

		/// <summary>光尘：整条圈线随机角度出生，往圈内飘（径向向内）+ 微上浮，由 ShinyOrbParticle 自带缩小/褪色；
		/// 寿命按带内行程放长（外圈 60~110 tick ≈ 100~300px，够飘进光带）。</summary>
		private static void EmitRingDust(Vector2 center, float radiusPx, Color color, float chance, float speedScale)
		{
			if (Main.rand.NextFloat() > chance)
				return;
			Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
			Vector2 pos = center + dir * radiusPx;
			Vector2 vel = -dir * Main.rand.NextFloat(0.8f, 1.6f) * speedScale;
			vel.Y -= 0.4f;
			new ShinyOrbParticle(pos, vel, color, Main.rand.Next(60, 110), Main.rand.NextFloat(0.32f, 0.58f)).Spawn();
		}

		/// <summary>Phantom Boss 氛围同款小方块光尘（UISystem.UpdatePhantaAtmosphere 移植成环形出生）：
		/// 圈线出生往圈内飘 + 上浮，MagicPixel 2~6px 实心小方块、恒速、双色随机交替、末 30% 渐隐。</summary>
		private static void EmitRingSquares(Vector2 center, float radiusPx, Color colorA, Color colorB, float chance)
		{
			if (Main.rand.NextFloat() > chance)
				return;
			Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
			Vector2 pos = center + dir * radiusPx;
			Vector2 vel = -dir * Main.rand.NextFloat(1.0f, 2.0f);
			vel.Y -= Main.rand.NextFloat(0.4f, 1.0f);
			Color c = Main.rand.NextBool() ? colorA : colorB;
			new PhantomSquareParticle(pos, vel, c, Main.rand.Next(120, 200), Main.rand.NextFloat(2f, 6f)).Spawn();
		}

		/// <summary>
		/// Phantom 幽花对话框同款行波（SkillDialoguePanel.DrawBackground 415-445 移植成环形版）：
		/// 光带内 4 条同心细环，正弦波沿环向行进（整数波/环保证闭合无缝）、振幅与亮度随相位呼吸；
		/// 逐段画 1×1 白点拉伸细矩形拼接（MagicPixel 手法，用 PixelationNoise 替代）。
		/// 圈线与环缘晕保持静止冻结，仅此层随时间流动（DxP 2026-11-12 要求）。
		/// </summary>
		private static void DrawBandWaves(Vector2 center, float radiusPx, float bandFrac, Color discColor, float dir)
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			if (mp == null || mp.IsDisposed)
				return;

			float stop = 1f - bandFrac;
			float phase = Main.GlobalTimeWrappedHourly * 1.08f * dir; // Phantom: _wavePhase += 0.018f/tick ≈ 1.08 rad/s
			const int bands = 4;
			const float wavesPerRing = 3f; // 必须整数：非整数波在环闭合处穿帮（Phantom 面板是 1.2 波，环形必须取整）

			for (int i = 0; i < bands; i++)
			{
				float tBand = (i + 0.75f) / bands;
				float baseRho = (stop + bandFrac * tBand) * radiusPx;
				float ampBase = radiusPx * 0.008f; // 外盘≈6px、内盘≈3px（Phantom 3~5px 的等比放大）
				float amp = ampBase + MathF.Sin((phase + tBand * 1.57f) * 2f) * ampBase * 0.4f;
				int segs = (int)Math.Clamp(MathHelper.TwoPi * baseRho / 40f, 48f, 128f);
				float waveAlpha = MathF.Sin(phase + tBand * 1.57f) * 0.5f + 0.5f;
				Color waveColor = TintForAdditive(discColor, 0.08f + 0.10f * waveAlpha);

				float rho0 = baseRho + MathF.Sin(phase * 2f + tBand * 6.28f) * amp;
				Vector2 prev = center + Vector2.UnitX * rho0;
				for (int s = 1; s <= segs; s++)
				{
					float theta = MathHelper.TwoPi * s / segs;
					float rho = baseRho + MathF.Sin(phase * 2f + theta * wavesPerRing + tBand * 6.28f) * amp;
					Vector2 point = center + theta.ToRotationVector2() * rho;
					Vector2 diff = point - prev;
					float len = diff.Length();
					if (len > 0.01f)
						Main.spriteBatch.Draw(mp, prev - Main.screenPosition, null, waveColor,
							diff.ToRotation(), Vector2.Zero, new Vector2(len, 1.5f), SpriteEffects.None, 0);
					prev = point;
				}
			}
		}

		/// <summary>Phantom 系荧光配方：柔 bloom 光晕带（SoftBloomCircle 沿环铺点）托一条锐利同色芯线；
		/// 双盘径向渐变底色由 PostDrawTiles 每佩戴者铺两层（外盘/内盘，本函数不再负责）。
		/// 站着静止；大小只随 MoveFactor。</summary>
		private static void DrawTrailRing(Vector2 center, float radiusPx, Color baseColor, Effect eff, Texture2D noise)
		{
			var worldPoints = BuildRingPoints(center, radiusPx);

			Texture2D bloom = ProceduralNoises.SoftBloomCircle;
			if (bloom != null && !bloom.IsDisposed)
			{
				Vector2 bloomOrigin = bloom.Size() * 0.5f;

				// 环缘柔晕：64 颗沿环铺开，相邻重叠成连续辉光环（单颗低明度防过曝）
				Color glowColor = TintForAdditive(baseColor, 0.14f);
				for (int i = 0; i < 64; i++)
					Main.spriteBatch.Draw(bloom, worldPoints[i] - Main.screenPosition, null, glowColor,
						0f, bloomOrigin, 0.2f, SpriteEffects.None, 0);
			}

			// 锐利芯线：同色饱和，不掺白；横截面 band³ 让线自己羽化
			var core = new LuxPrimitiveTrail(_ => 4.5f, _ => baseColor * 0.9f, eff, 26, false);
			core.Draw(worldPoints, -Main.screenPosition, noise, 0f, true);
		}

		/// <summary>
		/// 誓约闪避成功后的绿焰余辉（走 <see cref="PostDrawTiles"/> 这条已验证可见的批次：Additive + GameViewMatrix）：
		/// <see cref="VowrosePlayer.OathDodgeFlashTime"/> 存续期间在玩家身上叠一团呼吸柔晕 + 一圈外扩细环，
		/// 与 <see cref="VowrosePlayer.EmitOathDodgeFlames"/> 的绿焰爆散同色（召唤系碧绿）。
		/// 冲刺（誓约魂穿）已废用，原蓄势/冲击波绘制随之删除。
		/// </summary>
		private static void DrawOathDodgeGlow()
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			Texture2D bloom = ProceduralNoises.SoftBloomCircle;
			if ((mp is null || mp.IsDisposed) && (bloom is null || bloom.IsDisposed))
				return;

			VowroseAuraPalette.GetColors(VowroseClass.Summon, out _, out Color soul);
			float time = Main.GlobalTimeWrappedHourly;

			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead || !VowroseAuraRules.IsWearing(player))
					continue;

				var vp = player.GetModPlayer<VowrosePlayer>();
				if (vp.OathDodgeFlashTime <= 0)
					continue;

				// 0→1：余辉由亮转灭（首帧最亮，末帧收干净，不硬切）
				float life = 1f - vp.OathDodgeFlashTime / (float)VowrosePlayer.OathDodgeFlashFrames;
				float fade = 1f - life;
				float breathe = 0.85f + 0.15f * MathF.Sin(time * 34f);
				Vector2 center = player.Center - Main.screenPosition;
				if (center.X < -200f || center.X > Main.screenWidth + 200f ||
					center.Y < -200f || center.Y > Main.screenHeight + 200f)
					continue;

				// 中心柔晕：贴身一团，随余辉衰减
				if (bloom is not null && !bloom.IsDisposed)
				{
					float radius = MathHelper.Lerp(56f, 132f, life) * breathe;
					Main.spriteBatch.Draw(bloom, center, null, TintForAdditive(soul, 0.42f * fade), 0f,
						bloom.Size() * 0.5f, radius / bloom.Width, SpriteEffects.None, 0f);
				}

				// 外扩细环：从体块边缘舔出去，越扩散越细越淡（与绿焰火舌同向）
				if (mp is not null && !mp.IsDisposed)
				{
					float ringR = MathHelper.Lerp(34f, 118f, life);
					DrawSegmentCircle(mp, center, ringR, TintForAdditive(soul, 0.70f * fade), 64,
						MathHelper.Lerp(4.5f, 1.2f, life));
					DrawSegmentCircle(mp, center, ringR * 0.62f,
						TintForAdditive(Color.Lerp(soul, Color.White, 0.40f), 0.45f * fade), 48,
						MathHelper.Lerp(3f, 1f, life));
				}
			}
		}

		/// <summary>
		/// 检视 · 内圈音乐可视化（2026-11-17，2026-11-21 接入用户音乐）：按 Y 检视时，小圈化作一圈
		/// <b>均衡器 bar 条</b>——96 根径向短柱围着内圈，<b>柱高与亮度都直接乘"音乐音量"</b>：
		/// 设置里把音乐调小 → 柱子变矮变暗；调到 0 → 整圈不画。外侧柱 + 内侧镜像短柱 + 峰值帽 + 底鼓扩散环。
		/// 颜色吃当前职业的内圈庇护色，峰越高越白。
		/// <para>
		/// <b>音乐来源与频谱</b>：
		/// <list type="bullet">
		/// <item><b>玩家自己导入的曲子</b>（<c>U</c> 键播放，见 <see cref="VowroseMusicPlayer"/>）——解码时顺手做 FFT，
		/// 这里直接读 <see cref="VowroseMusicPlayer.SpectrumBands"/> / <see cref="VowroseMusicPlayer.SpectrumPeaks"/>，
		/// 是<b>真波谱</b>（鼓点、贝斯、人声、镲片各不相同）；</item>
		/// <item><b>环境音乐</b>（<see cref="GetMusicAudible"/>）——FNA 流式播放不暴露 PCM，只能退回
		/// 「曲目种子 + 三层整数波正弦 + 底鼓/镲片脉冲」的伪造频谱（<see cref="SpectrumSample"/>）。</item>
		/// </list>
		/// </para>
		/// <para>批次由 <see cref="PostDrawTiles"/> 统一开好（Additive + LinearWrap + GameViewMatrix），这里直接用世界坐标减屏偏。</para>
		/// <para>不吃 vanity 隐藏：检视是玩家主动按 Y 的展示行为，藏了饰品也要能看。</para>
		/// </summary>
		private static void DrawInspectEqualizer()
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			if (mp is null || mp.IsDisposed)
				return;

			// 音乐来源：U 键播放的本地音乐优先，否则回到环境音乐
			bool ownMusic = VowroseMusicPlayer.IsPlaying;
			float level = ownMusic ? VowroseMusicPlayer.Level : GetMusicAudible();
			if (level <= 0.01f)
				return;   // 音乐关了 / 当前没有曲目 → 不显示 bar 条（DxP 2026-11-17 明确要求）

			float time = Main.GlobalTimeWrappedHourly;
			int track = ownMusic ? VowroseMusicPlayer.VisualizerSeed : Main.curMusic;

			// 用户音乐 = 真波谱；环境音乐没有 PCM 可用，走伪造频谱兜底
			float[] realBands = ownMusic ? VowroseMusicPlayer.SpectrumBands : null;
			float[] realPeaks = ownMusic ? VowroseMusicPlayer.SpectrumPeaks : null;
			bool hasRealSpectrum = realBands is { Length: > 0 };

			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead || !VowroseAuraRules.IsWearing(player))
					continue;

				var vp = player.GetModPlayer<VowrosePlayer>();
				float fade = vp.InspectFade;                       // 检视淡入淡出
				if (fade * level <= 0.01f)
					continue;

				Vector2 center = player.Center - Main.screenPosition;
				float ringR = vp.InnerRadiusPx;
				float cull = ringR * 1.7f + 140f;
				if (center.X < -cull || center.X > Main.screenWidth + cull ||
					center.Y < -cull || center.Y > Main.screenHeight + cull)
					continue;

				VowroseAuraPalette.GetColors(VowroseAuraRules.GetClass(player), out _, out Color innerColor);

				const int Bars = 96;
				float barW = MathHelper.Clamp(ringR * 0.0085f, 2.2f, 6f);
				float maxLen = MathHelper.Clamp(ringR * 0.30f, 26f, 150f);
				float spin = time * 0.16f;   // 整圈极慢自转，避免"死图"

				for (int i = 0; i < Bars; i++)
				{
					float freq = i / (float)Bars;                       // 0 = 低频（起点）→ 1 = 高频
					float amp;
					float peak;

					if (hasRealSpectrum && i < realBands.Length)
					{
						// 真波谱：bar 顺序 = 对数频段顺序（0 = 最低频）
						amp = realBands[i];
						peak = realPeaks is not null && i < realPeaks.Length ? realPeaks[i] : amp;
					}
					else
					{
						amp = SpectrumSample(freq, time, track);
						peak = MathF.Max(amp, SpectrumSample(freq, time - 0.26f, track) * 1.04f);   // 峰值保持（延迟取样，免状态）
					}

					float ang = spin + MathHelper.TwoPi * i / Bars;
					Vector2 dir = ang.ToRotationVector2();
					Vector2 at = center + dir * (ringR - barW * 0.5f);

					// 外侧主柱：柱高 + 亮度都随「音乐音量」变化（音量调小 → 柱子变矮变暗；关音乐整圈不画）
					float outerLen = (6f + maxLen * amp) * level;
					Color barColor = TintForAdditive(Color.Lerp(innerColor, Color.White, amp * amp * 0.8f),
						(0.18f + 0.62f * amp) * fade * level);
					Main.spriteBatch.Draw(mp, at, null, barColor, ang, Vector2.Zero,
						new Vector2(outerLen, barW), SpriteEffects.None, 0f);

					// 内侧镜像短柱：短而暗，"声波内外对称"的读感
					float innerLen = (4f + maxLen * amp * 0.42f) * level;
					Color echoColor = TintForAdditive(innerColor, (0.10f + 0.26f * amp) * fade * level);
					Main.spriteBatch.Draw(mp, at, null, echoColor, ang + MathHelper.Pi, Vector2.Zero,
						new Vector2(innerLen, barW * 0.9f), SpriteEffects.None, 0f);

					// 峰值帽：卡在历史最高点的一颗亮块（经典 VU 峰值保持）
					Vector2 capPos = center + dir * (ringR + (6f + maxLen * peak) * level);
					float capSize = barW * 1.8f;
					Color capColor = TintForAdditive(Color.Lerp(innerColor, Color.White, 0.72f),
						(0.40f + 0.45f * peak) * fade * level);
					Main.spriteBatch.Draw(mp, capPos, null, capColor, ang, new Vector2(0.5f),
						new Vector2(capSize), SpriteEffects.None, 0f);
				}

				// 底鼓扩散环：用户音乐吃低频段能量（真鼓点会跟着跳）；环境音乐退回"每 ~0.53 秒一拍"
				float kick;
				if (hasRealSpectrum)
				{
					int lowBands = Math.Min(10, realBands.Length);
					float sum = 0f;
					for (int b = 0; b < lowBands; b++)
						sum += realBands[b];

					kick = lowBands > 0 ? MathHelper.Clamp(sum / lowBands * 1.8f, 0f, 1f) : 0f;
				}
				else
				{
					kick = 1f - (time * 1.9f) % 1f;
				}

				if (kick > 0.04f)
				{
					DrawSegmentCircle(mp, center, ringR + (8f + kick * ringR * 0.16f) * level,
						TintForAdditive(innerColor, 0.30f * kick * kick * fade * level), 72, 2f);
				}
			}
		}

		/// <summary>
		/// 当前环境音乐的<b>可听强度</b>（0~1）。原版 <c>Main.UpdateAudio</c> 实证：
		/// <list type="bullet">
		/// <item>玩家把音乐音量拉到 0 ⇒ <c>Main.musicVolume == 0</c>，且 <c>newMusic</c> 被强制置 <c>0</c>（0 号 = 静音轨）；</item>
		/// <item>实际音量 = <c>musicFade[curMusic] * musicVolume</c>（原版混音就是这两者相乘）。</item>
		/// </list>
		/// 所以这里同时要求「曲目 &gt; 0」与「两者乘积 &gt; 0」，关音乐 / 没曲目都返回 0。
		/// </summary>
		private static float GetMusicAudible()
		{
			if (Main.dedServ)
				return 0f;

			int track = Main.curMusic;
			if (track <= 0 || track >= Main.musicFade.Length)
				return 0f;

			return MathHelper.Clamp(Main.musicFade[track] * Main.musicVolume, 0f, 1f);
		}

		/// <summary>
		/// 伪频谱采样（0~1）：<paramref name="freq"/> 0 = 低频、1 = 高频。
		/// 三层整数波正弦（2/5/11 圈，保证首尾相接无缝）+ 低频铺底 + 底鼓脉冲 + 高频镲片刺；
		/// <paramref name="track"/> 做相位种子，所以换一首环境音乐整圈花样也跟着换。
		/// </summary>
		private static float SpectrumSample(float freq, float t, int track)
		{
			float seed = track * 0.6180339f % 1f * 8f;   // 黄金比例散开各曲子的相位

			float slow = MathF.Sin(freq * 12.566f + t * 1.6f + seed);          // 2 圈
			float mid = MathF.Sin(freq * 31.416f - t * 2.7f + seed * 1.7f);    // 5 圈
			float fast = MathF.Sin(freq * 69.115f + t * 5.1f + seed * 2.3f);   // 11 圈

			float v = 0.5f + 0.34f * slow + 0.20f * mid + 0.12f * fast;
			v = MathHelper.Clamp(v, 0f, 1f);

			// 低频侧铺底更厚（真实频谱的典型形状）
			float bass = MathF.Exp(-freq * 2.6f);
			v *= 0.58f + 0.42f * bass;

			// 底鼓：低频整片弹起，峰值高、衰减快
			float kick = MathF.Pow(MathF.Max(0f, MathF.Sin(t * 5.8f + seed)), 10f);
			v += kick * bass * 0.55f;

			// 镲片：高频侧快速闪烁的细刺
			float hat = MathF.Pow(MathF.Max(0f, MathF.Sin(freq * 119.38f + t * 7.7f + seed)), 22f);   // 19 圈
			v += hat * freq * 0.40f;

			return MathHelper.Clamp(v, 0f, 1f);
		}

		/// <summary>直通 alpha 纹理专用调色：亮度乘进 RGB、alpha 固定 255（SrcAlpha=1 → 贡献 = tint × tex.a，线性无平方惩罚）。</summary>
		internal static Color TintForAdditive(Color baseColor, float brightness)
		{
			return new Color((int)(baseColor.R * brightness), (int)(baseColor.G * brightness), (int)(baseColor.B * brightness), 255);
		}

		/// <summary>64 段闭合成环的角度采样点（屏幕坐标 +Y 向下，正角向下）。</summary>
		private static System.Collections.Generic.List<Vector2> BuildRingPoints(Vector2 center, float radius)
		{
			const int Segs = 64;
			var list = new System.Collections.Generic.List<Vector2>(Segs + 1);
			for (int i = 0; i < Segs; i++)
			{
				float a = i / (float)Segs * MathHelper.TwoPi;
				list.Add(center + a.ToRotationVector2() * radius);
			}
			list.Add(list[0]);
			return list;
		}
	}
}
