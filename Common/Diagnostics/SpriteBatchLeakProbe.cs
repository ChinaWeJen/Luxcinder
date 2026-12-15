using System;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Diagnostics
{
	/// <summary>
	/// 临时诊断：整条引擎只有一份 <see cref="SpriteBatch"/>，任何绘制路径 <c>Begin</c> 后漏掉 <c>End</c>，
	/// 原版下一次 <c>Begin</c> 就抛 “Begin has been called before calling End” 并把整局崩掉。
	/// 这里只做两件事：
	/// <list type="number">
	/// <item>记录每个 <c>Begin</c> 的调用者；</item>
	/// <item>发现非法 <c>Begin</c> 时，把「漏开的那个调用者」写进日志，并替它收尾让游戏继续。</item>
	/// </list>
	/// 凶手定位、修掉之后把 <see cref="Enabled"/> 改 false（或删掉本文件）即可。
	/// </summary>
	public sealed class SpriteBatchLeakProbe : ModSystem
	{
		internal const bool Enabled = true;
		private const int MaxReports = 12;

		private delegate void BeginDelegate(SpriteBatch self, SpriteSortMode sortMode, BlendState blendState,
			SamplerState samplerState, DepthStencilState depthStencilState, RasterizerState rasterizerState,
			Effect effect, Matrix transformMatrix);

		private delegate void EndDelegate(SpriteBatch self);

		private static Action<BeginDelegate, SpriteBatch, SpriteSortMode, BlendState, SamplerState, DepthStencilState,
			RasterizerState, Effect, Matrix> _beginHook;

		private static Action<EndDelegate, SpriteBatch> _endHook;

		private static bool _begun;
		private static bool _installed;
		private static string _pendingCaller = "?";
		private static int _reports;
		private static int _endReports;
		private static FieldInfo _beginCalledField;
		private static Mod _mod;

		public override bool IsLoadingEnabled(Mod mod) => Enabled && !Main.dedServ;

		public override void Load()
		{
			_mod = Mod;
			try
			{
				MethodInfo begin = typeof(SpriteBatch).GetMethod("Begin", BindingFlags.Instance | BindingFlags.Public,
					null,
					[typeof(SpriteSortMode), typeof(BlendState), typeof(SamplerState), typeof(DepthStencilState),
						typeof(RasterizerState), typeof(Effect), typeof(Matrix)],
					null);
				MethodInfo end = typeof(SpriteBatch).GetMethod("End", BindingFlags.Instance | BindingFlags.Public,
					null, Type.EmptyTypes, null);

				if (begin is null || end is null)
				{
					Mod.Logger.Warn("[BatchProbe] 找不到 SpriteBatch.Begin/End，诊断未启用。");
					return;
				}

				_beginHook = HookBegin;
				_endHook = HookEnd;
				MonoModHooks.Add(begin, _beginHook);
				MonoModHooks.Add(end, _endHook);
				_installed = true;

				// FNA 内部状态：没开批次就 End 会抛 InvalidOperationException，
				// tML 的 SyncProxy 会先把异常记成一条 Warn（哪怕调用方随后 catch），
				// 所以先读这个字段，只在真的开着时才收尾/转发。
				_beginCalledField = typeof(SpriteBatch).GetField("beginCalled",
					BindingFlags.Instance | BindingFlags.NonPublic);

				Mod.Logger.Info("[BatchProbe] SpriteBatch 泄漏探针已启用。");
			}
			catch (Exception exception)
			{
				Mod.Logger.Warn($"[BatchProbe] 安装失败，诊断未启用：{exception}");
			}
		}

		public override void Unload()
		{
			_begun = false;
			_installed = false;
			_pendingCaller = "?";
			_beginCalledField = null;
			_beginHook = null;
			_endHook = null;
		}

		/// <summary>探针是否已挂上（挂上时 <see cref="BatchOpen"/> 才是可信的）。</summary>
		public static bool Tracking => _installed;

		/// <summary>
		/// 运行期开关（配置里「性能诊断 → SpriteBatch 泄漏探针」）。默认关：
		/// 每次 Begin 都要抓调用栈，长期开着是纯浪费，只在查泄漏时开。
		/// </summary>
		public static bool RuntimeEnabled { get; set; }

		/// <summary>当前是否有一个 Begin 还没有配对的 End（探针未启用时恒为 false）。</summary>
		public static bool BatchOpen => _installed && _begun;

		private static void HookBegin(BeginDelegate orig, SpriteBatch self, SpriteSortMode sortMode,
			BlendState blendState, SamplerState samplerState, DepthStencilState depthStencilState,
			RasterizerState rasterizerState, Effect effect, Matrix transformMatrix)
		{
			if (!RuntimeEnabled)
			{
				orig(self, sortMode, blendState, samplerState, depthStencilState, rasterizerState, effect,
					transformMatrix);
				return;
			}

			bool tracked = self is not null && ReferenceEquals(self, Main.spriteBatch);
			if (tracked)
			{
				if (_begun)
				{
					ReportLeak();
					_begun = false;

					// 只在这个批次真的还开着时才替它收尾；否则 FNA 会抛
					// "End was called, but Begin has not yet been called"。
					if (OpenState(self) != false)
					{
						try { self.End(); }
						catch { /* 收尾失败也不能再抛 */ }
					}
				}

				_pendingCaller = CaptureCaller();
				_begun = true;
			}

			try
			{
				orig(self, sortMode, blendState, samplerState, depthStencilState, rasterizerState, effect,
					transformMatrix);
			}
			catch
			{
				if (tracked)
					_begun = false;
				throw;
			}
		}

		private static void HookEnd(EndDelegate orig, SpriteBatch self)
		{
			if (!RuntimeEnabled)
			{
				orig(self);
				return;
			}

			bool tracked = self is not null && ReferenceEquals(self, Main.spriteBatch);
			if (tracked)
				_begun = false;

			// 没开着的批次再 End 只会换来 FNA 的 InvalidOperationException（并被 tML 记一条 Warn），
			// 诊断探针不该制造异常：跳过并记一次即可。
			if (OpenState(self) == false)
			{
				ReportUnbalancedEnd();
				return;
			}

			orig(self);
		}

		/// <summary>
		/// FNA 的私有 <c>beginCalled</c>：true=有开着的批次，false=没开，null=读不到（退化为旧行为）。
		/// </summary>
		private static bool? OpenState(SpriteBatch self)
		{
			if (_beginCalledField is null || self is null)
				return null;

			try
			{
				return _beginCalledField.GetValue(self) is true;
			}
			catch
			{
				return null;
			}
		}

		private static void ReportUnbalancedEnd()
		{
			if (++_endReports > MaxReports)
				return;

			_mod?.Logger.Warn(
				"[BatchProbe] 收到一个没有配对 Begin 的 End，已跳过（避免 FNA 抛异常）。\n" +
				$"  调用位置: {CaptureCaller()}\n" +
				$"  tick={Main.GameUpdateCount} gameMenu={Main.gameMenu}");
		}

		private static void ReportLeak()
		{
			_reports++;
			if (_reports > MaxReports)
				return;

			string subworld = SubworldSystem.Current?.Name ?? "-";
			string filters = Main.gameMenu ? "-" : Terraria.Graphics.Effects.Filters.Scene.HasActiveFilter().ToString();
			string current = CaptureCaller();

			_mod?.Logger.Error(
				"[BatchProbe] SpriteBatch 被漏开：上一个 Begin 没有配对的 End。\n" +
				$"  漏开者: {_pendingCaller}\n" +
				$"  现在又 Begin 的位置: {current}\n" +
				$"  tick={Main.GameUpdateCount} gameMenu={Main.gameMenu} hideUI={Main.hideUI} " +
				$"subworld={subworld} filtersActive={filters}\n" +
				$"  当前调用栈:\n{new StackTrace(2, true)}");
		}

		/// <summary>抓第一个不属于 SpriteBatch 自身（重载链）与 MonoMod 调度器的调用者。</summary>
		private static string CaptureCaller()
		{
			try
			{
				var trace = new StackTrace(1, false);
				for (int i = 0; i < trace.FrameCount; i++)
				{
					MethodBase method = trace.GetFrame(i)?.GetMethod();
					if (method is null)
						continue;
					Type type = method.DeclaringType;
					if (type is null)
						continue;
					if (type == typeof(SpriteBatch) || type == typeof(SpriteBatchLeakProbe))
						continue;
					if (type.Namespace?.StartsWith("MonoMod", StringComparison.Ordinal) == true)
						continue;
					return $"{type.FullName}.{method.Name}";
				}
			}
			catch
			{
				// 诊断代码绝不允许把游戏搞崩
			}

			return "?";
		}
	}
}
