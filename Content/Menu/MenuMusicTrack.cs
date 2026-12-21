using System;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using NVorbis;
using Terraria;
using Terraria.Audio;

namespace Luxcinder.Content.Menu;

internal sealed class MenuMusicTrack : ASoundEffectBasedAudioTrack, IAudioTrack
{
    private readonly VorbisReader _reader;
    private bool _reachedEnd;
    private bool _menuPaused;

    public MenuMusicTrack(Stream stream)
    {
        _reader = new VorbisReader(stream, closeOnDispose: true);
        CreateSoundEffect(_reader.SampleRate, (AudioChannels)_reader.Channels);
    }

    // Decoding runs ahead of playback. Wait for the final queued samples to play.
    public bool HasFinished => IsPlaying && _reachedEnd && _soundEffectInstance.PendingBufferCount == 0;

    // Keep the audio system from restarting the selected track or resuming it on focus gain.
    private bool IsMenuPaused => Main.gameMenu && _menuPaused;
    bool IAudioTrack.IsPlaying => IsMenuPaused || IsPlaying;

    void IAudioTrack.Resume()
    {
        if (!IsMenuPaused)
            Resume();
    }

    internal void SetMenuPaused(bool paused)
    {
        _menuPaused = paused;
        if (paused && IsPlaying)
            Pause();
        else if (!paused && IsPaused)
            Resume();
    }

    public override void Reuse()
    {
        _reader.SeekTo(0, SeekOrigin.Begin);
        _reachedEnd = false;
    }

    protected override void PrepareToPlay()
    {
        PrepareBuffer();
    }

    protected override void ReadAheadPutAChunkIntoTheBuffer()
    {
        bool loop = !Main.gameMenu;
        if (_reachedEnd)
        {
            if (!loop)
                return;

            Reuse();
        }

        int count = _reader.ReadSamples(_temporaryBuffer, 0, _temporaryBuffer.Length);
        _reachedEnd = count < _temporaryBuffer.Length;
        if (_reachedEnd && loop)
        {
            Reuse();
            count += _reader.ReadSamples(_temporaryBuffer, count, _temporaryBuffer.Length - count);
        }

        if (count == 0)
            return;

        for (int i = 0; i < count; i++)
        {
            short sample = (short)(Math.Clamp(_temporaryBuffer[i], -1f, 1f) * short.MaxValue);
            _bufferToSubmit[i * 2] = (byte)sample;
            _bufferToSubmit[i * 2 + 1] = (byte)(sample >> 8);
        }

        _soundEffectInstance.SubmitBuffer(_bufferToSubmit, 0, count * sizeof(short));
    }

    public override void Dispose()
    {
        _soundEffectInstance.Dispose();
        _reader.Dispose();
    }
}
