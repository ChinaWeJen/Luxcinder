using System.Diagnostics;
using System.IO;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using ReLogic.Graphics;
using SubworldLibrary;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using SpoutStage = Luxcinder.Content.World.OlympusRange.OlympusWaterspoutBoatMotion.Stage;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyagePlayer
{
    public override void PreUpdateMovement()
    {
        if (Player.dead || !IsLocal) return;
        if (!AtHelm)
        {
            if (OlympusDarkSea.At(Player.Center.X))
                _ejection?.MoveRider(Player);
            return;
        }

        if (!Afloat)
        {
            Driver.Stop();
            return;
        }

        if (GetInstance<OlympusVoyage>().Leaving(Player))
        {
            _waveMotion = default;
            _spoutMotion = default;
            Driver.Stop();
            return;
        }

        float speedMultiplier = 1f;
        float steeringAuthority = 1f;
        bool crossing = OlympusDarkSea.At(Player.Center.X);
        if (crossing)
        {
            float tileX = Player.Center.X / 16f;
            var incidents = OlympusDarkSeaIncidents.Current;
            float wind = OlympusDarkSea.WindAt(tileX);
            float storm = incidents.StrengthAt(Player.Center.X, OlympusDarkSea.StormStrengthAt(tileX));
            if (incidents.TryStormWind(Player.Center.X, out float gale, out float gust))
                wind = MathHelper.Lerp(wind, gale, Math.Clamp(gust * 2f, 0f, 1f));
            speedMultiplier -= .32f * Math.Max(0f, -Driver.Steering * wind) * storm;
            if (!_spoutMotion.Airborne)
                steeringAuthority = _spoutMotion.ApplySurfaceWind(incidents, Driver, Player);
            if (_spoutMotion.Airborne)
            {
                _waveMotion = default;
                if (_spoutMotion.MoveInAir(incidents, Driver, Player) && Main.rand.NextBool(3))
                    EjectFromBoat();
                return;
            }
            incidents.ApplyTyphoonWaves(Driver, Player, BoatAirborne, ref _crossingIncidentSerial, ref _crossingWaveMask);
        }

        Driver.Drive(speedMultiplier, BoatDriver.BoostSpeed, HasBoatAccess, BoatAirborne, steeringAuthority);
        if (OlympusIsland.Active && !BoatAirborne && Player.velocity.X != 0f)
        {
            float nextX = Player.Center.X + Player.velocity.X;
            float nextDeckY = IsGangwayAt(nextX)
                ? OlympusVoyageBoat.GangwayDeckY(nextX)
                : OlympusVoyageBoat.DeckWorldY(nextX, Player.velocity.X);
            var nextPosition = new Vector2(nextX - Player.width * .5f, nextDeckY - Player.height);
            if (OlympusDarkSeaRuinPlayerCollision.HitsStaticTerrain(nextPosition, Player.width, Player.height))
                Driver.Stop();
        }
        if (OlympusDarkSea.VoyageActive && OlympusSeaVoyages.Rebuilding &&
            (Player.velocity.X < 0f && Player.Center.X >= OlympusSeaVoyages.HoldLine && Player.Center.X + Player.velocity.X < OlympusSeaVoyages.HoldLine ||
                Player.velocity.X > 0f && Player.Center.X <= OlympusSeaVoyages.WestHoldLine && Player.Center.X + Player.velocity.X > OlympusSeaVoyages.WestHoldLine))
            Driver.Stop();
        if (MainlandWaterline is float previousSurface)
        {
            float x = Player.Center.X;
            float travel = Player.velocity.X;
            // At full boost a tick can cross a whole liquid tile.
            if ((Math.Abs(travel) > 16f &&
                    !OlympusMainlandSea.TryFollowSurface(Player, x + travel * .5f, previousSurface, out _)) ||
                !OlympusMainlandSea.TryFollowSurface(Player, x + travel, previousSurface, out _))
                Driver.Stop();
        }
    }

    public override void FrameEffects()
    {
        // Land before Terraria chooses between grounded and airborne animation frames.
        if (IsLocal && !Player.dead && !AtHelm && HasBoatAccess)
            LandOnParkedBoat();
    }

    public override void PostUpdate()
    {
        if (!HasBoatAccess || Player.dead) return;
        if (!AtHelm)
        {
            if (OlympusDarkSea.At(Player.Center.X))
                UpdateEjection();
            if (IsLocal) UpdateBoatSeparation();
            return;
        }

        if (!InVoyageWorld && !UpdateMainlandBoat()) return;

        Vector2 contact = KeepFeetOnDeck();
        if (IsLocal)
        {
            float x = Player.Center.X;
            bool crossing = OlympusDarkSea.At(x);
            if (crossing)
                SyncWaterspoutPose();
            if (OnGangway)
                WaterWake?.Detach();
            else
            {
                Vector2 surface = new(x, MainlandWaterline ?? OlympusVoyageBoat.DefaultWaterline);
                float current = crossing ? OlympusStormSea.SurfaceFlowAt(x, OlympusStormSea.Phases) *
                    OlympusDarkSea.WaterBlend(x) / 60f : 0f;
                (WaterWake ??= new BoatWaterWake()).Update(surface, Main.GameUpdateCount, contact, Driver.Thrust,
                    current, MainlandWaterline.HasValue ? OlympusMainlandSea.WakeSurfaceAt : null);
            }
        }
    }

    private bool UpdateMainlandBoat()
    {
        if (IsLocal)
        {
            if (TryFollowMainlandWaterline()) return true;

            float clearance = OlympusMainlandSea.GetHullClearanceBelow(Player);
            if (OlympusMainlandSea.TryGetContactWaterline(Player, clearance, out float contact))
            {
                MainlandWaterline = contact;
                _mainlandSafeX = Player.Center.X;
                return true;
            }

            // Let Terraria apply gravity while the keel is clear of both water and terrain.
            float deckY = Player.Bottom.Y + clearance - BoatMount.KeelBelowDeck;
            Vector2 rider = new(Player.position.X, deckY - Player.height);
            if (clearance < BoatMount.KeelBelowDeck && Player.velocity.Y >= 0f &&
                !Collision.SolidCollision(rider, Player.width, Player.height))
                Driver.PlaceRiderOnDeck(deckY);
            Driver.Stop();
            WaterWake?.Detach();
        }
        else if (OlympusMainlandSea.TryGetRiderWaterline(Player, out float observed))
        {
            MainlandWaterline = observed;
            return true;
        }

        MainlandWaterline = null;
        _arrivalTick = 0;
        float night = OlympusDarkSea.NightAmount();
        Driver.SetHullPose(true, 0f,
            OlympusVoyageBoat.LanternIntensityAt(Player.Center.X, night));
        return false;
    }

    private bool TryFollowMainlandWaterline()
    {
        if (MainlandWaterline is not float previous ||
            Math.Abs(Player.Center.X - _mainlandSafeX) > BoatDriver.BoostSpeed + 24f ||
            Math.Abs(Player.Bottom.Y + BoatMount.DeckHeightAboveWater - previous) > OlympusMainlandSea.SurfaceTolerance)
            return false;

        if (!OlympusMainlandSea.TryFollowSurface(Player, Player.Center.X, previous, out float surface))
        {
            if (!OlympusMainlandSea.TryFollowSurface(Player, _mainlandSafeX, previous, out surface))
                return false;
            Player.position.X = _mainlandSafeX - Player.width * .5f;
            Driver.Stop();
        }

        _mainlandSafeX = Player.Center.X;
        MainlandWaterline = surface;
        return true;
    }

    private Vector2 KeepFeetOnDeck()
    {
        float worldX = Player.Center.X;
        float speed = Player.velocity.X;
        bool onGangway = OnGangway;
        float deckY = onGangway ? OlympusVoyageBoat.GangwayDeckY(worldX) :
            OlympusVoyageBoat.DeckWorldY(worldX, speed, MainlandWaterline);
        float roll = OlympusVoyageBoat.CalmRollAt(worldX, speed);
        float riderRoll = 0f;
        bool airborne = false;
        bool crossing = !onGangway && OlympusDarkSea.At(worldX);
        bool drivingWaves = crossing && IsLocal && !GetInstance<OlympusVoyage>().Leaving(Player);
        float calmDeck = deckY;
        if (crossing)
        {
            calmDeck = OlympusVoyageBoat.CalmDeckWorldY(worldX, speed, MainlandWaterline);
            if (drivingWaves)
            {
                _spoutMotion.ResolveWaterContact(Player, Driver, ref _waveMotion, calmDeck, roll);
                if (!_spoutMotion.Airborne)
                    _waveMotion.Update(Player, Driver, freeToLift: _spoutMotion.Phase == SpoutStage.None);
                deckY = calmDeck + _waveMotion.DeckOffset;
                airborne = BoatAirborne;
                roll += _waveMotion.Pitch;
                riderRoll = _spoutMotion.Roll;
            }
            else if (!IsLocal)
            {
                float waterDeck = deckY;
                _waveMotion.TrackWater(worldX);
                deckY = calmDeck + _waveMotion.DeckOffset;
                // Keep the synchronized trajectory when the rider is above the predicted deck.
                airborne = _spoutMotion.Airborne || (_spoutMotion.Phase == SpoutStage.None &&
                    (Player.Bottom.Y < deckY - 8f ||
                        (Player.Bottom.Y < waterDeck - 4f && Math.Abs(Player.velocity.Y) > 2f)));
                roll += _waveMotion.Pitch;
                _observedSpoutRoll = MathHelper.WrapAngle(_observedSpoutRoll +
                    MathHelper.WrapAngle(_spoutMotion.Roll - _observedSpoutRoll) * .38f);
                _observedSpoutDepth = MathHelper.Lerp(_observedSpoutDepth, _spoutMotion.Depth, .38f);
                riderRoll = _observedSpoutRoll;
            }
        }
        else
            _waveMotion = default;
        uint arrivalAge = unchecked(Main.GameUpdateCount - _arrivalTick);
        if (_arrivalTick != 0 && arrivalAge < 30 && !onGangway)
        {
            float ease = arrivalAge / 30f;
            deckY = MathHelper.SmoothStep((MainlandWaterline ?? OlympusVoyageBoat.DefaultWaterline) + _arrivalDeckOffset, deckY, ease);
            roll = MathHelper.SmoothStep(_arrivalRoll, roll, ease);
        }
        if (!airborne || drivingWaves && !_spoutMotion.Airborne)
        {
            Driver.PlaceRiderOnDeck(deckY);
            if (airborne)
                Player.velocity.Y = _waveMotion.VerticalSpeed;
        }
        float night = OlympusDarkSea.NightAmount();
        if (_spoutMotion.Airborne)
            roll = riderRoll;
        else
        {
            roll += riderRoll;
            if (crossing)
                roll += OlympusWaterspoutBoatMotion.SmallSpoutRoll(OlympusDarkSeaIncidents.Current, worldX);
        }
        Driver.SetHullPose(!onGangway, roll,
            OlympusVoyageBoat.LanternIntensityAt(worldX, night), riderRoll);
        if (_spoutMotion.Airborne || Math.Abs(riderRoll) > .35f)
            return Vector2.Zero;
        return drivingWaves ? _waveMotion.WakeContact(calmDeck, Player.Bottom.Y, roll, Player.direction, speed) : Vector2.One;
    }

    private void LandOnParkedBoat()
    {
        // A rider already on deck follows its vertical motion as the waves rise and fall.
        bool wasOnDeck = _parkedDeckContact == _previousFeet;
        _parkedDeckContact = null;
        if (Player.gravDir != 1f || Player.velocity.Y < 0f || !TryGetParkedBoat(out float x, out _) ||
            !OlympusVoyageBoat.TryGetPlatformY(Player.Bottom.X, x, out float deckY, ParkedWaterline))
            return;

        // Compare both feet positions so descending players can land and walking players can climb the ramp.
        float previousDeck = OlympusVoyageBoat.TryGetPlatformY(_previousFeet.X, x, out float previousY, ParkedWaterline)
            ? previousY : deckY;
        if (!wasOnDeck && (_previousFeet.Y > previousDeck + 3f || Player.Bottom.Y < deckY - 3f))
            return;
        if (!OlympusDarkSeaRuinPlayerCollision.HitsTerrainAtFeet(new Vector2(Player.Bottom.X, deckY), Player.width, Player.height))
        {
            Driver.PlaceRiderOnDeck(deckY);
            _parkedDeckContact = Player.Bottom;
        }
    }
}
