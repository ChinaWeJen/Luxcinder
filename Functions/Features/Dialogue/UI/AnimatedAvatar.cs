using System;
using System.Collections.Generic;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Dialogue.UI;

/// <summary>
/// 动画头像基类
/// </summary>
public class AnimatedAvatar : LuxUIContainer
{
    protected Asset<Texture2D>[] _frames;
    protected int _currentFrame;
    protected int _frameCounter;
    protected int _frameDelay = 6; // 每帧持续的游戏帧数
    protected string _currentAvatarId;
    protected bool _isAnimated;
    private Vector2 _avatarScale2D = Vector2.One;

    /// <summary>
    /// 头像原点偏移（用于精确定位）
    /// </summary>
    public Vector2 AvatarOffset { get; set; } = Vector2.Zero;

    /// <summary>
    /// 头像缩放
    /// </summary>
    public float AvatarScale
    {
        get => _avatarScale2D.X;
        set
        {
            float v = MathF.Max(0.001f, value);
            _avatarScale2D = new Vector2(v, v);
        }
    }

    /// <summary>
    /// 头像缩放（允许非等比缩放）
    /// </summary>
    public Vector2 AvatarScale2D
    {
        get => _avatarScale2D;
        set => _avatarScale2D = new Vector2(MathF.Max(0.001f, value.X), MathF.Max(0.001f, value.Y));
    }

    /// <summary>
    /// 绘制颜色（支持透明度）
    /// </summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// 当前帧索引
    /// </summary>
    public int CurrentFrame
    {
        get => _currentFrame;
        set
        {
            if (_frames != null && value >= 0 && value < _frames.Length)
                _currentFrame = value;
        }
    }

    /// <summary>
    /// 总帧数
    /// </summary>
    public int FrameCount => _frames?.Length ?? 0;

    /// <summary>
    /// 帧延迟（游戏帧）
    /// </summary>
    public int FrameDelay
    {
        get => _frameDelay;
        set => _frameDelay = Math.Max(1, value);
    }

    /// <summary>
    /// 是否暂停动画
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>
    /// 设置头像（按 ID 加载）
    /// </summary>
    public virtual void SetAvatar(string avatarId)
    {
        if (avatarId == _currentAvatarId)
            return;

        _currentAvatarId = avatarId;
        _currentFrame = 0;
        _frameCounter = 0;

        if (string.IsNullOrEmpty(avatarId))
        {
            _frames = null;
            _isAnimated = false;
            return;
        }

        LoadAvatarFrames(avatarId);
    }

    /// <summary>
    /// 加载头像帧
    /// </summary>
    protected virtual void LoadAvatarFrames(string avatarId)
    {
        // avatarId 已经是完整的资源路径（如 Luxcinder/Content/NPCs/TownNPCs/Siay/Assets/UI/SiayPortrait_Still）
        string basePath = avatarId;

        // 尝试加载单帧
        if (ModContent.HasAsset(basePath))
        {
            _frames = new[] { ModContent.Request<Texture2D>(basePath, AssetRequestMode.ImmediateLoad) };
            _isAnimated = false;
            return;
        }

        // 尝试加载动画帧
        var frameList = new List<Asset<Texture2D>>();
        for (int i = 0; i < 64; i++) // 最多 64 帧
        {
            string framePath = $"{basePath}_{i}";
            if (ModContent.HasAsset(framePath))
            {
                frameList.Add(ModContent.Request<Texture2D>(framePath, AssetRequestMode.ImmediateLoad));
            }
            else if (i > 0)
            {
                break; // 帧序列结束
            }
        }

        if (frameList.Count > 0)
        {
            _frames = frameList.ToArray();
            _isAnimated = frameList.Count > 1;
        }
        else
        {
            _frames = null;
            _isAnimated = false;
        }
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (!IsPaused && _isAnimated && _frames != null && _frames.Length > 1)
        {
            UpdateAnimation();
        }
    }

    /// <summary>
    /// 更新动画帧（子类可重写实现特殊动画逻辑）
    /// </summary>
    protected virtual void UpdateAnimation()
    {
        _frameCounter++;
        if (_frameCounter >= _frameDelay)
        {
            _frameCounter = 0;
            _currentFrame = (_currentFrame + 1) % _frames.Length;
        }
    }

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (_frames == null || _frames.Length == 0 || _currentFrame >= _frames.Length)
            return;

        var texture = _frames[_currentFrame];
        if (texture == null || !texture.IsLoaded)
            return;

        var dims = GetDimensions();
        Vector2 position = new Vector2(dims.X, dims.Y) + AvatarOffset;

        spriteBatch.Draw(
            texture.Value,
            position,
            null,
            Color,
            0f,
            Vector2.Zero,
            AvatarScale2D,
            SpriteEffects.None,
            0f
        );
    }
}

/// <summary>
/// 带眨眼等随机动画的头像
/// </summary>
public class BlinkingAvatar : AnimatedAvatar
{
    private int _blinkTimer;
    private int _blinkInterval = 180; // 约 3 秒
    private int _blinkIntervalVariance = 120; // 随机 ±2 秒
    private int _blinkDuration = 6; // 眨眼持续帧数
    private bool _isBlinking;
    private int _blinkFrame; // 眨眼帧索引（通常是最后一帧或指定帧）

    /// <summary>
    /// 眨眼帧索引（-1 表示最后一帧）
    /// </summary>
    public int BlinkFrameIndex
    {
        get => _blinkFrame;
        set => _blinkFrame = value;
    }

    /// <summary>
    /// 眨眼间隔（游戏帧）
    /// </summary>
    public int BlinkInterval
    {
        get => _blinkInterval;
        set => _blinkInterval = Math.Max(30, value);
    }

    /// <summary>
    /// 眨眼间隔随机范围
    /// </summary>
    public int BlinkIntervalVariance
    {
        get => _blinkIntervalVariance;
        set => _blinkIntervalVariance = Math.Max(0, value);
    }

    protected override void UpdateAnimation()
    {
        if (_frames == null || _frames.Length < 2)
            return;

        if (_isBlinking)
        {
            _blinkTimer--;
            if (_blinkTimer <= 0)
            {
                _isBlinking = false;
                _currentFrame = 0;
                ResetBlinkTimer();
            }
            else
            {
                int blinkIdx = _blinkFrame >= 0 ? _blinkFrame : _frames.Length - 1;
                _currentFrame = Math.Min(blinkIdx, _frames.Length - 1);
            }
        }
        else
        {
            _blinkTimer--;
            if (_blinkTimer <= 0)
            {
                _isBlinking = true;
                _blinkTimer = _blinkDuration;
            }
        }
    }

    private void ResetBlinkTimer()
    {
        _blinkTimer = _blinkInterval + Main.rand.Next(-_blinkIntervalVariance, _blinkIntervalVariance + 1);
    }

    public override void SetAvatar(string avatarId)
    {
        base.SetAvatar(avatarId);
        _isBlinking = false;
        ResetBlinkTimer();
    }
}

/// <summary>
/// 完全自定义绘制的头像（子类实现 DrawAvatar）
/// </summary>
public abstract class CustomDrawAvatar : AnimatedAvatar
{
    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        var dims = GetDimensions();
        DrawAvatar(spriteBatch, new Vector2(dims.X, dims.Y) + AvatarOffset);
    }

    /// <summary>
    /// 自定义绘制头像
    /// </summary>
    protected abstract void DrawAvatar(SpriteBatchX spriteBatch, Vector2 position);
}

