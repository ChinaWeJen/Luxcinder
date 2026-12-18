using Luxcinder.Content.Vehicles.Boats;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
public sealed class OlympusCrossingWeather : ModPlayer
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

    internal static float StormAt(float worldX) => OlympusCrossingIncidents.Current.StrengthAt(worldX,
        OlympusCrossing.StormStrengthAt(worldX / 16f));

    internal static float BaseDownpour(float night, float squallGust) =>
        Math.Clamp(night * .76f + squallGust * .46f, 0f, 1f);

    internal static float CoastalFog(float x)
    {
        float coast = OlympusCrossing.LayoutEdgeDistance(x);
        float shelter = 1f - Ramp(coast, 72f, 154f);
        return shelter * .57f * (1f - OlympusCrossing.NightAmount());
    }

    public override void PreUpdateMovement()
    {
        var sailor = Player.GetModPlayer<OlympusVoyagePlayer>();
        if (!OlympusCrossing.Active || Player.whoAmI != Main.myPlayer || Player.dead ||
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
        float layoutX = OlympusCrossing.ToLayoutX(tileX);
        if (OlympusCrossingIncidents.Current.Weather)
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
            if (DevelopmentBridge.CrossingWorkbench.Previewing) return;
#endif
            if (layoutX is >= 261 and <= 343 && Math.Abs(Player.velocity.X) >= 1f)
            {
                _travelDirection = Math.Sign(Player.velocity.X);
                _squall = Main.rand.NextBool();
                _eventTimer = 1;
            }
            return;
        }

        int impact = ++_eventTimer - WarningTicks;
        float stormStrength = OlympusCrossing.StormStrengthAt(tileX);
        if (_squall)
        {
            if (impact == SquallStrikeTick && stormStrength > .5f)
                SoundEngine.PlaySound(SoundID.Thunder with { Volume = .56f }, Player.Center);

            if (!sailor.BoatAirborne && impact >= 0 && layoutX is >= 218 and <= 390 && Player.velocity.X * _travelDirection > 0)
            {
                BoatDriver boat = Player.GetModPlayer<BoatDriver>();
                boat.ApplyDrag(MathHelper.Lerp(1f, .998f, stormStrength));
                boat.ApplyForce(-_travelDirection * .0035f * stormStrength);
            }
        }
        else if (impact == 0)
        {
            if (!sailor.BoatAirborne && Math.Abs(layoutX - BreakerX) <= 83 && Player.Bottom.Y >= (OlympusCrossing.DeckY - 4) * 16 &&
                Player.Top.Y <= (OlympusCrossing.WaterY + 6) * 16)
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
            OlympusCrossing.FromLayoutX(BreakerX - Breaker * BreakerTicks * .72f * Direction) * 16f;
    }

    private static float Ramp(float value, float start, float end) =>
        MathHelper.SmoothStep(0f, 1f, (value - start) / (end - start));
}
