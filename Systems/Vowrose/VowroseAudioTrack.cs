using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using NVorbis;
using Terraria.Audio;
using XPT.Core.Audio.MP3Sharp;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>
	/// 带<b>实时频谱分析</b>的流式音轨基类（2026-11-21，DxP：玫瑰播放自己的音乐要走真波谱）。
	/// <para>
	/// 直接继承 tML 的 <see cref="ASoundEffectBasedAudioTrack"/>（public），复用它那套
	/// "PCM16 缓冲 → <c>DynamicSoundEffectInstance.SubmitBuffer</c>" 的播放管线，
	/// 唯一区别是：每提交一块 PCM 就顺手把这批样本降混进 2048 样本窗口做一次 FFT，
	/// 按对数频段（40 Hz ~ 16 kHz，96 段）累加出幅度，再由 <see cref="PublishSpectrum"/> 做"快攻慢放"平滑。
	/// </para>
	/// <para>
	/// 于是可视化 bar 拿到的是<b>真正的音频频谱</b>，不再是环境音乐那种正弦伪造花样。
	/// 分析在主线程（<c>Update()</c> 续缓冲时）执行，和绘制同线程，不需要锁。
	/// </para>
	/// <para>
	/// 解码器：ogg 用 tML 自带的 NVorbis（<see cref="VorbisReader"/>），mp3 用 MP3Sharp
	/// （<see cref="MP3Stream"/>，tML 的同款实现），wav 自己解 RIFF / PCM16 头。
	/// 三种都在 EOF 处回头，实现无缝循环。
	/// </para>
	/// </summary>
	internal abstract class AnalyzedAudioTrack : ASoundEffectBasedAudioTrack
	{
		/// <summary>频段数量（与可视化 bar 数量一致，直接下标对应）。</summary>
		public const int BandCount = 96;

		private const int FftSize = 2048;             // 2 的幂（≈46 ms 窗，低频分辨率 ~21 Hz）
		private const int FftMask = FftSize - 1;
		private const float MinDb = -64f;             // 动态范围：-64 dB ~ 0 dB

		private static readonly float[] Hann = BuildHann();

		private readonly float[] _bands = new float[BandCount];
		private readonly float[] _peaks = new float[BandCount];
		private readonly float[] _latest = new float[BandCount];   // 本批新分析值（取 max）
		private readonly float[] _target = new float[BandCount];   // 上次发布的稳定目标
		private readonly float[] _prevTarget = new float[BandCount]; // 上一批目标（算谱通量）
		private bool _hasLatest;
		private float _flux;
		private float _fluxAverage;
		private float _beatPulse;
		private int _beatCooldown;
		private readonly float[] _mono = new float[FftSize];
		private readonly float[] _re = new float[FftSize];
		private readonly float[] _im = new float[FftSize];
		private readonly int[] _binStart = new int[BandCount];
		private readonly int[] _binEnd = new int[BandCount];
		private readonly float _binHz;

		private int _monoWrite;
		private int _monoCount;

		/// <summary>当前各频段幅度（0~1，已做快攻慢放平滑）。</summary>
		public float[] Bands => _bands;

		/// <summary>各频段峰值保持（慢衰减，用于 VU 峰值帽）。</summary>
		public float[] Peaks => _peaks;

		/// <summary>当前谱通量（0~1，各频段正向增量归一化，用于真节拍检测）。</summary>
		public float Flux => _flux;

		/// <summary>节拍脉冲包络（0~1，检测到节拍时跳到 1 后指数衰减）。</summary>
		public float BeatPulse => _beatPulse;

		/// <summary>当前曲目播放进度 0~1（循环曲目在循环区间内回卷）；未知时返回 0。</summary>
		public virtual float TrackProgress => 0f;

		/// <summary>声道数（降混用）。</summary>
		protected readonly int Channels;

		protected AnalyzedAudioTrack(int sampleRate, int channels)
		{
			Channels = Math.Clamp(channels, 1, 8);
			_binHz = sampleRate / (float)FftSize;

			// 对数频段边界：40 Hz → min(16 kHz, Nyquist)
			float maxHz = MathF.Min(16000f, sampleRate * 0.5f - _binHz);
			float minHz = MathF.Min(40f, maxHz * 0.5f);
			float ratio = MathF.Pow(maxHz / minHz, 1f / BandCount);

			float f0 = minHz;
			for (int b = 0; b < BandCount; b++)
			{
				float f1 = f0 * ratio;
				int lo = (int)MathF.Round(f0 / _binHz);
				int hi = (int)MathF.Round(f1 / _binHz);

				_binStart[b] = Math.Clamp(lo, 1, FftSize / 2 - 1);
				_binEnd[b] = Math.Clamp(Math.Max(hi, _binStart[b]), 1, FftSize / 2 - 1);
				f0 = f1;
			}

			CreateSoundEffect(sampleRate, (AudioChannels)Channels);
		}

		/// <summary>
		/// 每帧调用一次（在 <c>Update()</c> 之后）：把最新一批分析结果做"快攻慢放"。
		/// <para>
		/// <b>不能每帧硬乘衰减</b>：音频块是约两帧才提交一次（<c>DynamicSoundEffectInstance</c> 缓冲低于 8 才补），
		/// 没来块的帧上硬衰减、来块的帧上瞬间弹满，bar 就会以 ~30 Hz 频闪（"抽搐"）。
		/// 这里改成：有新分析时更新<b>稳定目标</b>，然后按帧率无关的指数曲线靠过去。
		/// </para>
		/// </summary>
		/// <param name="deltaSeconds">本帧时长（通常 1/60）。</param>
		public void PublishSpectrum(float deltaSeconds)
		{
			// 帧率无关的指数平滑：起音快、回落慢（60 fps ≈ 起音 0.35 / 回落 0.11）
			float dt = Math.Clamp(deltaSeconds, 1f / 240f, 1f / 20f);

			// 来新音频块时才刷新目标；没来就保持上一帧的目标，让 bar/曲线稳住
			if (_hasLatest)
			{
				float fluxSum = 0f;
				for (int i = 0; i < BandCount; i++)
				{
					float next = _latest[i];
					_target[i] = next;
					_latest[i] = 0f;

					float rise = next - _prevTarget[i];
					if (rise > 0f)
						fluxSum += rise;
					_prevTarget[i] = next;
				}

				_hasLatest = false;

				// 谱通量：各频段正向增量均值（0~1）。鼓点/重拍会同时抬升多段 ⇒ 明显高于移动均值
				float flux = MathHelper.Clamp(fluxSum / BandCount * 3.2f, 0f, 1f);
				float fluxSmooth = 1f - MathF.Exp(-dt * 3f);
				_fluxAverage += (flux - _fluxAverage) * fluxSmooth;

				if (_beatCooldown > 0)
					_beatCooldown--;

				if (flux > _fluxAverage * 1.30f + 0.035f && _beatCooldown <= 0)
				{
					_beatPulse = 1f;
					_beatCooldown = 8;
				}

				_flux = flux;
			}
			else
			{
				_flux *= MathF.Exp(-dt * 12f);
				if (_beatCooldown > 0)
					_beatCooldown--;
			}

			_beatPulse *= MathF.Exp(-dt * 6.5f);
			if (_beatPulse < 0.001f)
				_beatPulse = 0f;

			float attack = 1f - MathF.Exp(-dt * 26f);
			float release = 1f - MathF.Exp(-dt * 7f);
			float peakDecay = MathF.Exp(-dt * 2.2f);

			for (int i = 0; i < BandCount; i++)
			{
				float target = _target[i];
				float current = _bands[i];

				_bands[i] = current + (target - current) * (target > current ? attack : release);
				_peaks[i] = MathF.Max(_bands[i], _peaks[i] * peakDecay);
			}
		}

		/// <summary>float 交错样本（-1~1）→ PCM16 提交 + 频谱分析。</summary>
		protected void SubmitFloatSamples(float[] interleaved, int sampleCount)
		{
			int maxSamples = _bufferToSubmit.Length / 2;
			sampleCount = Math.Clamp(sampleCount, 0, maxSamples);

			for (int i = 0; i < sampleCount; i++)
			{
				short s = (short)(MathHelper.Clamp(interleaved[i], -1f, 1f) * 32767f);
				_bufferToSubmit[i * 2] = (byte)s;
				_bufferToSubmit[i * 2 + 1] = (byte)(s >> 8);
			}

			// 尾部未填满的部分必须清零：DynamicSoundEffectInstance 会照缓冲区全长送音箱，
			// 残留上一块的数据就是可听的"咔哒"杂音。
			if (sampleCount < maxSamples)
				Array.Clear(_bufferToSubmit, sampleCount * 2, (maxSamples - sampleCount) * 2);

			_soundEffectInstance.SubmitBuffer(_bufferToSubmit);
			Analyze(interleaved, sampleCount);
		}

		/// <summary>PCM16 小端字节 → 提交 + 频谱分析（wav / mp3 走这条）。</summary>
		protected void SubmitPcm16InPlace(int byteCount)
		{
			int maxBytes = _bufferToSubmit.Length;
			byteCount = Math.Clamp(byteCount, 0, maxBytes);
			if (byteCount < maxBytes)
				Array.Clear(_bufferToSubmit, byteCount, maxBytes - byteCount);

			int samples = byteCount / 2;
			for (int i = 0; i < samples; i++)
			{
				short s = (short)(_bufferToSubmit[i * 2] | (_bufferToSubmit[i * 2 + 1] << 8));
				_temporaryBuffer[i] = s / 32768f;
			}

			_soundEffectInstance.SubmitBuffer(_bufferToSubmit);
			Analyze(_temporaryBuffer, samples);
		}

		// ================= 频谱 =================

		private void Analyze(float[] samples, int sampleCount)
		{
			// 降混成单声道，滚动写进 2048 样本窗口
			for (int i = 0; i + Channels - 1 < sampleCount; i += Channels)
			{
				float sum = 0f;
				for (int c = 0; c < Channels; c++)
					sum += samples[i + c];

				_mono[_monoWrite] = sum / Channels;
				_monoWrite = (_monoWrite + 1) & FftMask;
				if (_monoCount < FftSize)
					_monoCount++;
			}

			if (_monoCount < FftSize)
				return;   // 还没攒够一窗（< 46 ms），先不分析

			for (int n = 0; n < FftSize; n++)
			{
				_re[n] = _mono[(_monoWrite + n) & FftMask] * Hann[n];
				_im[n] = 0f;
			}

			Fft(_re, _im);
			AccumulateBands();
		}

		private void AccumulateBands()
		{
			// 单边幅度归一化：Hann 窗相干增益 0.5 ⇒ ×4/N，满刻度正弦 → 幅度 1.0 → 0 dB
			const float Scale = 4f / FftSize;

			for (int b = 0; b < BandCount; b++)
			{
				float mag = 0f;
				for (int k = _binStart[b]; k <= _binEnd[b]; k++)
				{
					float re = _re[k];
					float im = _im[k];
					float m = re * re + im * im;
					if (m > mag)
						mag = m;
				}

				float amp = MathF.Sqrt(mag) * Scale;
				float db = 20f * MathF.Log10(amp + 1e-7f);
				float v = MathHelper.Clamp((db - MinDb) * (1f / (-MinDb)), 0f, 1f);

				// 同一帧可能分析两块（PrepareBuffer 一次交 2 块），取较响的那块
				if (v > _latest[b])
					_latest[b] = v;
				_hasLatest = true;
			}
		}

		private static void Fft(float[] re, float[] im)
		{
			int n = re.Length;

			// 位反转置换
			for (int i = 1, j = 0; i < n; i++)
			{
				int bit = n >> 1;
				for (; (j & bit) != 0; bit >>= 1)
					j ^= bit;
				j ^= bit;

				if (i < j)
				{
					(re[i], re[j]) = (re[j], re[i]);
					(im[i], im[j]) = (im[j], im[i]);
				}
			}

			// 迭代蝶形
			for (int len = 2; len <= n; len <<= 1)
			{
				double ang = -2.0 * Math.PI / len;
				float wRe = (float)Math.Cos(ang);
				float wIm = (float)Math.Sin(ang);
				int half = len >> 1;

				for (int i = 0; i < n; i += len)
				{
					float curRe = 1f;
					float curIm = 0f;

					for (int k = 0; k < half; k++)
					{
						int a = i + k;
						int b = a + half;

						float uRe = re[a];
						float uIm = im[a];
						float vRe = re[b] * curRe - im[b] * curIm;
						float vIm = re[b] * curIm + im[b] * curRe;

						re[a] = uRe + vRe;
						im[a] = uIm + vIm;
						re[b] = uRe - vRe;
						im[b] = uIm - vIm;

						float nextRe = curRe * wRe - curIm * wIm;
						curIm = curRe * wIm + curIm * wRe;
						curRe = nextRe;
					}
				}
			}
		}

		private static float[] BuildHann()
		{
			var w = new float[FftSize];
			for (int i = 0; i < FftSize; i++)
				w[i] = 0.5f - 0.5f * MathF.Cos(MathHelper.TwoPi * i / (FftSize - 1));
			return w;
		}

		/// <summary>读取 ogg 的 LOOPSTART / LOOPEND 元数据（与 tML 的 <c>OGGAudioTrack</c> 同款）。</summary>
		protected static void ReadLoopTags(VorbisReader reader, out int loopStart, out int loopEnd)
		{
			loopStart = 0;
			loopEnd = 0;

			IDictionary<string, IList<string>> tags;
			try
			{
				tags = reader.Tags.All;
			}
			catch
			{
				return;   // 没标签就是整首循环，忽略
			}

			TryRead("LOOPSTART", ref loopStart);
			TryRead("LOOPEND", ref loopEnd);

			void TryRead(string key, ref int result)
			{
				if (!tags.TryGetValue(key, out var values) || values.Count == 0)
					return;

				if (int.TryParse(values[0], out int parsed))
					result = parsed;
			}
		}
	}

	/// <summary>ogg（NVorbis 解码，EOF 自动回头循环，支持 LOOPSTART/LOOPEND 标签）。</summary>
	internal sealed class OggAnalyzedTrack : AnalyzedAudioTrack
	{
		private readonly VorbisReader _reader;
		private readonly int _loopStart;
		private readonly int _loopEnd;

		public OggAnalyzedTrack(Stream stream) : this(Open(stream)) { }

		private OggAnalyzedTrack((VorbisReader reader, int rate, int channels, int loopStart, int loopEnd) probe)
			: base(probe.rate, probe.channels)
		{
			_reader = probe.reader;
			_loopStart = probe.loopStart;
			_loopEnd = probe.loopEnd;
		}

		public override float TrackProgress
		{
			get
			{
				try
				{
					long start = _loopStart;
					long end = _loopEnd > _loopStart ? _loopEnd : _reader.TotalSamples;
					long span = end - start;
					if (span <= 0)
						return 0f;

					float p = (_reader.SamplePosition - start) / (float)span;
					return MathHelper.Clamp(p - MathF.Floor(p), 0f, 1f);
				}
				catch
				{
					return 0f;
				}
			}
		}

		/// <summary>只开一次解码器：采样率 / 声道数 / 循环标签一起探，避免对同一流重复构造。</summary>
		private static (VorbisReader, int, int, int, int) Open(Stream stream)
		{
			stream.Position = 0;
			var reader = new VorbisReader(stream, closeOnDispose: true);
			ReadLoopTags(reader, out int loopStart, out int loopEnd);
			return (reader, reader.SampleRate, reader.Channels, loopStart, loopEnd);
		}

		protected override void ReadAheadPutAChunkIntoTheBuffer()
		{
			int want = _temporaryBuffer.Length;
			int read = _reader.ReadSamples(_temporaryBuffer, 0, want);

			bool pastLoopEnd = _loopEnd > 0 && _reader.SamplePosition >= _loopEnd;
			if (pastLoopEnd || read < want)
			{
				// EOF / 循环点：回头补满（无缝循环）
				try { _reader.SamplePosition = _loopStart; }
				catch { /* 流坏了就让它自然停 */ }

				if (read < want)
					read += _reader.ReadSamples(_temporaryBuffer, read, want - read);
			}

			SubmitFloatSamples(_temporaryBuffer, read);
		}

		public override void Reuse()
		{
			try { _reader.SamplePosition = _loopStart; } catch { /* 解码器已失效就算了 */ }
		}

		public override void Dispose()
		{
			try { ((SoundEffectInstance)_soundEffectInstance).Dispose(); } catch { }
			try { _reader.Dispose(); } catch { }
		}
	}

	/// <summary>wav（自解 RIFF / PCM16，EOF 自动回头循环）。</summary>
	internal sealed class WavAnalyzedTrack : AnalyzedAudioTrack
	{
		private const short FormatPcm = 1;
		private const short FormatExtensible = unchecked((short)0xFFFE);

		private readonly Stream _stream;
		private readonly long _dataStart;
		private readonly long _dataEnd;

		public WavAnalyzedTrack(Stream stream) : this(stream, ReadHeader(stream)) { }

		private WavAnalyzedTrack(Stream stream, (int rate, int channels, long dataStart, long dataEnd) header)
			: base(header.rate, header.channels)
		{
			_stream = stream;
			_dataStart = header.dataStart;
			_dataEnd = header.dataEnd;
			stream.Position = _dataStart;
		}

		/// <summary>解析 RIFF / fmt / data：返回采样率、声道数、数据区范围。</summary>
		private static (int, int, long, long) ReadHeader(Stream stream)
		{
			stream.Position = 0;
			using var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);

			if (new string(reader.ReadChars(4)) != "RIFF")
				throw new InvalidDataException("不是 RIFF 文件");

			reader.ReadInt32();   // 文件长度（不可靠，忽略）

			if (new string(reader.ReadChars(4)) != "WAVE")
				throw new InvalidDataException("不是 WAVE 文件");

			int rate = 44100;
			int bits = 16;
			int channels = 2;
			long dataStart = -1;
			long dataEnd = stream.Length;

			while (stream.Position + 8 <= stream.Length)
			{
				string id = new string(reader.ReadChars(4));
				int size = reader.ReadInt32();
				long next = stream.Position + size + (size & 1);

				if (id == "fmt ")
				{
					short format = reader.ReadInt16();
					channels = reader.ReadInt16();
					rate = reader.ReadInt32();
					reader.ReadInt32();   // byte rate
					reader.ReadInt16();   // block align
					bits = reader.ReadInt16();

					// WAVE_FORMAT_EXTENSIBLE 在游戏音乐里很常见（实质仍是 PCM16），一并接受
					if (format != FormatPcm && format != FormatExtensible)
						throw new NotSupportedException($"WAV 编码 {format} 不支持（只接受 PCM）");

					if (bits != 16)
						throw new NotSupportedException($"WAV 位深 {bits} 不支持（只接受 16-bit）");

					if (channels < 1 || channels > 8)
						throw new NotSupportedException($"WAV 声道数 {channels} 不支持");

					stream.Position = next;
				}
				else if (id == "data")
				{
					dataStart = stream.Position;
					dataEnd = Math.Min(stream.Length, dataStart + (long)size);
					break;
				}
				else
				{
					stream.Position = next;
				}
			}

			if (dataStart < 0)
				throw new InvalidDataException("WAV 缺少 data 区块");

			return (rate, channels, dataStart, dataEnd);
		}

		protected override void ReadAheadPutAChunkIntoTheBuffer()
		{
			int want = _bufferToSubmit.Length;
			int read = ReadClamped(want);

			if (read < want)
			{
				// EOF：回到数据区开头补满（无缝循环）
				_stream.Position = _dataStart;
				read += ReadClamped(want - read);
			}

			SubmitPcm16InPlace(read);
		}

		public override float TrackProgress
		{
			get
			{
				try
				{
					long total = _dataEnd - _dataStart;
					if (total <= 0)
						return 0f;

					float p = (_stream.Position - _dataStart) / (float)total;
					return MathHelper.Clamp(p - MathF.Floor(p), 0f, 1f);
				}
				catch
				{
					return 0f;
				}
			}
		}

		/// <summary>只读到 data 区块末尾，别把后面别的 chunk 当音频。</summary>
		private int ReadClamped(int count)
		{
			long remaining = _dataEnd - _stream.Position;
			if (remaining <= 0)
				return 0;

			return _stream.Read(_bufferToSubmit, 0, (int)Math.Min(count, remaining));
		}

		public override void Reuse()
		{
			try { _stream.Position = _dataStart; } catch { }
		}

		public override void Dispose()
		{
			try { ((SoundEffectInstance)_soundEffectInstance).Dispose(); } catch { }
			try { _stream.Dispose(); } catch { }
		}
	}

	/// <summary>mp3（MP3Sharp 解码；按 tML 的约定当 16-bit 立体声，EOF 自动回头循环）。</summary>
	internal sealed class Mp3AnalyzedTrack : AnalyzedAudioTrack
	{
		private readonly MP3Stream _mp3;

		public Mp3AnalyzedTrack(Stream stream) : this(Open(stream)) { }

		private Mp3AnalyzedTrack((MP3Stream mp3, int rate) probe) : base(probe.rate, 2)
		{
			_mp3 = probe.mp3;
		}

		public override float TrackProgress
		{
			get
			{
				try
				{
					long total = _mp3.Length;
					if (total <= 0)
						return 0f;

					float p = _mp3.Position / (float)total;
					return MathHelper.Clamp(p - MathF.Floor(p), 0f, 1f);
				}
				catch
				{
					return 0f;
				}
			}
		}

		private static (MP3Stream, int) Open(Stream stream)
		{
			stream.Position = 0;
			var mp3 = new MP3Stream(stream);
			return (mp3, mp3.Frequency);
		}

		protected override void ReadAheadPutAChunkIntoTheBuffer()
		{
			int want = _bufferToSubmit.Length;
			int read = _mp3.Read(_bufferToSubmit, 0, want);

			if (read < want)
			{
				// EOF：回头从头补满（无缝循环）
				try { _mp3.Position = 0; } catch { }

				read += _mp3.Read(_bufferToSubmit, read, want - read);
			}

			SubmitPcm16InPlace(read);
		}

		public override void Reuse()
		{
			try { _mp3.Position = 0; } catch { }
		}

		public override void Dispose()
		{
			try { ((SoundEffectInstance)_soundEffectInstance).Dispose(); } catch { }
			try { _mp3.Dispose(); } catch { }
		}
	}
}
