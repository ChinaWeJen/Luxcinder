using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 梦核碎片的状态（2026-11-23）。<para/>
	/// 1. 四个虚影槽位固定为<b>左下 → 右下 → 右上 → 左上</b>，按当前血量解锁：
	///    &gt;75% 只有 1 个、&gt;50% 两个、&gt;25% 三个、再低四个（血越少虚影越多）；<para/>
	/// 2. 受击时 <see cref="FreeDodge"/> 抵消该次伤害，并闪现到「背离光标方向」最近的那个虚影；<para/>
	/// 3. 用掉的虚影会碎掉，<see cref="RegenFrames"/> 帧后重新浮现；<para/>
	/// 4. <b>不产生无敌帧</b>：这里只挪位置，不碰 immune/immuneTime（FreeDodge 本身也不给无敌）。
	/// </summary>
	public sealed class DreamcoreFragmentPlayer : ModPlayer
	{
		public const int SlotCount = 4;
		public const float SlotOffsetX = 5f * 16f;   // 左右各 5 格
		public const float SlotOffsetY = 4f * 16f;   // 上下各 4 格
		public const int RegenFrames = 600;          // 用掉后 10 秒重新浮现

		private static readonly Vector2[] Offsets =
		{
			new(-SlotOffsetX, SlotOffsetY),   // 左下
			new(SlotOffsetX, SlotOffsetY),    // 右下
			new(SlotOffsetX, -SlotOffsetY),   // 右上
			new(-SlotOffsetX, -SlotOffsetY),  // 左上
		};

		/// <summary>落点竖直微调顺序：先原地，再往上最多 3 格，最后往下 1 格。</summary>
		private static readonly float[] YProbe = { 0f, -16f, -32f, -48f, 16f, -64f };

		private readonly int[] _regen = new int[SlotCount];
		private readonly float[] _fade = new float[SlotCount];

		public bool Equipped { get; set; }

		public override void ResetEffects() => Equipped = false;

		/// <summary>当前血量允许存在的虚影数量（1~4）。</summary>
		public int MaxSlots
		{
			get
			{
				if (!Equipped || Player.dead || Player.statLifeMax2 <= 0)
					return 0;

				float ratio = Player.statLife / (float)Player.statLifeMax2;
				if (ratio > 0.75f)
					return 1;
				if (ratio > 0.50f)
					return 2;
				if (ratio > 0.25f)
					return 3;
				return 4;
			}
		}

		public static Vector2 OffsetOf(int index) => Offsets[index];

		/// <summary>虚影实际世界坐标：槽位中心若被地形埋住，就沿竖直方向找最近的空位（最多 3 格）。</summary>
		public Vector2 PhantomCenter(int index)
		{
			Vector2 desired = Player.Center + Offsets[index];
			return TryFindClear(desired, out Vector2 resolved) ? resolved : desired;
		}

		public bool SlotActive(int index)
			=> index >= 0 && index < SlotCount && index < MaxSlots && _regen[index] <= 0;

		/// <summary>绘制用的 0~1 透明度（含淡入淡出）。</summary>
		public float SlotFade(int index) => index >= 0 && index < SlotCount ? _fade[index] : 0f;

		public override void PostUpdate()
		{
			for (int i = 0; i < SlotCount; i++)
			{
				if (_regen[i] > 0)
					_regen[i]--;

				float target = SlotActive(i) ? 1f : 0f;
				_fade[i] = MathHelper.Lerp(_fade[i], target, 0.12f);
				if (_fade[i] < 0.01f)
					_fade[i] = 0f;
			}
		}

		public override bool FreeDodge(Player.HurtInfo info)
		{
			if (!Equipped || Player.dead || Player.whoAmI != Main.myPlayer)
				return false;

			// 「受到攻击」才触发：灼烧 / 中毒 / 坠落这类环境伤害（SourceOtherIndex ≥ 0）不吃虚影，
			// NPC / 弹幕 / PvP 的攻击都留 -1，正常触发。
			if (info.DamageSource.SourceOtherIndex >= 0)
				return false;

			if (!TryPickSlot(out int slot, out Vector2 destination))
				return false;

			Vector2 oldCenter = Player.Center;

			Player.position = destination - Player.Size * 0.5f;
			Player.oldPosition = Player.position;
			Player.velocity = Vector2.Zero;
			Player.fallStart = (int)(Player.position.Y / 16f);
			Player.fallStart2 = Player.fallStart;
			Player.RemoveAllGrapplingHooks();

			_regen[slot] = RegenFrames;
			_fade[slot] = 1f;

			SpawnDodgeFx(oldCenter, destination);
			return true;
		}

		/// <summary>在「背离光标」的方向上挑一个可用且落点不卡墙的虚影。</summary>
		private bool TryPickSlot(out int slot, out Vector2 destination)
		{
			Vector2 away = (Player.Center - Main.MouseWorld).SafeNormalize(Vector2.UnitY);

			slot = -1;
			destination = Player.Center;
			float bestDot = float.MinValue;

			for (int i = 0; i < SlotCount; i++)
			{
				if (!SlotActive(i))
					continue;

				if (!TryFindClear(Player.Center + Offsets[i], out Vector2 resolved))
					continue;

				float dot = Vector2.Dot(Offsets[i].SafeNormalize(Vector2.UnitX), away);
				if (dot <= bestDot)
					continue;

				bestDot = dot;
				slot = i;
				destination = resolved;
			}

			return slot >= 0;
		}

		/// <summary>把想要的落点竖直挪到最近的空位；整身位找不到就退化成「中间 8px 竖条」判定。</summary>
		private bool TryFindClear(Vector2 desired, out Vector2 resolved)
		{
			for (int pass = 0; pass < 2; pass++)
			{
				bool relaxed = pass == 1;
				foreach (float dy in YProbe)
				{
					Vector2 candidate = desired + new Vector2(0f, dy);
					if (!IsDestinationClear(candidate, relaxed))
						continue;

					resolved = candidate;
					return true;
				}
			}

			resolved = desired;
			return false;
		}

		private bool IsDestinationClear(Vector2 center, bool relaxed)
		{
			Vector2 topLeft = center - Player.Size * 0.5f;
			if (relaxed)
			{
				topLeft.X += Player.width * 0.5f - 4f;
				return !Collision.SolidCollision(topLeft, 8, Player.height);
			}

			return !Collision.SolidCollision(topLeft, Player.width, Player.height);
		}

		private static void SpawnDodgeFx(Vector2 from, Vector2 to)
		{
			for (int i = 0; i < 18; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(4.2f, 4.2f);
				Dust dust = Dust.NewDustDirect(from, 1, 1,
					Main.rand.NextBool(2) ? DustID.Shadowflame : DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 1.25f);
				dust.noGravity = true;
			}

			for (int i = 0; i < 12; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(2.2f, 2.2f);
				Dust dust = Dust.NewDustDirect(to, 1, 1, DustID.GemRuby,
					velocity.X, velocity.Y, 100, default, 1.05f);
				dust.noGravity = true;
			}

			SoundEngine.PlaySound(SoundID.Item8 with { Volume = 0.55f, Pitch = 0.3f }, to);
			SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.35f, Pitch = -0.2f }, from);
		}
	}
}
