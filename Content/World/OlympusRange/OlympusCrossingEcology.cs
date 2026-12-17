using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingEcology : ModSystem
{
    private static readonly int[] SchoolSites = [67, 114, 179, 251, 342, 410, 479, 533];
    private static readonly int[] JellySites = [92, 155, 217, 305, 367, 455, 525];

    public override void PostUpdateEverything()
    {
        if (!OlympusCrossing.Active || Main.gameMenu) return;

        float seconds = Main.GameUpdateCount / 60f;
        Player player = Main.LocalPlayer;
        if (player.active && !player.dead)
        {
            float depth = player.Center.Y / 16f - OlympusCrossing.WaterY;
            float dark = MathHelper.SmoothStep(0f, 1f, (depth - 40f) / 95f);
            if (dark > 0f && OlympusCrossingHazards.InSea(player))
                Lighting.AddLight(player.Center, new Vector3(.13f, .26f, .35f) * dark);
        }

        foreach (int site in OlympusCrossing.SeepSites)
        {
            Vector2 baseOfSeep = new(site * 16f, OlympusCrossing.SeaFloorY(site) * 16f - 36f);
            float pulse = .83f + .17f * MathF.Sin(seconds * .73f + site);
            Lighting.AddLight(baseOfSeep, new Vector3(.20f, .35f, .41f) * pulse);
        }

        for (int i = 0; i < JellySites.Length; i++)
        {
            int site = JellySites[i];
            int floor = OlympusCrossing.SeaFloorY(site) * 16;
            if (floor - OlympusCrossing.WaterY * 16 <= 2400) continue;

            float phase = JellyPhase(seconds, i);
            Vector2 position = DeepSwimmer(site, floor, phase, seconds, i);
            Point tile = position.ToTileCoordinates();
            if (WorldGen.InWorld(tile.X, tile.Y, 2) && OpenWater(tile.X, tile.Y))
                Lighting.AddLight(position + new Vector2(-9f, -7f), new Vector3(.16f, .30f, .43f) * Window(phase));
        }
    }

    public override void PostDrawTiles()
    {
        if (!OlympusCrossing.Active || Main.mapFullscreen || Main.gameMenu)
            return;

        SpriteBatch batch = Main.spriteBatch;
        Vector2 camera = Main.screenPosition;
        Rectangle range = new((int)camera.X - 150, (int)camera.Y - 96,
            Main.screenWidth + 300, Main.screenHeight + 192);
        float seconds = Main.GameUpdateCount / 60f;
        float night = OlympusCrossing.NightAmount();
        const int waterline = OlympusCrossing.WaterY * 16;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            foreach (int site in OlympusCrossing.SeepSites)
            {
                Vector2 vent = new(site * 16f + 8f, OlympusCrossing.SeaFloorY(site) * 16f - 3f);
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
                int site = SchoolSites[i];
                float storm = OlympusCrossing.StormStrengthAt(site);
                float direction = i % 2 == 0 ? 1f : -1f;
                float phase = Cycle(seconds / (18f + i % 3 * 3f) + i * .237f);
                float opacity = Window(phase) * (1f - night * .82f) * (1f - storm * .32f);
                float centerX = site * 16f + MathHelper.Lerp(-184f, 184f, phase) * direction;
                float centerY = waterline + 34f + i % 3 * 20f + storm * 88f + night * 44f;
                Color tint = new Color(93, 173, 207) * (.65f * opacity);
                for (int j = 0; j < 4 + i % 2; j++)
                {
                    float fishX = centerX - direction * (j * 24f + j % 2 * 9f);
                    float fishY = centerY + (j * 19 % 40) + MathF.Sin(seconds * 1.45f + j * 1.1f + i) * 7f;
                    DrawSwimmer(batch, range, new Vector2(fishX, fishY), NPCID.Goldfish, tint,
                        direction, FrameAt(seconds * 7f + j));
                }
            }

            for (int i = 0; i < JellySites.Length; i++)
            {
                int site = JellySites[i];
                int floor = OlympusCrossing.SeaFloorY(site) * 16;
                float storm = OlympusCrossing.StormStrengthAt(site);
                float phase = JellyPhase(seconds, i);
                float positionX = site * 16f + MathHelper.Lerp(-95f, 95f, phase);
                float positionY = waterline + 212f + i % 3 * 48f + storm * 76f - night * 70f;
                positionY += MathF.Sin(seconds * .88f + i * 1.7f) * 16f;
                Color tint = new Color(127, 185, 229) * (Window(phase) * MathHelper.Lerp(.32f, .54f, night));
                DrawSwimmer(batch, range, new Vector2(positionX, positionY), NPCID.BlueJellyfish, tint,
                    1f, FrameAt(seconds * 3f + i));

                if (floor - waterline > 2400)
                {
                    Color deepTint = new Color(128, 151, 201) * (.65f * Window(phase));
                    DrawSwimmer(batch, range, DeepSwimmer(site, floor, phase, seconds, i),
                        NPCID.AnglerFish, deepTint, 1f,
                        FrameAt(seconds * 4f + i));
                }
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawSwimmer(SpriteBatch batch, Rectangle range, Vector2 world, int type, Color tint,
        float direction, int animation)
    {
        if (tint.A == 0 || !range.Contains(world.ToPoint())) return;

        Point p = world.ToTileCoordinates();
        if (!WorldGen.InWorld(p.X, p.Y, 2) || !OpenWater(p.X - 1, p.Y) || !OpenWater(p.X + 1, p.Y) ||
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
        return !tile.HasTile && tile.LiquidType == LiquidID.Water && tile.LiquidAmount >= 192;
    }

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
internal sealed class OlympusCrossingMusic : ModSceneEffect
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
            if (ModContent.GetInstance<OlympusCrossingAmbience>().DeepMusic)
                return _deepMusicSlot;
            return Main.dayTime ? _dayMusicSlot : _nightMusicSlot;
        }
    }

    public override bool IsSceneEffectActive(Player player)
    {
        bool crossing = OlympusCrossing.Active;
        _nearWaterspout = crossing && !Main.gameMenu && player.active && !player.dead && IsNearWaterspout(player);
        return crossing;
    }

    private bool IsNearWaterspout(Player player)
    {
        var incident = OlympusCrossingIncidents.Current;
        if (!incident.TryGetActiveSpout(out var spout))
            return false;

        // Keep the cue near the funnel and give it a wider exit range to avoid repeated switches.
        float height = Math.Abs(player.Center.Y - OlympusCrossingWaterDepth.SurfaceWorldY);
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
        if (track == _dayMusicSlot || track == _deepMusicSlot || track == _waterspoutMusicSlot)
            volume = ApplyFadeGain(track, volume, fade, fade);

        orig(audio, active, track, volume, ref fade);

        // Bring the daytime track up quickly while surfacing so the deep track can still fade out quickly.
        if (active && track == _dayMusicSlot && _deepMusicSlot > 0 && Main.musicFade[_deepMusicSlot] > 0f &&
            audio.AudioTracks[track]?.IsPlaying == true && audio.AudioTracks[_deepMusicSlot]?.IsPlaying == true)
            fade = Math.Min(1f, fade + QuickFadeStep);
    }

    private void FadeOutMusic(On_LegacyAudioSystem.orig_UpdateCommonTrackTowardStopping orig,
        LegacyAudioSystem audio, int track, float volume, ref float fade, bool nextTrackAudible)
    {
        if (fade > 0f && (track == _dayMusicSlot || track == _deepMusicSlot || track == _waterspoutMusicSlot))
        {
            float previousFade = fade;
            bool depthTransition = (track == _dayMusicSlot && Main.curMusic == _deepMusicSlot) ||
                (track == _deepMusicSlot && Main.curMusic == _dayMusicSlot);
            if (depthTransition)
            {
                // Keep playing until the incoming track starts, then overlap the two at equal power.
                if (audio.AudioTracks[Main.curMusic]?.IsPlaying == true)
                {
                    float incomingFade = Main.musicFade[Main.curMusic];
                    fade = Math.Min(fade, MathF.Sqrt(Math.Max(0f, 1f - incomingFade * incomingFade)));
                }

                nextTrackAudible = false;
            }
            else if (track == _deepMusicSlot || track == _waterspoutMusicSlot)
            {
                fade = Math.Max(0f, fade - QuickFadeStep);
            }

            volume = ApplyFadeGain(track, volume, previousFade, fade);
        }

        orig(audio, track, volume, ref fade, nextTrackAudible);
    }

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
