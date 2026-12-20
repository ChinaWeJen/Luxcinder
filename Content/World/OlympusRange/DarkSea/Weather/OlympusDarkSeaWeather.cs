using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Vehicles.Boats;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
public sealed class OlympusDarkSeaWeather : ModPlayer
{
    internal const int BreakerX = 304;
    private const int WarningTicks = 72;
    private const int BreakerTicks = 38;
    private const int SquallTicks = 180;
    private const int SquallStrikeTick = 64;
    private int _eventTimer;
    private bool _eventPassed;
    private bool _squall;
    private int _travelDirection;
    private Guid _crossingWorld;

#if !LUXCINDER_PRODUCTION
    internal void SetDevelopmentEvent(bool? squall)
    {
        _crossingWorld = Main.ActiveWorldFileData.UniqueId;
        _eventTimer = squall.HasValue ? WarningTicks - 48 : 0;
        _eventPassed = false;
        _squall = squall.GetValueOrDefault();
        _travelDirection = 1;
    }
#endif

    private float TileX => Player.Center.X / 16f;

    internal static float PreviewRain =>
#if !LUXCINDER_PRODUCTION
        DevelopmentBridge.DarkSeaWorkbench.Rain;
#else
        0f;
#endif

    internal static float StormAt(float worldX) => OlympusDarkSeaIncidents.Current.StrengthAt(worldX,
        Math.Max(OlympusDarkSea.StormStrengthAt(worldX / 16f), PreviewRain));

    internal static float SpoutCoverAt(float worldX)
    {
        var incident = OlympusDarkSeaIncidents.Current;
        if (!incident.IsSpout) return 0f;

        var projection = OlympusWaterspoutFog.Project(incident.SpoutPosition, worldX);
        return Ramp(projection.Near, .10f, .82f) * Ramp(incident.SpoutGrowth, 0f, .85f) * incident.SpoutCloudCover;
    }

    internal static float LightningFlash(float rainFlash, float spoutCover)
    {
        var incident = OlympusDarkSeaIncidents.Current;
        float spoutFlash = spoutCover > 0f && incident.TryGetSpoutLightning(out var lightning)
            ? lightning.Flash * spoutCover * (incident.IsLargeSpout ? 1f : .72f)
            : 0f;
        return Math.Max(rainFlash, spoutFlash) * VfxSystem.Settings.FlashGain;
    }

    internal static float VanillaRainGain(float worldX)
    {
        if (!OlympusDarkSea.At(worldX)) return 1f;
#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.DarkSeaWorkbench.Previewing) return 0f;
#endif
        return 1f - Ramp(OlympusDarkSea.StormCoverageAt(worldX / 16f), .14f, .82f);
    }

    internal static float DownpourAt(float worldX, float squallGust)
    {
        float rain = OlympusDarkSea.VanillaRain;
#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.DarkSeaWorkbench.Previewing) rain = PreviewRain;
#endif
        float downpour = Math.Min(1f, rain + squallGust * .46f);
        return OlympusDarkSeaIncidents.Current.DownpourAt(worldX, downpour);
    }

    internal static float CoastalFog(float x)
    {
        float coast = OlympusDarkSea.LayoutEdgeDistance(x);
        float shelter = 1f - Ramp(coast, 72f, 154f);
        return shelter * .57f * (1f - OlympusDarkSea.NightAmount());
    }

    public override void PreUpdateMovement()
    {
        var sailor = Player.GetModPlayer<OlympusVoyagePlayer>();
        if (!OlympusDarkSea.At(Player.Center.X) || Player.whoAmI != Main.myPlayer || Player.dead ||
            !sailor.AtHelm || GetInstance<OlympusVoyage>().Leaving(Player)) return;

        Guid world = Main.ActiveWorldFileData.UniqueId;
        if (_crossingWorld != world)
        {
            _crossingWorld = world;
            _eventTimer = 0;
            _eventPassed = false;
            _travelDirection = 0;
        }
        float tileX = TileX;
        float layoutX = OlympusDarkSea.ToLayoutX(tileX);
        if (OlympusDarkSeaIncidents.Current.Weather)
        {
            _eventTimer = 0;
            _eventPassed = true;
            return;
        }
        if (_eventPassed)
        {
            if (layoutX < 190 || layoutX > 418)
                _eventPassed = false;
            return;
        }

        if (_eventTimer == 0)
        {
#if !LUXCINDER_PRODUCTION
            if (DevelopmentBridge.DarkSeaWorkbench.Previewing) return;
#endif
            if (layoutX is >= 261 and <= 343 && Math.Abs(Player.velocity.X) >= 1f)
            {
                _squall = Main.rand.NextBool();
                if (_squall && OlympusDarkSea.StormStrengthAt(tileX) <= .5f)
                {
                    _eventPassed = true;
                    return;
                }
                _travelDirection = Math.Sign(Player.velocity.X);
                _eventTimer = 1;
            }
            return;
        }

        int impact = ++_eventTimer - WarningTicks;
        float stormStrength = OlympusDarkSea.StormStrengthAt(tileX);
        if (_squall)
        {
            if (impact == SquallStrikeTick && stormStrength > .5f)
                SoundEngine.PlaySound(SoundID.Thunder with { Volume = .56f }, Player.Center);

            if (!sailor.BoatAirborne && impact >= 0 && Player.velocity.X * _travelDirection > 0)
            {
                BoatDriver boat = Player.GetModPlayer<BoatDriver>();
                boat.ApplyDrag(MathHelper.Lerp(1f, .998f, stormStrength));
                boat.ApplyForce(-_travelDirection * .0035f * stormStrength);
            }
        }
        else if (impact == 0)
        {
            if (!sailor.BoatAirborne && Math.Abs(layoutX - BreakerX) <= 83 && Player.Bottom.Y >= (OlympusDarkSea.DeckY - 4) * 16 &&
                Player.Top.Y <= (OlympusDarkSea.WaterY + 6) * 16)
            {
                Player.GetModPlayer<BoatDriver>().ApplyForce(-_travelDirection * 4.4f);
                OlympusBoatAudio.PlayImpact(Player.Bottom + new Vector2(_travelDirection * 96f, 24f),
                    _travelDirection, .64f, true, 4.3f);
            }
            else
                SoundEngine.PlaySound(SoundID.SplashWeak, Player.Center);
        }
        if (impact >= (_squall ? SquallTicks : BreakerTicks))
        {
            _eventTimer = 0;
            _eventPassed = true;
        }
    }

    internal RainEvent GetRainEvent()
    {
        int impact = _eventTimer - WarningTicks;
        if (!_squall)
            return new RainEvent(0f, 0f,
                impact is >= 0 and < BreakerTicks ? (float)impact / BreakerTicks : -1f, _travelDirection);

        float gust = Ramp(impact, 0f, 22f) * (1f - Ramp(impact, SquallTicks - 50, SquallTicks));
        float strike = impact - SquallStrikeTick;
        float flash = strike >= 0f ? MathF.Exp(-strike * .42f) +
            .36f * MathF.Exp(-MathF.Abs(strike - 5f) * .8f) : 0f;
        return new RainEvent(gust, flash, -1f, _travelDirection);
    }

    internal readonly record struct RainEvent(float Gust, float Flash, float Breaker, int Direction)
    {
        internal float BreakerWorldX =>
            OlympusDarkSea.FromLayoutX(BreakerX - Breaker * BreakerTicks * .72f * Direction) * 16f;
    }

    private static float Ramp(float value, float start, float end) =>
        MathHelper.SmoothStep(0f, 1f, (value - start) / (end - start));
}
