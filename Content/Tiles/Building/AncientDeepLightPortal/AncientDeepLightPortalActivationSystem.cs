#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalActivationSystem : ModSystem
{
    internal const int ActivationFrameCount = 26;
    internal const int ActivationFramesPerStrip = 13;

    internal const string ActivationTexturePathSingle =
        "Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalActivationAnimation";

    internal const string ActivationTexturePathStrip1To13 =
        "Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalActivationAnimation1-13";

    internal const string ActivationTexturePathStrip14To26 =
        "Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalActivationAnimation14-26";

    internal const int ActivationFlightTicks = 120;
    internal const int ActivationTicksPerFrame = 8;

    private struct AnimState
    {
        public int Tick;
    }

    private struct BusyState
    {
        public int RemainingTicks;
    }

    private static readonly Dictionary<Point, BusyState> _busy = new();
    private static readonly Dictionary<Point, AnimState> _animations = new();

    private static bool _metaResolved;
    private static int _frameCount = 1;
    private static int _frameRows = 1;
    private static int _frameColumns = 1;

    private enum TextureMode
    {
        None = 0,
        DualStrip = 1,
        SingleGrid = 2,
    }

    private static TextureMode _textureMode;

    private static bool _activationTexturesTried;
    private static Texture2D? _activationTextureSingle;
    private static Texture2D? _activationTextureStripA;
    private static Texture2D? _activationTextureStripB;
    private static bool _activationTextureLoadFailedLogged;

    public static bool IsAnimating(Point topLeft) => _busy.ContainsKey(topLeft) || _animations.ContainsKey(topLeft);

    public static void Reset(Point topLeft)
    {
        _busy.Remove(topLeft);
        _animations.Remove(topLeft);
    }

    public static bool TryBeginActivation(Point topLeft)
    {
        if (IsAnimating(topLeft))
            return false;

        _busy[topLeft] = new BusyState { RemainingTicks = ActivationFlightTicks + 30 };
        return true;
    }

    public static void StartAnimation(Point topLeft)
    {
        if (_animations.ContainsKey(topLeft))
            return;

        ResolveMeta();
        if (_textureMode == TextureMode.None)
        {
            _busy.Remove(topLeft);
            return;
        }
        _busy.Remove(topLeft);
        _animations[topLeft] = new AnimState { Tick = 0 };
    }

    public static bool TryGetAnimationFrame(Point topLeft, out Texture2D texture, out int frameOffsetX, out int frameOffsetY)
    {
        ResolveMeta();
        texture = null!;
        frameOffsetX = 0;
        frameOffsetY = 0;

        if (!_animations.TryGetValue(topLeft, out AnimState state))
            return false;

        int idx = state.Tick / ActivationTicksPerFrame;
        if (idx >= _frameCount)
            idx = _frameCount - 1;
        if (idx < 0)
            idx = 0;

        int frameW = AncientDeepLightPortalShared.Width * AncientDeepLightPortalShared.FrameStep;
        int frameH = AncientDeepLightPortalShared.Height * AncientDeepLightPortalShared.FrameStep;

        if (_textureMode == TextureMode.DualStrip)
        {
            if (!TryRequestActivationTextures())
                return false;

            Texture2D? a = _activationTextureStripA;
            Texture2D? b = _activationTextureStripB;
            if (a == null || b == null)
                return false;

            if (idx < ActivationFramesPerStrip)
            {
                texture = a;
                frameOffsetX = idx * frameW;
                frameOffsetY = 0;
                return true;
            }

            texture = b;
            frameOffsetX = (idx - ActivationFramesPerStrip) * frameW;
            frameOffsetY = 0;
            return true;
        }

        if (_textureMode != TextureMode.SingleGrid)
            return false;

        if (!TryRequestActivationTextures() || _activationTextureSingle == null)
            return false;

        texture = _activationTextureSingle;

        int rows = System.Math.Max(1, _frameRows);
        int cols = System.Math.Max(1, _frameColumns);

        // 兼容：旧的 2列×13行（先纵向再横向）与常规图集（先横向再纵向）。
        bool columnMajor = cols <= 2 && rows >= cols * 4;

        int row;
        int col;
        if (columnMajor)
        {
            row = idx % rows;
            col = idx / rows;
        }
        else
        {
            col = idx % cols;
            row = idx / cols;
        }

        if (row >= rows)
            row = rows - 1;
        if (col >= cols)
            col = cols - 1;

        frameOffsetX = col * frameW;
        frameOffsetY = row * frameH;
        return true;
    }

    public override void PostUpdateWorld()
    {
        if (_busy.Count > 0)
        {
            var busyKeys = new List<Point>(_busy.Keys);
            for (int i = 0; i < busyKeys.Count; i++)
            {
                Point key = busyKeys[i];
                if (!_busy.TryGetValue(key, out BusyState b))
                    continue;

                b.RemainingTicks--;
                if (b.RemainingTicks <= 0)
                    _busy.Remove(key);
                else
                    _busy[key] = b;
            }
        }

        if (_animations.Count == 0)
            return;

        ResolveMeta();
        int totalTicks = _frameCount * ActivationTicksPerFrame;
        if (totalTicks <= 0)
            totalTicks = ActivationTicksPerFrame;

        var keys = new List<Point>(_animations.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            Point key = keys[i];
            if (!_animations.TryGetValue(key, out AnimState state))
                continue;

            state.Tick++;
            if (state.Tick >= totalTicks)
            {
                _animations.Remove(key);

                if (!global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated &&
                    Main.netMode != NetmodeID.MultiplayerClient)
                {
                    global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated = true;
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.WorldData);
                }
            }
            else
            {
                _animations[key] = state;
            }
        }
    }

    public override void OnWorldUnload()
    {
        _busy.Clear();
        _animations.Clear();
    }

    public override void Unload()
    {
        _busy.Clear();
        _animations.Clear();
        _metaResolved = false;
        _frameCount = 1;
        _frameRows = 1;
        _frameColumns = 1;
        _textureMode = TextureMode.None;
        _activationTexturesTried = false;
        _activationTextureSingle = null;
        _activationTextureStripA = null;
        _activationTextureStripB = null;
        _activationTextureLoadFailedLogged = false;
    }

    private static void ResolveMeta()
    {
        if (_metaResolved)
            return;
        _metaResolved = true;

        int frameW = AncientDeepLightPortalShared.Width * AncientDeepLightPortalShared.FrameStep;
        int frameH = AncientDeepLightPortalShared.Height * AncientDeepLightPortalShared.FrameStep;

        if (frameW <= 0 || frameH <= 0 || Main.dedServ)
        {
            _frameCount = 1;
            _frameRows = 1;
            _frameColumns = 1;
            _textureMode = TextureMode.None;
            return;
        }

        if (!TryRequestActivationTextures())
        {
            _frameCount = 1;
            _frameRows = 1;
            _frameColumns = 1;
            _textureMode = TextureMode.None;
            return;
        }

        if (_activationTextureStripA != null && _activationTextureStripB != null)
        {
            _textureMode = TextureMode.DualStrip;
            _frameRows = 1;
            _frameColumns = ActivationFramesPerStrip;
            _frameCount = ActivationFrameCount;
            return;
        }

        Texture2D? tex = _activationTextureSingle;
        if (tex == null)
        {
            _frameCount = 1;
            _frameRows = 1;
            _frameColumns = 1;
            _textureMode = TextureMode.None;
            return;
        }

        _textureMode = TextureMode.SingleGrid;

        int rows = (tex.Height >= frameH && tex.Height % frameH == 0) ? tex.Height / frameH : 1;
        int cols = (tex.Width >= frameW && tex.Width % frameW == 0) ? tex.Width / frameW : 1;

        rows = Math.Max(1, rows);
        cols = Math.Max(1, cols);

        _frameRows = rows;
        _frameColumns = cols;

        int totalFrames = Math.Max(1, rows * cols);
        _frameCount = Math.Min(ActivationFrameCount, totalFrames);
    }

    private static bool TryRequestActivationTextures()
    {
        if (Main.dedServ)
            return false;

        if (_activationTexturesTried)
            return _activationTextureStripA != null || _activationTextureSingle != null;

        _activationTexturesTried = true;

        var mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();
        int frameW = AncientDeepLightPortalShared.Width * AncientDeepLightPortalShared.FrameStep;
        int frameH = AncientDeepLightPortalShared.Height * AncientDeepLightPortalShared.FrameStep;

        // 优先：两张横向条带（1-13 / 14-26）。
        try
        {
            _activationTextureStripA = mod.Assets.Request<Texture2D>(ActivationTexturePathStrip1To13, AssetRequestMode.ImmediateLoad).Value;
            _activationTextureStripB = mod.Assets.Request<Texture2D>(ActivationTexturePathStrip14To26, AssetRequestMode.ImmediateLoad).Value;

            if (_activationTextureStripA != null && _activationTextureStripB != null)
            {
                bool validA = IsValidStrip(_activationTextureStripA, ActivationFramesPerStrip, frameW, frameH);
                bool validB = IsValidStrip(_activationTextureStripB, ActivationFramesPerStrip, frameW, frameH);
                if (validA && validB)
                    return true;

                _activationTextureStripA = null;
                _activationTextureStripB = null;
                LogOnce(mod, $"[AncientDeepLightPortal] Dual-strip textures loaded but size is invalid. Expected each strip to be {frameW * ActivationFramesPerStrip}x{frameH} (or a clean multiple of frame size).");
            }
        }
        catch (Exception ex)
        {
            _activationTextureStripA = null;
            _activationTextureStripB = null;
            LogOnce(mod, $"[AncientDeepLightPortal] Failed to load dual-strip activation textures: '{ActivationTexturePathStrip1To13}' + '{ActivationTexturePathStrip14To26}'. {ex.GetType().Name}: {ex.Message}");
        }

        // 兜底：单张图集（历史方案：2×13、4×7 等）。
        try
        {
            _activationTextureSingle = mod.Assets.Request<Texture2D>(ActivationTexturePathSingle, AssetRequestMode.ImmediateLoad).Value;
            return _activationTextureSingle != null;
        }
        catch (Exception ex)
        {
            _activationTextureSingle = null;
            LogOnce(mod, $"[AncientDeepLightPortal] Failed to load single-sheet activation texture: '{ActivationTexturePathSingle}'. {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    private static bool IsValidStrip(Texture2D texture, int expectedFrames, int frameW, int frameH)
    {
        if (texture == null || expectedFrames <= 0 || frameW <= 0 || frameH <= 0)
            return false;

        if (texture.Height < frameH || texture.Width < frameW)
            return false;

        if (texture.Height % frameH != 0 || texture.Width % frameW != 0)
            return false;

        int frames = texture.Width / frameW;
        return frames >= expectedFrames;
    }

    private static void LogOnce(Mod mod, string message)
    {
        if (_activationTextureLoadFailedLogged)
            return;
        _activationTextureLoadFailedLogged = true;
        try
        {
            mod.Logger.Error(message);
        }
        catch
        {
            // ignore
        }
    }
}
