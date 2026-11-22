using System;
using System.Collections.Generic;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.Features.BossIntroductions;

public sealed class BossIntroSystem : ModSystem
{
    private sealed class Entrance
    {
        internal NPC Npc;
        internal BossIntroGlobalNPC Source;
        internal BossIntroProfile Profile;
        internal uint Token;
        internal string PreviewName;
        internal int PreviewAge;
        internal float? PreviewTime;
        internal float Time => PreviewName != null ? PreviewTime ?? PreviewAge / 60f
            : Source.Clock.ElapsedTicks * Profile.PlaybackRate / 60f;
        internal bool Valid => PreviewName != null || (Npc.active && ReferenceEquals(Main.npc[Npc.whoAmI], Npc)
            && Source.Clock.Token == Token && Npc.life > 0);
        internal string Name => PreviewName ?? (Profile.DisplayNameKey != null
            ? Language.GetTextValue(Profile.DisplayNameKey) : Npc.TypeName);
    }

    private static BossIntroSystem _instance;
    private static uint _nextToken;
    private readonly HashSet<uint> _seen = new();
    private readonly Queue<Entrance> _queue = new();
    private Entrance _active;
    private BossIntroRenderer _renderer;
    private Asset<Effect> _shader;
    private Asset<Texture2D> _flowNoise;
    private RenderTarget2D _nameMask;
    private DynamicSpriteFont _nameFont;
    private string _cachedName;
    private Vector2 _cachedSize;
    private float _cachedUiScale;
    private Vector4 _titleBox;
    private float _plateWidth, _titleShift;
    private bool _reportedFailure;

#if !LUXCINDER_PRODUCTION
    internal static bool CaptureReady => _instance?._active != null && _instance._renderer?.Surface != null;
    internal static string CaptureState => _instance?._active is Entrance active
        ? $"{active.Name}|{active.Time:0.000}|prepared={_instance._renderer?.Surface != null}" : "inactive";
#endif

    internal static uint NextToken()
    {
        if (++_nextToken == 0) ++_nextToken;
        return _nextToken;
    }

    public override void Load()
    {
        _instance = this;
        if (Main.dedServ) return;
        _renderer = new BossIntroRenderer();
        Main.OnPreDraw += Prepare;
    }

    public override void PostSetupContent()
    {
        BossIntroRegistry.RegisterLoadedBosses(Mod);
        Mod.Logger.Info($"[BossIntro] Registered {BossIntroRegistry.Count} loaded boss entrance profiles.");
    }

    internal static void Observe(NPC npc, BossIntroGlobalNPC source, BossIntroProfile profile)
    {
        BossIntroSystem system = _instance;
        if (system == null || source.Clock.Token == 0 || system._seen.Contains(source.Clock.Token)) return;
        if (!LuxcinderClientConfig.Instance.BossIntroEnabled)
        { system._seen.Add(source.Clock.Token); return; }
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead || (npc.target != player.whoAmI && Vector2.DistanceSquared(npc.Center, player.Center) > 4500f * 4500f))
            return;
        system._seen.Add(source.Clock.Token);
        var entrance = new Entrance { Npc = npc, Source = source, Profile = profile, Token = source.Clock.Token };
        if (system._active == null) system.Activate(entrance);
        else if (system._queue.Count < 3) system._queue.Enqueue(entrance);
    }

    /// <summary>Local, non-combat preview. A fixed time allows material inspection without changing encounter state.</summary>
    public static void Preview(string name, float? time = null)
    {
        if (Main.dedServ || Main.gameMenu || string.IsNullOrWhiteSpace(name) || _instance == null) return;
        if (time.HasValue && (!float.IsFinite(time.Value) || time < 0 || time >= BossIntroTimeline.Duration))
            throw new ArgumentOutOfRangeException(nameof(time));
        _instance._queue.Clear();
        _instance.Activate(new Entrance { PreviewName = name.Trim(), PreviewTime = time });
    }

    private void Activate(Entrance entrance) { _active = entrance; _cachedName = null; }

    public static void StopPreview()
    {
        if (_instance?._active?.PreviewName != null) _instance._active = null;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ) return;
        if (Main.gameMenu || !LuxcinderClientConfig.Instance.BossIntroEnabled)
        { _active = null; _queue.Clear(); return; }
        if (_active?.PreviewName != null && !Main.gamePaused) _active.PreviewAge++;
        if (_active != null && (!_active.Valid || _active.Time >= BossIntroTimeline.Duration)) _active = null;
        while (_active == null && _queue.TryDequeue(out Entrance next))
            if (next.Valid && next.Time < BossIntroTimeline.Duration) Activate(next);
    }

    private void Prepare(GameTime gameTime)
    {
        _renderer?.Invalidate();
        if (_active == null || !_active.Valid || Main.gameMenu || Main.instance?.GraphicsDevice == null) return;
        GraphicsDevice device = Main.instance.GraphicsDevice;
        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents) return;
        try
        {
            _shader ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/BossIntroVeil", AssetRequestMode.ImmediateLoad);
            _flowNoise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalVolumeNoise", AssetRequestMode.ImmediateLoad);
            Vector2 size = new(Main.screenWidth, Main.screenHeight);
            CacheName(device, size, _active.Name);
            var config = ModContent.GetInstance<LuxcinderVfxConfig>();
            _renderer.Prepare(device, _shader.Value, new BossIntroFrame(size, _titleBox, _plateWidth, _titleShift,
                _active.Time, (_active.Token % 4096) * .137f, config.ReducedFlashes, config.Quality == VfxQuality.Low,
                ScreenSafeBox(Main.LocalPlayer.Hitbox, size, 64),
                _active.Npc != null ? ScreenSafeBox(_active.Npc.Hitbox, size, 48) : default), _flowNoise.Value);
        }
        catch (Exception error) { ReportFailure(error); }
    }

    private static Vector4 ScreenSafeBox(Rectangle hitbox, Vector2 size, int margin)
    {
        hitbox.Inflate(margin, margin);
        Vector2 a = Vector2.Transform(hitbox.TopLeft() - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 b = Vector2.Transform(hitbox.BottomRight() - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        if (b.X < 0 || b.Y < 0 || a.X > size.X || a.Y > size.Y) return default;
        Vector2 min = Vector2.Max(Vector2.Zero, a), max = Vector2.Min(size, b);
        return new Vector4(min.X / size.X, min.Y / size.Y, Math.Max(0, max.X - min.X) / size.X,
            Math.Max(0, max.Y - min.Y) / size.Y);
    }

    private void CacheName(GraphicsDevice device, Vector2 size, string name)
    {
        DynamicSpriteFont font = DialogueFontSystem.GetFont(DialogueFontPreset.OrangeFont);
        if (_nameMask?.IsDisposed == false && _nameMask.GraphicsDevice == device && name == _cachedName
            && _cachedSize == size && _nameFont == font && _cachedUiScale == Main.UIScale) return;
        Rectangle ink = TooltipNameFX.GetInkBounds(font, name);
        if (ink.Width <= 0 || ink.Height <= 0) ink = new Rectangle(0, 0, 1, Math.Max(1, font.LineSpacing));
        float desiredHeight = Math.Min(Math.Clamp(size.Y * .074f, 36, 84) * Math.Clamp(Main.UIScale, .85f, 1.25f), size.Y * .10f);
        float textScale = Math.Min(desiredHeight / ink.Height, size.X * .48f / ink.Width);
        float left = size.X * .042f;
        int lastBuff = -1;
        for (int i = 0; i < Main.LocalPlayer.buffType.Length; i++)
            if (Main.LocalPlayer.buffType[i] > 0) lastBuff = i;
        // Vanilla buff rows start at 76 UI pixels, with 11 slots and 50-pixel row spacing.
        int buffRows = lastBuff < 0 ? 0 : lastBuff / 11 + 1;
        float uiBottom = buffRows == 0 ? 80f : 76f + buffRows * 50f + 8f;
        float top = Math.Clamp(uiBottom * Main.UIScale, size.Y * .065f, size.Y * .36f);
        _titleBox = new Vector4(left / size.X, top / size.Y, ink.Width * textScale / size.X, ink.Height * textScale / size.Y);
        _plateWidth = Math.Clamp(_titleBox.Z + .13f, .34f, .67f);
        _titleShift = top / size.Y - .035f;
        float resolution = Math.Min(1, Math.Min(4096f / size.X, 4096f / size.Y));
        int width = Math.Max(1, (int)MathF.Ceiling(size.X * resolution)), height = Math.Max(1, (int)MathF.Ceiling(size.Y * resolution));
        using var state = new VfxDeviceState(device, true);
        if (_nameMask == null || _nameMask.IsDisposed || _nameMask.GraphicsDevice != device || _nameMask.Width != width || _nameMask.Height != height)
        {
            device.Textures[0] = null; device.Textures[1] = null;
            _nameMask?.Dispose();
            _nameMask = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        device.SetRenderTarget(_nameMask); device.Clear(Color.Transparent);
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, DialogueFontSystem.TextSampler,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            batch.DrawString(font, name, (new Vector2(left, top) - new Vector2(ink.X, ink.Y) * textScale) * resolution,
                Color.White, 0, Vector2.Zero, textScale * resolution, SpriteEffects.None, 0);
        }
        finally { batch.End(); }
        _cachedName = name; _cachedSize = size; _nameFont = font; _cachedUiScale = Main.UIScale;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int anchor = layers.Count;
        for (int i = 0; i < layers.Count; i++)
            if (layers[i].Name is "Vanilla: Hotbar" or "Vanilla: Inventory" or "Vanilla: Resource Bars"
                or "Vanilla: Map / Minimap" or "Vanilla: Mouse Text") { anchor = i; break; }
        layers.Insert(anchor, new LegacyGameInterfaceLayer("Luxcinder: Boss Introduction", Draw, InterfaceScaleType.UI));
    }

    private bool Draw()
    {
        if (_active == null || Main.gameMenu || !LuxcinderClientConfig.Instance.BossIntroEnabled) return true;
        SpriteBatch batch = Main.spriteBatch;
        batch.End();
        try { _renderer.Draw(Main.instance.GraphicsDevice, batch, _nameMask); }
        catch (Exception error) { ReportFailure(error); }
        finally
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
        }
        return true;
    }

    private void ReportFailure(Exception error)
    {
        if (!_reportedFailure) Mod.Logger.Error("[BossIntro] Could not render the entrance overlay.", error);
        _reportedFailure = true;
    }

    public override void ClearWorld() => Reset();
    public override void OnWorldUnload() => Reset();
    private void Reset()
    {
        _active = null; _queue.Clear(); _seen.Clear(); _nextToken = 0; _reportedFailure = false;
        _cachedName = null; _nameFont = null;
        RenderTarget2D name = _nameMask; _nameMask = null;
        BossIntroRenderer renderer = _renderer;
        if (!Main.dedServ) _renderer = new BossIntroRenderer();
        Main.QueueMainThreadAction(() => { name?.Dispose(); renderer?.Dispose(); });
    }

    public override void Unload()
    {
        if (!Main.dedServ) Main.OnPreDraw -= Prepare;
        Reset(); _renderer = null; _shader = null; _flowNoise = null; _instance = null;
        BossIntroRegistry.Clear();
    }
}
