using System;
using Terraria;
using Terraria.IO;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 把「使用 Luxcinder 启动画面」设置同步到 tModLoader 的资源包开关。
/// </summary>
/// <remarks>
/// splash 在模组加载之前绘制（<c>AssetInitializer.LoadSplashAssets</c> 早于
/// <c>ModLoader.BeginLoad</c>），所以本次启动改不了画面；这里改的是内存里的
/// <see cref="ResourcePack.IsEnabled"/> 再调 <see cref="Main.SaveSettings"/>，
/// 由 <c>Main.SaveResourcePacks</c> 读取实时列表写回 config.json，于下次启动生效。
/// </remarks>
public sealed class SplashResourcePackSync : ModSystem
{
	/// <summary>资源包目录名 / Workshop 条目名。</summary>
	public const string PackName = "LuxcinderSplash";

	public override void PostSetupContent()
	{
		if (Main.dedServ)
			return;

		// 模组加载在线程池上，改列表与写配置文件都放回主线程。
		Main.QueueMainThreadAction(Apply);
	}

	/// <summary>按当前客户端配置启用/禁用资源包；状态有变化才落盘。</summary>
	public static void Apply()
	{
		// 加载期 ConfigManager.Add 会先触发 OnChanged，此时 Instance 尚未赋值，必须静默跳过。
		if (Configs.LuxcinderClientConfig.Instance is not { } config)
			return;

		ResourcePackList list = Main.AssetSourceController?.ActiveResourcePackList;
		if (list == null)
			return;

		bool useCustom = config.UseLuxcinderSplash;
		bool changed = false;

		foreach (ResourcePack pack in list.AllPacks)
		{
			if (!string.Equals(pack.FileName, PackName, StringComparison.OrdinalIgnoreCase))
				continue;

			if (pack.IsEnabled == useCustom)
				continue;

			pack.IsEnabled = useCustom;
			changed = true;
		}

		if (changed)
			Main.SaveSettings();
	}
}
