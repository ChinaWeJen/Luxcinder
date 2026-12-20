using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaEcology : ModSystem
{
    private static readonly int[] SchoolSites = [32, 54, 81, 112, 139, 167, 201, 224, 252, 283, 311, 339, 373, 402, 427, 453, 483, 511, 539, 564];
    private static readonly int[] JellySites = [55, 92, 126, 155, 189, 217, 249, 287, 320, 349, 377, 409, 438, 464, 499, 533, 559];
    private const int DeepSwimmerDepth = 150 * 16;

    public override void PostUpdateEverything()
    {
        if (!OlympusDarkSea.Local || Main.gameMenu) return;

        float seconds = Main.GameUpdateCount / 60f;
        Player player = Main.LocalPlayer;
        if (player.active && !player.dead)
        {
            float depth = player.Center.Y / 16f - OlympusDarkSea.WaterY;
            float dark = MathHelper.SmoothStep(0f, 1f, (depth - 40f) / 95f);
            if (dark > 0f && OlympusDarkSeaHazards.InSea(player))
                Lighting.AddLight(player.Center, new Vector3(.13f, .26f, .35f) * dark);
        }

        foreach (int site in OlympusDarkSea.SeepSites)
        {
            Vector2 baseOfSeep = new(site * 16f, OlympusDarkSea.SeaFloorY(site) * 16f - 36f);
            float pulse = .83f + .17f * MathF.Sin(seconds * .73f + site);
            Lighting.AddLight(baseOfSeep, new Vector3(.20f, .35f, .41f) * pulse);
        }

        for (int i = 0; i < JellySites.Length; i++)
        {
            int site = SiteTile(JellySites[i]);
            int floor = OlympusDarkSea.SeaFloorY(site) * 16;
            if (floor - OlympusDarkSea.WaterY * 16 <= DeepSwimmerDepth) continue;

            float phase = JellyPhase(seconds, i);
            Vector2 position = DeepSwimmer(site, floor, phase, seconds, i);
            Point tile = position.ToTileCoordinates();
            if (WorldGen.InWorld(tile.X, tile.Y, 2) && OpenWater(tile.X, tile.Y))
                Lighting.AddLight(position + new Vector2(9f, -7f), new Vector3(.16f, .30f, .43f) * Window(phase));
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.mapFullscreen || Main.gameMenu || !OlympusDarkSea.Active && !OlympusIsland.Active)
            return;

        SpriteBatch batch = Main.spriteBatch;
        Vector2 camera = Main.screenPosition;
        Rectangle range = new((int)camera.X - 150, (int)camera.Y - 96,
            Main.screenWidth + 300, Main.screenHeight + 192);
        bool crossing = OlympusDarkSea.Local;
        bool coast = OlympusIsland.IsMarineCoast(range.Left / 16, out _) ||
            OlympusIsland.IsMarineCoast(range.Right / 16, out _);
        if (!crossing && !coast) return;

        float seconds = Main.GameUpdateCount / 60f;
        float night = OlympusDarkSea.NightAmount();
        int waterline = OlympusDarkSea.WaterY * 16;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (coast) DrawCoastalSchools(batch, range, seconds, night);
            if (!crossing) return;

            foreach (int site in OlympusDarkSea.SeepSites)
            {
                Vector2 vent = new(site * 16f + 8f, OlympusDarkSea.SeaFloorY(site) * 16f - 3f);
                if (!range.Contains(vent.ToPoint())) continue;

                Texture2D pixel = TextureAssets.MagicPixel.Value;
                Rectangle source = new(0, 0, 1, 1);
                for (int i = 0; i < 9; i++)
                {
                    float life = Cycle(seconds / (5.1f + i % 3) + i * .618f + site);
                    Vector2 world = vent + new Vector2((i % 4 - 1) * 4f +
                        MathF.Sin(life * 3.2f + i) * (2f + life * 9f), -life * (100f + i % 4 * 14f));
                    Point tile = world.ToTileCoordinates();
                    if (!OpenWater(tile.X, tile.Y)) continue;

                    float opacity = MathF.Sin(life * MathHelper.Pi) * .46f;
                    Vector2 position = (world - camera).Floor();
                    batch.Draw(pixel, position, source, new Color(118, 182, 195) * opacity,
                        0f, Vector2.Zero, new Vector2(1 + i % 2, 1f), SpriteEffects.None, 0f);
                }
            }

            for (int i = 0; i < SchoolSites.Length; i++)
            {
                int site = SiteTile(SchoolSites[i]);
                if (Math.Abs(site * 16f - range.Center.X) > range.Width / 2f + 370f) continue;
                float storm = OlympusDarkSea.StormStrengthAt(site);
                float direction = i % 2 == 0 ? 1f : -1f;
                float phase = Cycle(seconds / (18f + i % 3 * 3f) + i * .237f);
                float centerY = waterline + 48f + i % 4 * 30f + storm * 108f + night * 54f;
                Color tint = new Color(115, 179, 209) * (.72f * (1f - night * .60f) * (1f - storm * .32f));
                DrawSchool(batch, range, site, centerY, NPCID.Goldfish, 6 + i % 4, tint, direction, seconds, phase);
                if (i % 2 == 0)
                    DrawSchool(batch, range, site, waterline + 283f + i % 3 * 88f, NPCID.Pupfish, 5,
                        new Color(116, 167, 193) * .53f, -direction, seconds, Cycle(phase + .44f));
            }

            for (int i = 0; i < JellySites.Length; i++)
            {
                int site = SiteTile(JellySites[i]);
                if (Math.Abs(site * 16f - range.Center.X) > range.Width / 2f + 120f) continue;
                int floor = OlympusDarkSea.SeaFloorY(site) * 16;
                float storm = OlympusDarkSea.StormStrengthAt(site);
                float phase = JellyPhase(seconds, i);
                float positionX = site * 16f + MathHelper.Lerp(-95f, 95f, phase);
                float depth = Math.Min((floor - waterline) * .54f, 440f + i % 4 * 150f);
                float positionY = waterline + depth + storm * 76f - night * 110f;
                positionY += MathF.Sin(seconds * .88f + i * 1.7f) * 16f;
                bool pink = i % 3 == 0;
                Color tint = (pink ? new Color(219, 151, 193) : new Color(127, 185, 229)) *
                    (Window(phase) * MathHelper.Lerp(.35f, .62f, night));
                DrawSwimmer(batch, range, new Vector2(positionX, positionY), pink ? NPCID.PinkJellyfish : NPCID.BlueJellyfish,
                    tint, 1f, FrameAt(seconds * 3f + i));

                if (floor - waterline > DeepSwimmerDepth)
                {
                    Color deepTint = new Color(128, 151, 201) * (.65f * Window(phase));
                    DrawSwimmer(batch, range, DeepSwimmer(site, floor, phase, seconds, i),
                        NPCID.AnglerFish, deepTint, 1f,
                        FrameAt(seconds * 4f + i));
                }

                if (i % 3 == 1 && floor - waterline > 1200)
                {
                    float squidPhase = Cycle(seconds / 26f + i * .619f);
                    Vector2 squid = new(site * 16f + MathHelper.Lerp(102f, -102f, squidPhase),
                        floor - Math.Min(940f, (floor - waterline) * .42f) + MathF.Sin(seconds * .69f + i) * 38f);
                    DrawSwimmer(batch, range, squid, NPCID.Squid, new Color(112, 169, 187) * (.64f * Window(squidPhase)),
                        -1f, FrameAt(seconds * 4f + i));
                }
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawCoastalSchools(SpriteBatch batch, Rectangle range, float seconds, float night)
    {
        int waterline = OlympusIsland.SeaLevel * 16;
        const int spacing = 34;
        int first = Math.Max(0, (range.Left / 16 - spacing) / spacing);
        int last = (range.Right / 16 + spacing) / spacing;
        for (int i = first; i <= last; i++)
        {
            int site = i * spacing + i % 3 * 7;
            if (!OlympusIsland.IsMarineCoast(site, out bool east)) continue;
            float direction = i % 2 == 0 ? 1f : -1f;
            float phase = Cycle(seconds / (14f + i % 3 * 4f) + i * .381f);
            int fish = east ? NPCID.Pupfish : NPCID.Goldfish;
            Color tint = east ? new Color(140, 218, 217) : new Color(163, 195, 192);
            DrawSchool(batch, range, site, waterline + 52f + i % 4 * 38f, fish, 5 + i % 4,
                tint * MathHelper.Lerp(.76f, .39f, night), direction, seconds, phase);

            float lowerPhase = Cycle(phase + .43f);
            float lowerY = waterline + 218f + i % 3 * 63f;
            if (east)
                DrawSchool(batch, range, site, lowerY, NPCID.Seahorse, 3,
                    new Color(187, 219, 177) * .65f, -direction, seconds, lowerPhase);
            else if (i % 2 == 0)
                DrawSwimmer(batch, range,
                    new Vector2(site * 16f + MathHelper.Lerp(-112f, 112f, lowerPhase), lowerY + MathF.Sin(seconds + i) * 15f),
                    NPCID.SeaTurtle, new Color(166, 208, 175) * (.66f * Window(lowerPhase)),
                    1f, FrameAt(seconds * 4f + i));
        }
    }

    private static void DrawSchool(SpriteBatch batch, Rectangle range, int site, float centerY, int type,
        int count, Color tint, float direction, float seconds, float phase)
    {
        if (centerY < range.Top - 45 || centerY > range.Bottom + 10) return;
        float centerX = site * 16f + MathHelper.Lerp(-176f, 176f, phase) * direction;
        tint *= Window(phase);
        for (int j = 0; j < count; j++)
        {
            float x = centerX - direction * (j * 19f + j % 2 * 7f);
            float y = centerY + j * 17 % 36 + MathF.Sin(seconds * 1.45f + j * 1.1f + site) * 6f;
            DrawSwimmer(batch, range, new Vector2(x, y), type, tint, direction, FrameAt(seconds * 7f + j));
        }
    }

    private static void DrawSwimmer(SpriteBatch batch, Rectangle range, Vector2 world, int type, Color tint,
        float direction, int animation)
    {
        if (tint.A == 0 || !range.Contains(world.ToPoint())) return;

        Point p = world.ToTileCoordinates();
        if (!WorldGen.InWorld(p.X, p.Y, 2) || !OpenWater(p.X, p.Y) || !OpenWater(p.X - 1, p.Y) || !OpenWater(p.X + 1, p.Y) ||
            !OpenWater(p.X, p.Y - 1) || !OpenWater(p.X, p.Y + 1))
            return;

        Main.instance.LoadNPC(type);
        Texture2D texture = TextureAssets.Npc[type].Value;
        int frameCount = Main.npcFrameCount[type];
        Rectangle source = texture.Frame(1, frameCount, 0, animation % frameCount);
        SpriteEffects facing = direction > 0f ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(texture, (world - Main.screenPosition).Floor(), source, tint, 0f,
            new Vector2(source.Width, source.Height) * .5f, 1.0f, facing, 0f);
    }

    private static bool OpenWater(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return !tile.HasTile && OlympusMarineEcology.IsWater(tile);
    }

    private static int SiteTile(int layoutX) => (int)MathF.Round(OlympusDarkSea.FromLayoutX(layoutX));
    private static int FrameAt(float time) => (int)time;
    private static float Cycle(float phase) => phase - MathF.Floor(phase);
    private static float JellyPhase(float seconds, int index) =>
        Cycle(seconds / (29f + index % 3 * 5f) + index * .39f);
    private static Vector2 DeepSwimmer(int site, int floor, float phase, float seconds, int index) =>
        new(site * 16f + MathHelper.Lerp(-95f, 95f, phase), floor - 120f - index % 3 * 72f +
            MathF.Sin(seconds * .63f + index) * 24f);
    private static float Window(float phase) =>
        MathHelper.SmoothStep(0f, 1f, phase / .17f) * MathHelper.SmoothStep(1f, 0f, (phase - .83f) / .17f);
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaMusic : ModSceneEffect
{
    private const string DayMusicPath = "Assets/Music/MountOlympus/AbyssalTemple";
    private const string DeepMusicPath = "Assets/Music/MountOlympus/TrenchWhispers";
    private const string NightMusicPath = "Assets/Music/MountOlympus/SeaK01";
    private const string WaterspoutMusicPath = "Assets/Music/MountOlympus/CallOfTheMaelstrom";
    private const float QuickFadeStep = 0.04f;

    private int _dayMusicSlot;
    private int _deepMusicSlot;
    private int _nightMusicSlot;
    private int _waterspoutMusicSlot;
    private bool _nearWaterspout;

    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override int Music
    {
        get
        {
            if (_nearWaterspout)
                return _waterspoutMusicSlot;
            if (ModContent.GetInstance<OlympusDarkSeaAmbience>().DeepMusic)
                return _deepMusicSlot;
            return Main.dayTime ? _dayMusicSlot : _nightMusicSlot;
        }
    }

    public override bool IsSceneEffectActive(Player player)
    {
        bool crossing = OlympusDarkSea.At(player.Center.X);
        _nearWaterspout = crossing && !Main.gameMenu && player.active && !player.dead && IsNearWaterspout(player);
        return crossing;
    }

    private bool IsNearWaterspout(Player player)
    {
        var incident = OlympusDarkSeaIncidents.Current;
        if (!incident.TryGetActiveSpout(out var spout))
            return false;

        // Keep the cue near the funnel and give it a wider exit range to avoid repeated switches.
        float height = Math.Abs(player.Center.Y - OlympusDarkSeaWaterDepth.SurfaceWorldY);
        float near = OlympusWaterspoutFog.Project(spout, player.Center.X).Near;
        float entry = incident.IsLargeSpout ? .18f : .27f;
        return height <= (_nearWaterspout ? 768f : 640f) && near >= (_nearWaterspout ? entry * .65f : entry);
    }

    public override void SetupContent()
    {
        _dayMusicSlot = MusicLoader.GetMusicSlot(Mod, DayMusicPath);
        _deepMusicSlot = MusicLoader.GetMusicSlot(Mod, DeepMusicPath);
        _nightMusicSlot = MusicLoader.GetMusicSlot(Mod, NightMusicPath);
        _waterspoutMusicSlot = MusicLoader.GetMusicSlot(Mod, WaterspoutMusicPath);
    }

    public override void Load()
    {
        On_LegacyAudioSystem.UpdateCommonTrack += FadeInMusic;
        On_LegacyAudioSystem.UpdateCommonTrackTowardStopping += FadeOutMusic;
    }

    public override void Unload()
    {
        On_LegacyAudioSystem.UpdateCommonTrack -= FadeInMusic;
        On_LegacyAudioSystem.UpdateCommonTrackTowardStopping -= FadeOutMusic;
    }

    private void FadeInMusic(On_LegacyAudioSystem.orig_UpdateCommonTrack orig,
        LegacyAudioSystem audio, bool active, int track, float volume, ref float fade)
    {
        bool crossingTrack = IsCrossingTrack(track);
        if (crossingTrack)
            volume = ApplyFadeGain(track, volume, fade, fade);

        orig(audio, active, track, volume, ref fade);

        if (active && crossingTrack && audio.AudioTracks[track]?.IsPlaying == true)
            fade = Math.Min(1f, fade + QuickFadeStep);
    }

    private void FadeOutMusic(On_LegacyAudioSystem.orig_UpdateCommonTrackTowardStopping orig,
        LegacyAudioSystem audio, int track, float volume, ref float fade, bool nextTrackAudible)
    {
        if (fade > 0f && IsCrossingTrack(track))
        {
            float previousFade = fade;
            int incoming = Main.curMusic;
            bool depthTransition = (IsSurfaceTrack(track) && incoming == _deepMusicSlot) ||
                (track == _deepMusicSlot && IsSurfaceTrack(incoming));
            if (depthTransition && audio.AudioTracks[incoming]?.IsPlaying == true)
            {
                float incomingFade = Main.musicFade[incoming];
                fade = Math.Min(fade, MathF.Sqrt(Math.Max(0f, 1f - incomingFade * incomingFade)));
                nextTrackAudible = false;
            }
            else
            {
                fade = Math.Max(0f, fade - QuickFadeStep);
            }

            volume = ApplyFadeGain(track, volume, previousFade, fade);
        }

        orig(audio, track, volume, ref fade, nextTrackAudible);
    }

    private bool IsSurfaceTrack(int track) => track == _dayMusicSlot || track == _nightMusicSlot;

    private bool IsCrossingTrack(int track) => IsSurfaceTrack(track) || track == _deepMusicSlot || track == _waterspoutMusicSlot;

    private static float ApplyFadeGain(int track, float volume, float previousFade, float gain)
    {
        // The engine supplies volume with its linear fade already applied, before the XACT volume curve.
        float fullVolume = previousFade > 0f ? volume / previousFade : 0f;
        if (MusicID.Sets.SkipsVolumeRemap[track])
            return fullVolume * gain;

        // The XACT curve is 31 dB per volume unit. Apply gain in dB to keep the overlap at equal power.
        return fullVolume + (20f / 31f) * MathF.Log10(Math.Max(0.000001f, gain));
    }
}
