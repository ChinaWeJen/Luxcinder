using System;
using Luxcinder.Content.Items.QuenchedSeries;
using Luxcinder.Content.Projectiles.QuenchedSeries;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 合金撕裂者玩家状态（2026-12-20）：
	/// <list type="bullet">
	/// <item>记录三连挥砍计数：第 3 下触发<b>原地跳回旋斩</b>（伪 3D）；</item>
	/// <item>回旋斩期间由 <see cref="AlloyRipperSwing"/> 写入视觉起跳高度与身体自转角，
	/// 这里在 <see cref="TransformDrawData"/> 里把玩家整组 DrawData 抬高并做水平压扁（伪 3D 转身）。</item>
	/// </list>
	/// </summary>
	public sealed class AlloyRipperPlayer : ModPlayer
	{
		/// <summary>连击窗口（帧）：超过这个时间没出下一刀就从第 1 段重新数。</summary>
		private const int ComboWindowTicks = 80;

		private int _comboIndex;
		private int _comboTimer;

		/// <summary>视觉起跳高度（像素，向上）。</summary>
		public float SpinHop { get; set; }

		/// <summary>身体伪 3D 自转角（弧度，绕竖直轴）。</summary>
		public float SpinYaw { get; set; }

		/// <summary>当前正在写入视觉姿态的回旋斩弹幕索引，避免误清别人的状态。</summary>
		public int SpinProjectileIndex { get; set; } = -1;

		/// <summary>
		/// 登记一次挥砍；返回 true 表示这一下是第 3 段回旋斩。
		/// </summary>
		public bool RegisterSwing()
		{
			if (_comboTimer <= 0)
				_comboIndex = 0;

			_comboIndex++;
			_comboTimer = ComboWindowTicks;

			if (_comboIndex >= 3)
			{
				_comboIndex = 0;
				return true;
			}

			return false;
		}

		public override void PostUpdate()
		{
			if (_comboTimer > 0)
			{
				_comboTimer--;
				if (_comboTimer <= 0)
					_comboIndex = 0;
			}

			// 回旋斩弹幕被异常移除时兜底清掉视觉姿态，避免玩家卡在压扁/悬空状态
			if ((SpinHop != 0f || SpinYaw != 0f) && SpinProjectileIndex >= 0)
			{
				if (SpinProjectileIndex >= Main.maxProjectiles
					|| !Main.projectile[SpinProjectileIndex].active
					|| Main.projectile[SpinProjectileIndex].owner != Player.whoAmI
					|| Main.projectile[SpinProjectileIndex].ModProjectile is not AlloyRipperSwing)
				{
					ClearSpinPose();
				}
			}
		}

		public void ClearSpinPose()
		{
			SpinHop = 0f;
			SpinYaw = 0f;
			SpinProjectileIndex = -1;
		}

		/// <summary>
		/// 整组玩家绘制数据做伪 3D 处理：
		/// <list type="bullet">
		/// <item>起跳：所有部分 Y 统一上移 <see cref="SpinHop"/>；</item>
		/// <item>自转：以玩家中心为轴做水平投影压缩（X 位移与 X 缩放乘 cos(yaw)），
		/// 越过 90° 后压成负值自然镜像，看起来像整个人绕竖轴转了一圈。</item>
		/// </list>
		/// </summary>
		public override void TransformDrawData(ref PlayerDrawSet drawInfo)
		{
			if (drawInfo.drawPlayer != Player)
				return;

			float hop = SpinHop;
			float yaw = SpinYaw;
			float cos = MathF.Cos(yaw);
			bool spinning = MathF.Abs(MathF.Sin(yaw)) > 0.001f || cos < 0.999f;
			if (hop <= 0.01f && !spinning)
				return;

			// 窄到 0 附近时保留一点厚度，避免整张图缩成一条线闪一下
			float sx = MathF.Abs(cos) < 0.12f ? (cos >= 0f ? 0.12f : -0.12f) : cos;
			float absSx = MathF.Abs(sx);

			Vector2 pivot = Player.Center - Main.screenPosition;
			var cache = drawInfo.DrawDataCache;
			for (int i = 0; i < cache.Count; i++)
			{
				DrawData data = cache[i];
				data.position.X = pivot.X + (data.position.X - pivot.X) * sx;
				data.position.Y -= hop;
				data.scale.X *= absSx;
				cache[i] = data;
			}
		}
	}
}
