using Luxcinder.Common.Graphics.Vfx;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed partial class OlympusDarkSeaRain : ModSystem
{
    private static float SeaSurface => OlympusDarkSeaWaterDepth.SurfaceWorldY;
    private const float SurfaceReach = 106f;
    private const float SpawnMargin = 96f;
    private const string FogFilterKey = "Luxcinder:OlympusSeaFog";
    private static readonly Color LightningTint = new(203, 223, 248);
    private static readonly Color SprayTint = new(171, 210, 222);

    private readonly RainLayer[] _layers =
    [
        new(1100, 1770f, 8f, 14f, 1.45f, .25f, new Color(116, 146, 163), 0f, 24f, .19f),
        new(820, 2420f, 13f, 23f, 1.85f, .46f, new Color(151, 175, 188), 8f, 65f, .41f),
        new(385, 5700f, 20f, 38f, 2.5f, .64f, new Color(181, 203, 214), 40f, SurfaceReach, .74f),
    ];
    private readonly Impact[] _impacts = new Impact[520];
    private readonly OlympusSurfaceFoam _surfaceFoam = new();
    private OlympusNightSeaFog _seaFog;
    private Filter _fogFilter;
    private Texture2D _atlas;
    private Random _random = new(0x3A91);
    private ulong _lastTick;
    private int _nextImpact;
    private float _seconds;
    private float _wind;
    private float _drift;
    private float _lightningX;
    private bool _lightningActive;
    private bool _seeded;
    private bool _layeredRain;
    private float _vanillaRainGain = 1f;

    public override void Load()
    {
        _seaFog = new OlympusNightSeaFog(
            Mod.Assets.Request<Effect>("Assets/Shaders/OlympusNightSeaFog", AssetRequestMode.ImmediateLoad),
            Mod.Assets.Request<Texture2D>("Assets/Textures/Procedural/PortalVolumeNoise"));
        // The sea reflection filter reconstructs wave faces at High priority.
        _fogFilter = new Filter(_seaFog.CreateScreenShader(), EffectPriority.VeryHigh);
        Filters.Scene[FogFilterKey] = _fogFilter;
        On_Main.DrawRain += DrawVanillaRain;
        IL_Main.DrawRain += TaperVanillaRain;
        On_Main.DrawSunAndMoon += DrawCelestialBodies;
        On_Main.DrawDust += DrawWeather;
    }

    public override void Unload()
    {
        On_Main.DrawRain -= DrawVanillaRain;
        IL_Main.DrawRain -= TaperVanillaRain;
        On_Main.DrawSunAndMoon -= DrawCelestialBodies;
        On_Main.DrawDust -= DrawWeather;
        if (_atlas is { } atlas)
            Main.QueueMainThreadAction(atlas.Dispose);
        _atlas = null;
        DeactivateFog();
        _fogFilter = null;
        _seaFog?.Dispose();
        _seaFog = null;
    }

    private void DrawVanillaRain(On_Main.orig_DrawRain orig, Main game)
    {
        _vanillaRainGain = Main.gameMenu ? 1f : OlympusDarkSeaWeather.VanillaRainGain(Main.LocalPlayer.Center.X);
        if (_vanillaRainGain > 0f) orig(game);
    }

    private void TaperVanillaRain(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (cursor.TryGotoNext(MoveType.After, instruction => instruction.MatchCall<Color>("op_Multiply")))
            cursor.EmitDelegate<Func<Color, Color>>(color => color * _vanillaRainGain);
        else
            Mod.Logger.Warn("Could not taper Terraria rain on the Olympus sea approach.");
    }

    private static void DrawCelestialBodies(On_Main.orig_DrawSunAndMoon orig, Main game, Main.SceneArea sceneArea,
        Color moon, Color sun, float mushroomInfluence)
    {
        float cover = !Main.gameMenu && !Main.mapFullscreen && OlympusDarkSea.Local
            ? OlympusDarkSeaWeather.StormAt(Main.LocalPlayer.Center.X)
            : 0f;
        moon *= 1f - cover * .86f;
        if (!Main.dayTime && !Main.gameMenu && !Main.mapFullscreen)
            GetInstance<OlympusSeaReflectionSystem>().ObserveMoon(sceneArea, moon);
        orig(game, sceneArea, moon, sun * (1f - cover * .96f), mushroomInfluence);
    }

    public override void OnWorldUnload()
    {
        DeactivateFog();
        _seaFog?.Reset();
        ResetParticles();
        _surfaceFoam.Clear();
        _seconds = _wind = _drift = 0f;
        _random = new Random(0x3A91);
    }

    public override void PostUpdateEverything()
    {
        bool crossing = OlympusDarkSea.Local;
        if (crossing)
            _surfaceFoam.Update();

        bool visible = crossing && !Main.gameMenu && !Main.mapFullscreen && Main.LocalPlayer.active &&
            Lighting.NotRetro && OlympusNightSeaFog.InView(Main.GameViewMatrix.ZoomMatrix, Main.screenPosition, Main.screenHeight);
        if (!visible)
            DeactivateFog();
        else if (_fogFilter?.IsActive() == false)
            Filters.Scene.Activate(FogFilterKey);
    }

    private void DeactivateFog()
    {
        if (_fogFilter?.IsActive() == true)
            Filters.Scene.Deactivate(FogFilterKey);
    }

    internal void DrawSeaBeforePlayers(SpriteBatch batch)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        float waterBlend = OlympusDarkSea.WaterBlend(Main.LocalPlayer.Center.X);
        if (viewport.Width <= 0 || viewport.Height <= 0 || waterBlend <= 0f) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 camera = Main.screenPosition;
        var (topLeft, bottomRight) = WorldBounds(viewport, view, camera);
        float night = OlympusDarkSea.NightAmount();
        float flash = Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent().Flash * VfxSystem.Settings.FlashGain;
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try
        {
            _surfaceFoam.Draw(batch, _atlas, camera, topLeft, bottomRight, night, flash);
        }
        finally { batch.End(); }

        _seaFog.Draw(batch, TextureAssets.MagicPixel.Value, new Rectangle(0, 0, viewport.Width, viewport.Height),
            camera, view, Main.GameUpdateCount / 60f, 0f, night, flash, behindPlayers: true);
    }

    internal static (Vector2 TopLeft, Vector2 BottomRight) WorldBounds(Viewport viewport, Matrix view, Vector2 camera)
    {
        Matrix inverse = Matrix.Invert(view);
        Vector2 a = camera + Vector2.Transform(Vector2.Zero, inverse);
        Vector2 b = camera + Vector2.Transform(new Vector2(viewport.Width, viewport.Height), inverse);
        return (Vector2.Min(a, b), Vector2.Max(a, b));
    }

    internal void DrawOffshoreRain(SpriteBatch batch)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0 || !Main.LocalPlayer.active) return;

        Vector2 camera = Main.screenPosition;
        var (topLeft, bottomRight) = WorldBounds(viewport, Main.GameViewMatrix.TransformationMatrix, camera);
        if (topLeft.Y >= SeaSurface) return;

        var weather = Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent();
        if (!PrepareRain(topLeft, bottomRight, weather, true, out var rain)) return;

        float night = OlympusDarkSea.NightAmount();
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);
        DrawRainSheet(batch, camera, topLeft.X, bottomRight.X, night, rain.Downpour, offshore: true);
        DrawImpacts(batch, camera, night, rain.Flash, rain.Phases, offshore: true);
        DrawDrops(batch, camera, night, rain.Flash, rain.Downpour, offshore: true);
    }

    private void DrawWeather(On_Main.orig_DrawDust orig, Main game)
    {
        orig(game);
        if (Main.gameMenu || Main.mapFullscreen || !OlympusDarkSea.Local || !Main.LocalPlayer.active)
            return;

        // DrawDust has ended its batch. The world still owns the target, ahead of scene composition and UI.
        SpriteBatch batch = Main.spriteBatch;
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        Vector2 camera = Main.screenPosition;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        var (topLeft, bottomRight) = WorldBounds(viewport, view, camera);
        if (topLeft.Y >= SeaSurface + SurfaceReach)
        {
            if (_seeded) ResetParticles();
            return;
        }

        float observerX = Main.LocalPlayer.Center.X / 16f;
        float night = OlympusDarkSea.NightAmount();
        bool drawFog = Main.drawToScreen || _fogFilter?.IsActive() != true;
        float fog = drawFog ? OlympusNightSeaFog.AtPlayer(observerX) : 0f;
        Rectangle screen = new(0, 0, viewport.Width, viewport.Height);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float time = Main.GameUpdateCount / 60f;

        var crossingIncident = OlympusDarkSeaIncidents.Current;
        bool incident = crossingIncident.Kind != OlympusDarkSeaIncidents.Incident.None;
        bool layered = GetInstance<OlympusSeaReflectionSystem>().DrawsLayeredCrossing;
        var weather = Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent();
        if (!PrepareRain(topLeft, bottomRight, weather, layered, out var rain))
        {
            if (weather.Breaker >= 0f)
            {
                _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, null, view);
                try { DrawBreaker(batch, camera, weather); }
                finally { batch.End(); }
            }
            OlympusVoyageBoat.DrawWaveImpacts(batch);
            if (drawFog)
                _seaFog.Draw(batch, pixel, screen, camera, view, time, fog, night, 0f);
            if (incident) DrawIncident(batch, camera, view, topLeft, bottomRight, layered);
            return;
        }

        float flash = rain.Flash;
        if (flash > .065f && !_lightningActive)
            _lightningX = observerX * 16f + MathF.CopySign(260f, rain.Wind);
        _lightningActive = flash > .065f;
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try
        {
            if (!layered && topLeft.Y < SeaSurface)
                DrawRainSheet(batch, camera, topLeft.X, bottomRight.X, night, rain.Downpour, offshore: false);
            if (_lightningActive)
                DrawLightning(batch, camera, flash);
            DrawImpacts(batch, camera, night, flash, rain.Phases, offshore: false);
            if (weather.Breaker >= 0f)
                DrawBreaker(batch, camera, weather);
        }
        finally { batch.End(); }

        OlympusVoyageBoat.DrawWaveImpacts(batch);
        if (drawFog)
            _seaFog.Draw(batch, pixel, screen, camera, view, time, fog, night, flash);
        if (incident) DrawIncident(batch, camera, view, topLeft, bottomRight, layered);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try { DrawDrops(batch, camera, night, flash, rain.Downpour, offshore: false); }
        finally { batch.End(); }
    }

    private void DrawIncident(SpriteBatch batch, Vector2 camera, Matrix view, Vector2 topLeft, Vector2 bottomRight, bool layered)
    {
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);
        ModContent.GetInstance<OlympusDarkSeaIncidentScene>().Draw(batch, _atlas, camera, view, topLeft, bottomRight, layered);
    }
}
