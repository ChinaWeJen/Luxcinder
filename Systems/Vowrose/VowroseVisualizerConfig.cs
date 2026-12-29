#nullable disable
using System;
using System.Runtime.CompilerServices;
using Terraria.ModLoader;

namespace Luxcinder.Systems.Vowrose;

/// <summary>誓约玫瑰检视音乐可视化特效开关（来自 LuxSR 客制化配置，缺省全开）。</summary>
internal struct VowroseVisualizerOptions
{
	public bool FilledCurve;
	public bool BeatPulse;
	public bool HighSparks;
	public bool BandTint;
	public bool WaveSkirt;
	public bool TrackProgress;
	public bool OuterLink;

	public static VowroseVisualizerOptions Default => new()
	{
		FilledCurve = true,
		BeatPulse = true,
		HighSparks = true,
		BandTint = true,
		WaveSkirt = true,
		TrackProgress = true,
		OuterLink = true
	};
}

/// <summary>
/// LuxSR 客制化配置桥：LuxSR 是 weakReferences，未启用/缺失时不能直接类型引用触发 JIT，
/// 仿照 <see cref="Luxcinder.Content.Projectiles.Mission.SourceSpiritColors"/> 用
/// [JITWhenModsEnabled] + NoInlining 延迟解析，失败回退全开默认值。
/// </summary>
internal static class VowroseVisualizerConfig
{
	private static bool _checked;
	private static bool _useLuxSr;

	private static bool UseLuxSr
	{
		get
		{
			if (!_checked)
			{
				_checked = true;
				_useLuxSr = ModLoader.HasMod("LuxSR");
			}

			return _useLuxSr;
		}
	}

	public static VowroseVisualizerOptions Read()
	{
		if (UseLuxSr)
		{
			try
			{
				return LibRead();
			}
			catch (Exception)
			{
				_useLuxSr = false;
			}
		}

		return VowroseVisualizerOptions.Default;
	}

	[JITWhenModsEnabled("LuxSR")]
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static VowroseVisualizerOptions LibRead()
	{
		return new VowroseVisualizerOptions
		{
			FilledCurve = LuxSR.Common.Graphics.VowroseVisualizerSettings.FilledCurve,
			BeatPulse = LuxSR.Common.Graphics.VowroseVisualizerSettings.BeatPulse,
			HighSparks = LuxSR.Common.Graphics.VowroseVisualizerSettings.HighSparks,
			BandTint = LuxSR.Common.Graphics.VowroseVisualizerSettings.BandTint,
			WaveSkirt = LuxSR.Common.Graphics.VowroseVisualizerSettings.WaveSkirt,
			TrackProgress = LuxSR.Common.Graphics.VowroseVisualizerSettings.TrackProgress,
			OuterLink = LuxSR.Common.Graphics.VowroseVisualizerSettings.OuterLink
		};
	}
}
