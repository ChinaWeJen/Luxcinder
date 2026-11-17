using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 主菜单音乐接管：原版菜单（MenuJourneysEnd 等）每帧在 <c>Main.UpdateAudio_DecideOnNewMusic</c> 里把
/// <c>Main.newMusic</c> 写成 50（tML 菜单音乐槽），我们在它的 HookGen post-hook 里改写成模组的 StartupTheme 槽。
/// 时序实证（tML patch）：原版在 DecideOnNewMusic 内写 newMusic=50，之后 UpdateAudio 主体才执行
/// <c>curMusic = newMusic</c>——post-hook 的改写在本帧生效，槽 50 经 UpdateCommonTrackTowardStopping 自然淡出。
/// </summary>
/// <remarks>
/// 历史教训：MonoModHooks.Add 手工 detour 对该私有方法**两次实证无效**（SplashMusicFade 与本系统初版，
/// 打点从未出现）——本项目的运行时里手工 detour 不拦截，必须走 tML 官方 HookGen（TerrariaHooks.dll，
/// 形态为 On_Main.XxxEvent）。
/// splash 期间模组尚未加载 → hook 不存在，不会干扰（splash 由资源包 Music_50 烤好的淡出时间线负责）。
/// </remarks>
public sealed class StartupMenuMusicTakeoverSystem : ModSystem
{
	private const string StartupMusicPath = "Assets/Music/Menu/StartupTheme";

	private static Mod _mod;
	private static bool _diagLogged;

	public override void Load()
	{
		_mod = Mod;

		On_Main.UpdateAudio_DecideOnNewMusic += DecideHook;
	}

	public override void Unload()
	{
		On_Main.UpdateAudio_DecideOnNewMusic -= DecideHook;
		_mod = null;
	}

	private static void DecideHook(On_Main.orig_UpdateAudio_DecideOnNewMusic orig, Main self)
	{
		orig(self);

		// 诊断：证明 hook 有没有被调到（守门之前，仅首次）
		if (!_diagLogged)
		{
			_diagLogged = true;
			_mod?.Logger.Info($"[StartupMenuMusic] hook reached: gameMenu={Main.gameMenu} showSplash={Main.showSplash}");
		}

		// 只在主菜单 + 用户开了“启动主题曲”时接管；游戏内/关配置 = 完全原版行为
		if (!Main.gameMenu || Main.showSplash)
			return;

		if (!Configs.LuxcinderClientConfig.Instance.UseStartupMenuMusic)
			return;

		int slot = MusicLoader.GetMusicSlot(_mod, StartupMusicPath);
		if (slot <= 0)
		{
			if (!_diagSlotLogged)
			{
				_diagSlotLogged = true;
				_mod?.Logger.Info($"[StartupMenuMusic] guard passed but slot invalid: slot={slot} curMusic={Main.curMusic}");
			}
			return;
		}

		Main.newMusic = slot;

		// 消除切歌回声：槽 50 若还在响（游戏内 Reload 后重播 splash 段），立即静音。
		// 原版 TowardStopping 要等新轨 fade > 0.25 才开始 -0.005/帧 下压（约 4 秒重叠），
		// 同曲双播听感极差；直接把它的系数归零，音量变量当帧变 0，旧轨随后自然 Stop。
		if (Main.curMusic == 50)
		{
			Main.musicFade[50] = 0f;
		}

		if (!_diagTakeoverLogged)
		{
			_diagTakeoverLogged = true;
			_mod?.Logger.Info($"[StartupMenuMusic] takeover active: slot={slot} prevCurMusic={Main.curMusic} musicFade50={Main.musicFade[50]:0.00}");
		}
	}

	private static bool _diagSlotLogged;
	private static bool _diagTakeoverLogged;
}
