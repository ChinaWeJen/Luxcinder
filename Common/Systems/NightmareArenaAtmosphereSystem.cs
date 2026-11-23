using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics.NightmareNebula;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Common.Systems;

/// <summary>Client-only, world-space atmosphere; never participates in collision or poison damage.</summary>
public sealed class NightmareArenaAtmosphereSystem : ModSystem
{
    private NebulaFlowField _field;
    private NebulaRenderer _renderer = new();
    private Asset<Effect> _effect, _environmentEffect;
    private NightmareEnvironmentRenderer _environment = new();
    private readonly NightmareEnvironmentMap _environmentMap = new();
    private readonly Vector2[] _previousPlayers = new Vector2[256];
    private readonly bool[] _hadPlayer = new bool[256];
    private readonly NebulaInteractor[] _players = new NebulaInteractor[256];
    private readonly NebulaInteractor[] _substepPlayers = new NebulaInteractor[256];
    private readonly NebulaRay[] _rays = new NebulaRay[1000];
    private Rectangle _fieldBounds;
    private VfxQuality _quality;
    private int _ticks, _rayCount;
    private bool _renderFailure;
    private Vector2 _eye = new(101, 40);
    private Asset<Texture2D> _growth;
    private NightmareBackdropSprite[] _wallSprites;
    private float _wallFade, _wallTime;
    private float _fade, _attackVisibility = 1f;
    private static readonly Point[] Colonies = {
        new(40,13), new(58,7), new(160,13), new(188,36),
        new(47,94), new(110,94), new(162,96), new(7,42)
    };

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        On_Main.DrawCachedNPCs += DrawBeforePlatforms;
        Main.OnPreDraw += Prepare;
    }
    public override void Unload()
    {
        On_Main.DrawCachedNPCs -= DrawBeforePlatforms;
        Main.OnPreDraw -= Prepare;
        ReleaseSurface();
        _field = null;
        _effect = _environmentEffect = null;
        _growth = null;
        _wallSprites = null;
    }
    public override void ClearWorld()
    {
        _fade = 0f;
        _wallFade = _wallTime = 0f;
        _attackVisibility = 1f;
        _ticks = _rayCount = 0;
        _field = null;
        _fieldBounds = Rectangle.Empty;
        _renderFailure = false;
        Array.Clear(_hadPlayer);
        ReleaseSurface();
    }
    private void ReleaseSurface()
    {
        NebulaRenderer previous = _renderer;
        _renderer = new NebulaRenderer();
        NightmareEnvironmentRenderer previousEnvironment = _environment;
        _environment = new NightmareEnvironmentRenderer();
        Main.QueueMainThreadAction(() => { previous.Dispose(); previousEnvironment.Dispose(); });
    }
    public override void OnWorldUnload() => ClearWorld();

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || Main.gamePaused)
            return;
        bool inArena = NightmarePlaceCorruptionGen.HasNebulaArena &&
            NightmarePlaceCorruptionGen.IsPlayerInChamber(Main.LocalPlayer, 24);
        _wallFade = MathHelper.Clamp(_wallFade + (inArena ? .014f : -.018f), 0f, 1f);
        if (_wallFade > 0f)
            _wallTime += 1f / 60f;
        bool near = VfxSystem.Settings.Intensity > 0f && inArena;
        _fade = MathHelper.Clamp(_fade + (near ? .012f : -.018f), 0f, 1f);
        if (_fade <= 0f)
            return;
        Rectangle b = NightmarePlaceCorruptionGen.BuildingBounds;
        VfxQuality quality = VfxSystem.Settings.Quality;
        EnsureField(b, quality);
        int interval = quality == VfxQuality.Low ? 4 : quality == VfxQuality.Balanced ? 3 : 2;
        if (++_ticks >= interval)
        {
            float elapsed = _ticks / 60f;
            _ticks = 0;
            int count = CollectPlayers(b);
            CollectRays(b);
            int steps = (int)MathF.Ceiling(elapsed * 30f - .0001f);
            for (int step = 0; step < steps; step++)
            {
                for (int i = 0; i < count; i++)
                {
                    NebulaInteractor p = _players[i];
                    _substepPlayers[i] = new NebulaInteractor(
                        Vector2.Lerp(p.Previous, p.Position, step / (float)steps),
                        Vector2.Lerp(p.Previous, p.Position, (step + 1f) / steps), p.Radius);
                }
                _field.Step(elapsed / steps, _substepPlayers.AsSpan(0, count), _rays.AsSpan(0, _rayCount));
            }
        }
        _attackVisibility = MathHelper.Lerp(_attackVisibility, _rayCount > 0 ? .86f : 1f, .06f);
    }

    private void DrawBeforePlatforms(On_Main.orig_DrawCachedNPCs orig, Main self, List<int> npcCache, bool behindTiles)
    {
        // This cache is visited before both direct and cached non-solid tiles, even when empty.
        // DrawNPCs(behindTiles:true) is too late: it follows platforms and can cover them.
        if (ReferenceEquals(npcCache, self.DrawCacheNPCsBehindNonSolidTiles) && !Main.gameMenu)
        {
            // 花丛先画：墙壁之后、雾气之前 ⇒ 物块压住它、雾气也罩住它。
            NightmareFlowerbedSystem.DrawUnderFog();

            if (_wallFade > .001f && NightmarePlaceCorruptionGen.HasNebulaArena)
                DrawAtmosphere();
        }

        orig(self, npcCache, behindTiles);
    }

    private void DrawAtmosphere()
    {
        Rectangle b = NightmarePlaceCorruptionGen.BuildingBounds;
        Vector2 origin = b.TopLeft() * 16f;
        _environment.Draw(Main.spriteBatch, origin, Main.screenPosition);
        Texture2D growth = (_growth ??= ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/NightmareArena/RimGrowth", AssetRequestMode.ImmediateLoad)).Value;
        for (int i = 0; i < Colonies.Length; i++)
        {
            float breath = .8f + .2f * MathF.Sin(_wallTime * .38f + i * 1.7f);
            Main.spriteBatch.Draw(growth, WorldColony(b, Colonies[i]) - Main.screenPosition,
                null, Lighting.GetColor((int)(WorldColony(b, Colonies[i]).X / 16f), (int)(WorldColony(b, Colonies[i]).Y / 16f)) * (.65f * breath * _wallFade), i < 4 ? MathHelper.Pi : 0,
                growth.Size() * new Vector2(.5f, .85f), 1.6f, SpriteEffects.None, 0f);
        }
    }

    private void EnsureBackdrop()
    {
        if (_wallSprites != null)
            return;
        var sprites = new List<NightmareBackdropSprite>();
        try
        {
            NightmareBackdropDefinition composition = NightmareBackdropDefinition.Parse(Mod.GetFileBytes(NightmareBackdropDefinition.FilePath));
            foreach (NightmareBackdropLayer layer in composition.Layers)
            {
                if (!layer.Enabled || layer.Opacity <= 0)
                    continue;
                try
                {
                    Texture2D texture = ModContent.Request<Texture2D>($"Luxcinder/{layer.Asset}", AssetRequestMode.ImmediateLoad).Value;
                    sprites.Add(new NightmareBackdropSprite(layer, texture));
                }
                catch (Exception ex)
                {
                    Mod.Logger.Warn($"Nightmare backdrop layer '{layer.Id}' could not load '{layer.Asset}'; the other layers remain available. {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Mod.Logger.Error($"Could not load nightmare backdrop composition '{NightmareBackdropDefinition.FilePath}'.", ex);
        }
        _wallSprites = sprites.ToArray();
    }

    private static Vector2 WorldColony(Rectangle b, Point p)
    {
        bool mirrored = NightmarePlaceCorruptionGen.BuildingCenter.X - b.X == 99;
        return new Vector2((b.X + (mirrored ? b.Width - 1 - p.X : p.X)) * 16f, (b.Y + p.Y) * 16f);
    }

    private void EnsureField(Rectangle b, VfxQuality quality)
    {
        if (_field != null && _fieldBounds == b && _quality == quality)
            return;
        int width = quality switch { VfxQuality.Low => 80, VfxQuality.Balanced => 112, VfxQuality.Cinematic => 160, _ => 128 };
        int height = quality switch { VfxQuality.Low => 44, VfxQuality.Balanced => 60, VfxQuality.Cinematic => 84, _ => 72 };
        float hx = 100f / width, hy = 52f / height;
        bool Open(float x, float y)
        {
            // Conservative footprint sampling prevents thin solid roots leaking at a coarse quality tier.
            for (int sy = -1; sy <= 1; sy++)
                for (int sx = -1; sx <= 1; sx++)
                {
                    int tx = b.X + (int)(x + sx * hx * .8f), ty = b.Y + (int)(y + sy * hy * .8f);
                    Tile tile = Main.tile[tx, ty];
                    if (tile.HasTile && !tile.IsActuated && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                        return false;
                }
            return true;
        }
        var next = new NebulaFlowField(width, height, unchecked(b.X * 73856093 ^ b.Y * 19349663), Open);
        if (_field != null && _fieldBounds == b)
            next.Inherit(_field);
        else
        { Array.Clear(_hadPlayer); _ticks = 0; }
        _field = next;
        _fieldBounds = b;
        _quality = quality;
    }

    private int CollectPlayers(Rectangle b)
    {
        int count = 0;
        for (int i = 0; i < Main.maxPlayers && i < _hadPlayer.Length; i++)
        {
            Player p = Main.player[i];
            if (p == null || !p.active || p.dead || p.ghost || !NightmarePlaceCorruptionGen.IsPlayerInChamber(p, 14))
            { _hadPlayer[i] = false; continue; }
            Vector2 position = p.Center / 16f - b.TopLeft();
            Vector2 previous = _hadPlayer[i] ? _previousPlayers[i] : position;
            if (Vector2.DistanceSquared(previous, position) > 35f * 35f)
                previous = position;
            _players[count++] = new NebulaInteractor(previous, position);
            _previousPlayers[i] = position;
            _hadPlayer[i] = true;
        }
        return count;
    }

    private void CollectRays(Rectangle b)
    {
        _rayCount = 0;
        int bossId = -1;
        _eye = new Vector2(NightmarePlaceCorruptionGen.BuildingCenter.X - b.X + 1f, 40f);
        for (int i = 0; i < Main.maxNPCs; i++)
            if (Main.npc[i].active && Main.npc[i].ModNPC is NightmaresNucleus &&
                b.Contains((int)(Main.npc[i].Center.X / 16f), (int)(Main.npc[i].Center.Y / 16f)))
            { bossId = i; _eye = Main.npc[i].Center / 16f - b.TopLeft() - new Vector2(0, 73f / 16f); break; }
        if (bossId < 0)
            return;
        for (int i = 0; i < Main.maxProjectiles && _rayCount < _rays.Length; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active)
                continue;
            float length = p.localAI[1] / 16f;
            float width, clearance, light;
            if (p.ModProjectile is NightmareLaserBeam beam && beam.IsOwnedBy(bossId))
            {
                width = beam.IsEmpowered ? 5.4f : 4.5f;
                clearance = 1f;
                light = beam.IsEmpowered ? .85f : .64f;
            }
            else if (p.ModProjectile is NightmareLaserTelegraph warning && warning.IsOwnedBy(bossId))
            {
                length = warning.GetTelegraphVisibleLength(length);
                float alpha = warning.GetTelegraphAlpha();
                width = warning.IsDecoy ? 2.8f : 3.5f;
                clearance = alpha * (warning.IsDecoy ? .35f : .65f);
                light = alpha * (warning.IsDecoy ? .08f : .30f);
            }
            else
                continue;
            if (length <= 0f)
                continue;
            _rays[_rayCount++] = new NebulaRay(p.Center / 16f - b.TopLeft(), p.rotation.ToRotationVector2(),
                length, width, clearance, light);
        }
    }

    private void Prepare(GameTime time)
    {
        if (Main.gameMenu || _wallFade <= .001f || Main.instance?.GraphicsDevice == null || !NightmarePlaceCorruptionGen.HasNebulaArena)
            return;
        try
        {
            Rectangle b = NightmarePlaceCorruptionGen.BuildingBounds;
            EnsureBackdrop();
            _environmentMap.Update((x, y) => Lighting.GetColor(b.X + x, b.Y + y), (x, y) =>
            {
                Tile tile = Main.tile[b.X + x, b.Y + y];
                return tile.WallType > 0 && (!tile.HasTile || tile.IsActuated || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
            }, _field);
            if (_field != null && _fade > .001f)
            {
                _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/NightmareNebula", AssetRequestMode.ImmediateLoad);
                _renderer.Prepare(Main.instance.GraphicsDevice, Main.spriteBatch, _effect.Value,
                    _field, _quality, _eye, _attackVisibility, NightmarePoisonGasSystem.VisualOpacity);
            }
            _environmentEffect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/NightmareEnvironment", AssetRequestMode.ImmediateLoad);
            bool mirrored = NightmarePlaceCorruptionGen.BuildingCenter.X - b.X == 99;
            _environment.Prepare(Main.instance.GraphicsDevice, Main.spriteBatch, _environmentEffect.Value,
                _wallSprites, _renderer.Ready ? _renderer.Surface : null, _environmentMap,
                _wallFade, _fade * Math.Clamp(VfxSystem.Settings.Intensity, 0, 1.5f), _wallTime, mirrored,
                VfxSystem.Settings.Intensity, VfxSystem.Settings.ReducedFlashes);
        }
        catch (Exception ex)
        {
            if (!_renderFailure)
                Mod.Logger.Error("Could not prepare lit nightmare environment.", ex);
            _renderFailure = true;
        }
    }
}
