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
    internal bool CanBoardEquippedBoat()
    {
        if (AtHelm || Player.dead || GetInstance<OlympusVoyage>().Sailing) return false;
        if (IsLocal && _deployedBoatId != null && !IsDeployedItem(Player.miscEquips[OlympusBoatItem.MountSlot]))
            return false;
        if (InVoyageWorld || _parkedBoatX.HasValue) return TryGetEquippedBoardingDeck(out _);
        return SubworldSystem.Current == null || OlympusMainlandSea.TryGetContactWaterline(Player,
            OlympusMainlandSea.GetHullClearanceBelow(Player), out _);
    }

    internal void BoardEquippedBoat()
    {
        if (!OlympusBoatItem.IsEquipped(Player) || !CanBoardEquippedBoat()) return;
        if (InVoyageWorld || _parkedBoatX.HasValue)
        {
            if (TryGetEquippedBoardingDeck(out Vector2 deck))
                BoardAtDeck(deck, BoardingDirection(deck));
            return;
        }

        Player.RemoveAllGrapplingHooks();
        Driver.Stop();
        SetHelm(true);
        if (UpdateMainlandBoat()) KeepFeetOnDeck();
    }

    internal bool TryBoardHarborBoat()
    {
        if (AtHelm || Player.dead || !OlympusIsland.Present || !CanBoardParkedBoat ||
            !TryGetEquippedBoardingDeck(out Vector2 deck))
            return false;
        BoardAtDeck(deck, BoardingDirection(deck));
        return true;
    }

    private int BoardingDirection(Vector2 deck) => OlympusIsland.Present && deck.X == OlympusIsland.MooredBoatX
        ? -1 : _parkedBoatX.HasValue ? _parkedBoatDirection : Player.direction;

    private bool TryGetEquippedBoardingDeck(out Vector2 deck)
    {
        if (!CanBoardParkedBoat)
        {
            deck = default;
            return false;
        }

        if (OlympusIsland.Present && (_parkedBoatX == null || _parkedBoatX == OlympusIsland.MooredBoatX) &&
            (OlympusVoyage.CanSail(Player) ||
            (Math.Abs(Player.Center.X - OlympusIsland.PierWestX) <= 22 * 16f &&
             Math.Abs(Player.Bottom.Y - OlympusIsland.PierDeckY) <= 9 * 16f)))
        {
            float x = OlympusIsland.MooredBoatX;
            deck = ParkedHullPose(x).Deck;
        }
        else if (_boatStowed && !_parkedBoatX.HasValue && OlympusBoatItem.IsEquipped(Player) &&
            OlympusDarkSeaWaterDepth.OpenWater(Player.Center.X, OlympusVoyageBoat.DefaultWaterline + 16f))
        {
            float x = Player.Center.X;
            deck = new Vector2(x, OlympusVoyageBoat.DeckWorldY(x));
            if (Math.Abs(Player.Bottom.Y - deck.Y) > BoardingRange) return false;
        }
        else if (!TryGetBoardingDeck(out deck, out _))
            return false;

        return !OlympusDarkSeaRuinPlayerCollision.HitsStaticTerrain(
            deck - new Vector2(Player.width * .5f, Player.defaultHeight), Player.width, Player.defaultHeight);
    }

    private void BoardAtDeck(Vector2 deck, int direction)
    {
        ClearParkedBoat();
        Player.RemoveAllGrapplingHooks();
        Player.Bottom = deck;
        Player.velocity = Vector2.Zero;
        Player.direction = direction;
        SetHelm(true);
        if (InVoyageWorld || UpdateMainlandBoat()) KeepFeetOnDeck();
    }

    internal bool TryGetParkedBoat(out float x, out int direction)
    {
        if (!AtHelm && _parkedBoatX is float parkedX &&
            (_ejection == null || (_ejection.Pose.Settled && !_ejection.RiderAirborne)))
        {
            x = parkedX;
            direction = _parkedBoatDirection;
            return true;
        }
        x = OlympusIsland.MooredBoatX;
        direction = 1;
        return OlympusIsland.Present && !AtHelm && !_boatStowed && _deployedBoatId == null;
    }

    internal bool TryGetBoardingDeck(out Vector2 deck, out int direction)
    {
        deck = default;
        if (!TryGetParkedBoat(out float x, out direction) || Player.dead)
            return false;

        // The pier dismount point is farther from the moored boat's center than the normal boarding range.
        float range = OlympusIsland.Present && x == OlympusIsland.MooredBoatX
            ? BoardingRange + BoatMount.WalkableDeckHalfWidth : BoardingRange;
        if (Math.Abs(Player.Center.X - x) > range)
            return false;

        deck = ParkedHullPose(x).Deck;
        return Vector2.DistanceSquared(Player.Center, deck) <= range * range;
    }

    internal bool TryGetRightClickBoardingDeck(out Vector2 deck, out int direction) =>
        TryGetBoardingDeck(out deck, out direction) &&
        !OlympusDarkSeaRuinPlayerCollision.HitsStaticTerrain(deck - new Vector2(Player.width * .5f, Player.defaultHeight),
            Player.width, Player.defaultHeight);

    private bool InteractWithBoat()
    {
        if (AtHelm)
        {
            DismountBoat();
            return true;
        }

        if (!CanBoardParkedBoat || !TryGetRightClickBoardingDeck(out Vector2 deck, out int direction) ||
            !BoatMount.Instance.HoveringHull(deck, ParkedHullPose(deck.X).Roll))
            return false;

        BoardAtDeck(deck, direction);
        return true;
    }

    internal void DismountBoat()
    {
        if (_spoutMotion.Phase != SpoutStage.None) return;

        if (!OlympusDarkSeaRuinPlayerCollision.TryFindDismountFeet(Player, out Vector2 feet, out bool ontoRuin))
            return;

        bool crossing = OlympusDarkSea.At(feet.X);
        float parkedX = feet.X;
        if (crossing)
            parkedX = OlympusDarkSeaRuinPlayerCollision.FindParkedBoatX(parkedX, Player.width, MainlandWaterline);

        bool ontoParkedDeck = false;
        if (!ontoRuin && (crossing || OlympusIsland.At(feet.X)) && parkedX == feet.X)
        {
            Vector2 deck = new(parkedX, OlympusVoyageBoat.DeckWorldY(parkedX, waterline: MainlandWaterline));
            if (feet.Y >= deck.Y - 3f &&
                !OlympusDarkSeaRuinPlayerCollision.HitsTerrainAtFeet(deck, Player.width, Player.defaultHeight))
            {
                feet = deck;
                ontoParkedDeck = true;
            }
        }
        if (Afloat)
            Player.velocity = Vector2.Zero;
        bool inVoyageWorld = InVoyageWorld;
        bool parkBoat = inVoyageWorld || SubworldSystem.Current == null && _deployedBoatId != null;
        if (parkBoat)
        {
            float? waterline = inVoyageWorld ? null : MainlandWaterline ?? Player.Bottom.Y + BoatMount.DeckHeightAboveWater;
            ParkBoat(parkedX, Player.direction, waterline);
        }

        // Removing the mount sends player controls, which need the resolved landing position.
        Player.Bottom = feet;
        if (parkBoat)
            SetHelm(false);
        else
            ResetBoat();
        if (ontoRuin)
        {
            Player.fallStart = Player.fallStart2 = (int)(Player.position.Y / 16f);
            _previousFeet = Player.Bottom;
        }
        if (ontoParkedDeck)
            _parkedDeckContact = _previousFeet = Player.Bottom;
    }
}
