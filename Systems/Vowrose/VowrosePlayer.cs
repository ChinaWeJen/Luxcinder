using Luxcinder.Content.Buffs.Vowrose;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Systems.Vowrose
{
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
}
