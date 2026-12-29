using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Terraria;
using Terraria.Audio;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities.FileBrowser;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>
	/// 玫瑰 · 用户音乐播放器（2026-11-21，DxP 需求）。
	/// <para>
	/// 玩家可以把<b>自己的音乐文件</b>导入到 <see cref="FolderPath"/>（ogg / wav / mp3），
	/// 按 <c>U</c>（<c>Luxcinder.VowroseMusicKeybind</c>）开始播放 / 逐首切歌，按 <c>Y</c>（检视键）停止。
	/// 音量<b>直接吃游戏设置里的音乐音量</b>（<c>Main.musicVolume</c>，每帧同步），
	/// 小圈的可视化 bar 也就跟着它变高变矮、归零即整圈不画。
	/// </para>
	/// <para>
	/// <b>为什么不用 <c>MusicLoader</c></b>：它的 <c>AddMusic</c> 只允许在 mod 加载期调用，
	/// 且只能读 mod 包内资源——运行时导入的外部文件根本进不去。
	/// 这里用自研的 <see cref="AnalyzedAudioTrack"/>（继承 tML 的 <see cref="ASoundEffectBasedAudioTrack"/>，
	/// 复用它那套 DynamicSoundEffectInstance 管线），自己每帧调 <c>Update()</c> 续缓冲、自己 <c>Play()</c>，
	/// 与原版音乐互不干扰；<b>顺手在提交 PCM 时做 FFT</b>，于是可视化拿到的是真频谱
	/// （见 <see cref="HasRealSpectrum"/> / <see cref="SpectrumBands"/>）。
	/// </para>
	/// <para>
	/// <b>循环</b>：三种格式都在解码器内部 EOF 处回头补满（ogg 尊重 <c>LOOPSTART/LOOPEND</c> 标签），
	/// 数字音源听感上就是首尾相接的循环。
	/// </para>
	/// <para>纯客户端：音乐不放包、不同步，多人下各自播各自的。</para>
	/// </summary>
	public sealed class VowroseMusicPlayer : ModSystem
	{
		/// <summary>支持的扩展名（与 tML 音乐加载器一致：mp3 / ogg / wav）。</summary>
		public static readonly string[] SupportedExtensions = { ".mp3", ".ogg", ".wav" };

		/// <summary>音乐库目录：玩家可以直接把文件丢进来，也可以按 Shift+U 走文件选择框导入。</summary>
		public static string FolderPath => Path.Combine(Main.SavePath, "Luxcinder", "UserMusic");

		private static readonly List<string> Tracks = new();
		private static AnalyzedAudioTrack _track;
		private static int _index = -1;
		private static float _fade;          // 0~1：起播淡入 / 停止淡出（柱高也跟着它收）
		private static bool _stopping;
		private static int _seed;            // 伪频谱相位种子（环境音乐回退时用）
		private static string _currentName = string.Empty;
		private static int _restartGuard;
		private static bool _suppressingVanillaMusic;
		private static int _mainThreadId;

		/// <summary>是否有一首曲子在"装载中/播放中/淡出中"（<see cref="Stop"/> 后变 false）。</summary>
		public static bool IsActive => _track is not null;

		/// <summary>是否正在出声（淡出中仍算 playing，音量由 <see cref="_fade"/> 收）。</summary>
		public static bool IsPlaying => _track is { IsPlaying: true };

		/// <summary>当前曲名（不含扩展名，给状态提示用）。</summary>
		public static string CurrentName => _currentName;

		/// <summary>库里一共有几首。</summary>
		public static int TrackCount => Tracks.Count;

		/// <summary>伪频谱相位种子：同一首环境音乐固定、换一首就变（用户音乐走真频谱时不用它）。</summary>
		public static int VisualizerSeed => _seed;

		/// <summary>当前是否有可用的真频谱（正在放用户导入的音乐 = true）。</summary>
		public static bool HasRealSpectrum => _track is not null;

		/// <summary>真频谱各频段幅度（0~1，快攻慢放平滑）；没有曲目时返回空数组。</summary>
		public static float[] SpectrumBands => _track is null ? Array.Empty<float>() : _track.Bands;

		/// <summary>真频谱各频段峰值保持（慢衰减）；没有曲目时返回空数组。</summary>
		public static float[] SpectrumPeaks => _track is null ? Array.Empty<float>() : _track.Peaks;

		/// <summary>当前用户曲目的谱通量（0~1）；没在放用户音乐时返回 0。</summary>
		public static float SpectralFlux => _track is null ? 0f : _track.Flux;

		/// <summary>当前用户曲目的节拍脉冲包络（0~1）；没在放用户音乐时返回 0。</summary>
		public static float BeatPulse => _track is null ? 0f : _track.BeatPulse;

		/// <summary>当前用户曲目的播放进度（0~1）；未知或没放时返回 0。</summary>
		public static float TrackProgress => _track is null ? 0f : _track.TrackProgress;

		/// <summary>
		/// 可视化 bar 的"电平"（0~1）= 游戏音乐音量 × 起播/停止淡入淡出。
		/// 玩家把设置里的音乐音量调小 → 柱子变矮；调到 0 → 返回 0（整圈不画）。
		/// </summary>
		public static float Level => IsActive
			? MathHelper.Clamp(Main.musicVolume * _fade, 0f, 1f)
			: 0f;

		// ================= 生命周期 =================

		public override void UpdateUI(GameTime gameTime)
		{
			if (Main.dedServ)
				return;

			_mainThreadId = Environment.CurrentManagedThreadId;

			// 退回主菜单 / 世界卸载后不残留：进菜单直接收干净
			if (Main.gameMenu)
			{
				if (IsActive)
					StopImmediate();
				return;
			}

			if (_track is null)
				return;

			// 放自己的音乐时把原版 BGM 压静音（DxP 2026-11-21）；停止/换歌时还原
			SuppressVanillaMusic();

			try
			{
				_track.Update();          // 流式轨道：续 DynamicSoundEffectInstance 的缓冲
				_track.PublishSpectrum((float)gameTime.ElapsedGameTime.TotalSeconds); // FFT 结果做平滑（可视化直接读）
			}
			catch (Exception ex)
			{
				LogError($"[VowroseMusic] Track update failed ('{_currentName}'): {ex}");
				StopImmediate();
				return;
			}

			// 淡入 / 淡出（20 帧一档 ≈ 0.33 秒，不做硬切）
			const float FadeStep = 1f / 20f;
			_fade = MathHelper.Clamp(_fade + (_stopping ? -FadeStep : FadeStep), 0f, 1f);
			ApplyVolume();

			if (_stopping)
			{
				if (_fade <= 0.0001f)
					StopImmediate();
				return;
			}

			// 兜底循环：三种格式都会在解码器内部 EOF 回头（见 AnalyzedAudioTrack），正常不会走到这里；
			// 万一声卡缓冲/解码异常让实例停了，检测到"没在播"就 Reuse + Play 从头再来；
			// 连续失败则退避（30 帧一次，不空转）。
			if (!IsPlaying)
			{
				if (_restartGuard > 0)
				{
					_restartGuard--;
					return;
				}

				try
				{
					_track.Reuse();
					_track.Play();
					ApplyVolume();
					_restartGuard = 30;
				}
				catch (Exception ex)
				{
					LogError($"[VowroseMusic] Track restart failed ('{_currentName}'): {ex}");
					StopImmediate();
				}
			}
		}

		public override void OnWorldUnload()
		{
			// 世界卸载回调在 ThreadPool 上跑，FNA 音频必须在主线程停
			QueueStopOnMainThread();
		}

		public override void Unload()
		{
			// mod 卸载也可能不在主线程；排队停，排不上就让它泄漏，绝不后台碰 FNA
			QueueStopOnMainThread();
			Tracks.Clear();
		}

		/// <summary>
		/// 把停止操作排到主线程。FNA 的 <c>SoundEffectInstance.Stop/Dispose</c> 只允许主线程调用，
		/// 后台调用会抛 <c>ThreadStateException</c> 且留下未释放的原生实例（耳机热插拔时可能直接崩）。
		/// </summary>
		private static void QueueStopOnMainThread()
		{
			try
			{
				Main.QueueMainThreadAction(() =>
				{
					_mainThreadId = Environment.CurrentManagedThreadId;
					StopImmediate();
				});
			}
			catch
			{
				// 游戏正在关闭时 Main 可能已不可用；宁可泄漏也不要后台碰 FNA
			}
		}

		// ================= 对外操作 =================

		/// <summary>
		/// U 键：库里没歌 → 打开文件选择框导入（导进来就立刻播）；有歌 → 播放 / 切下一首（循环）。
		/// </summary>
		public static void PlayNext()
		{
			if (Main.dedServ)
				return;

			RefreshTracks();

			if (Tracks.Count == 0)
			{
				ImportFromDialog();
				RefreshTracks();
				if (Tracks.Count == 0)
				{
					Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.NoFiles", FolderPath),
						new Color(200, 200, 220));
					return;
				}

				Play(0);
				return;
			}

			int next = IsActive ? (_index + 1) % Tracks.Count : 0;
			Play(next);
		}

		/// <summary>打开系统文件选择框，把选中的音乐复制进 <see cref="FolderPath"/>。返回是否真的导入了文件。</summary>
		public static bool ImportFromDialog()
		{
			if (Main.dedServ)
				return false;

			try
			{
				Directory.CreateDirectory(FolderPath);

				var filters = new[]
				{
					new ExtensionFilter(
						Language.GetTextValue("Mods.Luxcinder.VowroseMusic.DialogFilter"),
						SupportedExtensions)
				};

				string picked = FileBrowser.OpenFilePanel(
					Language.GetTextValue("Mods.Luxcinder.VowroseMusic.DialogTitle"), filters);
				if (string.IsNullOrWhiteSpace(picked) || !File.Exists(picked))
					return false;   // 玩家取消了

				string ext = Path.GetExtension(picked).ToLowerInvariant();
				if (!SupportedExtensions.Contains(ext))
				{
					Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.Unsupported", ext),
						Color.OrangeRed);
					return false;
				}

				string dest = Path.Combine(FolderPath, Path.GetFileName(picked));
				if (!string.Equals(Path.GetFullPath(picked), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
					File.Copy(picked, dest, overwrite: true);

				RefreshTracks();
				Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.Imported",
					Path.GetFileName(picked), Tracks.Count), new Color(150, 210, 255));
				return true;
			}
			catch (Exception ex)
			{
				LogError($"[VowroseMusic] Import failed: {ex}");
				Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.ImportFailed", ex.Message),
					Color.OrangeRed);
				return false;
			}
		}

		/// <summary>停止播放（默认淡出 0.33 秒；<paramref name="immediate"/> = 立刻切断）。</summary>
		public static void Stop(bool immediate = false)
		{
			if (_track is null)
				return;

			if (immediate || _fade <= 0.0001f)
			{
				StopImmediate();
				return;
			}

			_stopping = true;
		}

		/// <summary>重新扫描音乐库（玩家可能刚往目录里丢了文件）。</summary>
		public static void RefreshTracks()
		{
			if (Main.dedServ)
				return;

			Tracks.Clear();
			try
			{
				if (!Directory.Exists(FolderPath))
					Directory.CreateDirectory(FolderPath);

				Tracks.AddRange(Directory.EnumerateFiles(FolderPath)
					.Where(p => SupportedExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()))
					.OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase));
			}
			catch (Exception ex)
			{
				LogError($"[VowroseMusic] Failed to scan '{FolderPath}': {ex}");
			}
		}

		// ================= 内部 =================

		/// <summary>静态方法里拿不到 <c>Mod.Logger</c>（那是实例属性），统一走这里。</summary>
		private static void LogError(string message)
		{
			try
			{
				ModContent.GetInstance<VowroseMusicPlayer>().Mod.Logger.Error(message);
			}
			catch
			{
				// 卸载阶段拿不到 Mod 实例时就算了，不能因为日志把卸载搞崩
			}
		}

		private static void Play(int index)
		{
			RefreshTracks();
			if (index < 0 || index >= Tracks.Count)
				return;

			StopImmediate(restoreVanillaMusic: false);

			string path = Tracks[index];
			string ext = Path.GetExtension(path).ToLowerInvariant();
			Stream stream = null;
			AnalyzedAudioTrack track = null;

			try
			{
				stream = File.OpenRead(path);
				track = ext switch
				{
					".ogg" => new OggAnalyzedTrack(stream),
					".wav" => new WavAnalyzedTrack(stream),
					".mp3" => new Mp3AnalyzedTrack(stream),
					_ => null,
				};

				if (track is null)
				{
					stream.Dispose();
					Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.Unsupported", ext),
						Color.OrangeRed);
					return;
				}

				_track = track;
				_index = index;
				_currentName = Path.GetFileNameWithoutExtension(path);
				_seed = StableSeed(_currentName);
				_fade = 0f;
				_stopping = false;
				_restartGuard = 30;

				ApplyVolume();
				_track.Play();
				ApplyVolume();

				Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.NowPlaying",
					_currentName, index + 1, Tracks.Count), new Color(180, 230, 255));
			}
			catch (Exception ex)
			{
				LogError($"[VowroseMusic] Failed to play '{path}': {ex}");
				Main.NewText(Language.GetTextValue("Mods.Luxcinder.VowroseMusic.ImportFailed", ex.Message),
					Color.OrangeRed);

				try { track?.Dispose(); } catch { }
				try { if (track is null) stream?.Dispose(); } catch { }
				StopImmediate();
			}
		}

		private static void StopImmediate(bool restoreVanillaMusic = true)
		{
			int currentThread = Environment.CurrentManagedThreadId;
			if (_mainThreadId == 0)
				_mainThreadId = currentThread;
			else if (currentThread != _mainThreadId)
			{
				// 不在主线程：绝不直接碰 FNA，排队重试
				try
				{
					Main.QueueMainThreadAction(() =>
					{
						_mainThreadId = Environment.CurrentManagedThreadId;
						StopImmediate(restoreVanillaMusic);
					});
				}
				catch { }

				return;
			}

			// 先把原版 BGM 放回来（不然它要等自己 +0.005/帧 爬 3 秒）；
			// 换歌时传 false——否则切歌瞬间原版会窜一下再被压回去。
			if (restoreVanillaMusic)
				RestoreVanillaMusic();

			if (_track is not null)
			{
				try { _track.Stop(AudioStopOptions.Immediate); } catch { }
				try { _track.Dispose(); } catch { }
				_track = null;
			}

			_index = -1;
			_fade = 0f;
			_stopping = false;
			_currentName = string.Empty;
			_seed = 0;
		}

		/// <summary>
		/// 把<b>原版 BGM</b>压静音（DxP 2026-11-21：放自己的音乐时原版还在响）。
		/// <para>
		/// 原版 <c>Main.UpdateAudio</c> 实证：每帧按 <c>musicFade[i] * musicVolume</c> 算各曲目音量，
		/// 再把 <c>musicFade[i]</c> 往 1 爬（<c>ASoundEffectBasedAudioTrack</c> 的 +0.005/帧）。
		/// 所以只要每帧在 <c>UpdateAudio</c> 之后把 fade 清零，下一帧音量就是 0。
		/// </para>
		/// <para>
		/// <b>28（云/水声）与 45（风声）不能清</b>：它们走 <c>UpdateAmbientCue*</c>，fade 被当作
		/// 状态量（<c>ref trackVolume</c>），清零会把环境音压到 0.5% 而非静音。音乐只清其余曲目。
		/// </para>
		/// </summary>
		private static void SuppressVanillaMusic()
		{
			if (Main.dedServ)
				return;

			float[] fade = Main.musicFade;
			if (fade is null || fade.Length == 0)
				return;

			_suppressingVanillaMusic = true;

			// 每帧 -0.06 ⇒ 约 0.3 秒收干净，和自己的淡入同步，不做硬切
			const float StopStep = 0.06f;

			for (int i = 1; i < fade.Length; i++)
			{
				if (i == AmbientCloudsTrack || i == AmbientWindTrack)
					continue;

				fade[i] = MathF.Max(0f, fade[i] - StopStep);
			}
		}

		/// <summary>停止用户音乐时把原版 BGM 立刻放回来（当前场景曲目给满 fade，其余保持 0）。</summary>
		private static void RestoreVanillaMusic()
		{
			if (!_suppressingVanillaMusic)
				return;

			_suppressingVanillaMusic = false;

			if (Main.dedServ)
				return;

			float[] fade = Main.musicFade;
			if (fade is null || fade.Length == 0)
				return;

			for (int i = 1; i < fade.Length; i++)
			{
				if (i == AmbientCloudsTrack || i == AmbientWindTrack)
					continue;

				fade[i] = 0f;
			}

			int current = Main.curMusic;
			if (current > 0 && current < fade.Length)
				fade[current] = 1f;
		}

		/// <summary>原版"云/水声"环境音轨索引（<c>Main.UpdateAudio</c> 的 <c>case 28</c>）。</summary>
		private const int AmbientCloudsTrack = 28;

		/// <summary>原版"风声"环境音轨索引（<c>Main.UpdateAudio</c> 的 <c>case 45</c>）。</summary>
		private const int AmbientWindTrack = 45;

		/// <summary>
		/// 音量同步：走 tML 轨道自己的 <c>"Volume"</c> 变量 ⇒ 与原版音乐<b>同一条 XACT 音量映射</b>
		/// （<c>ASoundEffectBasedAudioTrack.ReMapVolumeToMatchXact</c>），听感与游戏内音乐一致；
		/// 音量恰好为 0 时改走 <c>"VolumeDirect"</c>——映射公式在 0 处仍留 ~1.4% 残响，会"关不死"。
		/// </summary>
		private static void ApplyVolume()
		{
			if (_track is null)
				return;

			float target = MathHelper.Clamp(Main.musicVolume * _fade, 0f, 1f);
			if (target <= 0.0001f)
				_track.SetVariable("VolumeDirect", 0f);
			else
				_track.SetVariable("Volume", target);
		}

		/// <summary>曲名 → 稳定的伪频谱相位种子（同一首歌每次播放花样一致）。</summary>
		private static int StableSeed(string name)
		{
			unchecked
			{
				int hash = 17;
				foreach (char c in name)
					hash = hash * 31 + c;
				return (hash & 0x7FFFFFFF) % 100000;
			}
		}
	}
}
