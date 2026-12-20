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
    private OlympusWaterspoutBoatMotion _spoutMotion;
    private SpoutStage _lastSentSpoutStage;
    private float _observedSpoutRoll;
    private float _observedSpoutDepth;
    private OlympusWaterspoutEjection _ejection;
    private OlympusEjectedBoatPose? _ejectedPose;
    private OlympusEjectedBoatPose? _receivedEjectedPose;
    private bool _sentEjectionAtRest;

    private void ResetEjection()
    {
        _ejection = null;
        _ejectedPose = _receivedEjectedPose = null;
        _sentEjectionAtRest = false;
    }

    private void EjectFromBoat()
    {
        Vector2 deck = Player.Bottom;
        _ejection = _spoutMotion.Separate(Player);
        _parkedBoatX = deck.X;
        _parkedBoatDirection = Player.direction;
        SetHelm(false);
        Player.Bottom = deck;
        _ejection.MoveRider(Player);
    }

    internal void ReceiveEjectedBoat(OlympusEjectedBoatPose pose)
    {
        _receivedEjectedPose = pose;
        _ejectedPose ??= pose;
    }

    internal bool TryGetEjectedBoat(out OlympusEjectedBoatPose pose)
    {
        pose = _ejectedPose.GetValueOrDefault();
        return _ejectedPose.HasValue && !AtHelm;
    }

    private void UpdateEjection()
    {
        if (!IsLocal)
        {
            if (_receivedEjectedPose is { } target && _ejectedPose is { } pose)
                _ejectedPose = pose.Follow(target);
            return;
        }
        if (_ejection == null) return;

        _ejection.Update(Player);
        bool first = !_ejectedPose.HasValue;
        var current = _ejection.Pose;
        _ejectedPose = current;
        _parkedBoatX = current.Deck.X;
        if (Main.netMode != NetmodeID.MultiplayerClient || _sentEjectionAtRest ||
            (!first && !_ejection.AtRest && Main.GameUpdateCount % 6 != 0))
            return;
        _sentEjectionAtRest = _ejection.AtRest;
        GetInstance<OlympusVoyage>().SendEjectedBoat(Player, current);
    }

    private void ResetWaterspoutMotion()
    {
        _spoutMotion = default;
        _lastSentSpoutStage = SpoutStage.None;
        _observedSpoutRoll = 0f;
        _observedSpoutDepth = 0f;
    }

    internal void ReceiveWaterspoutPose(SpoutStage phase, float roll, float depth)
    {
        if (_spoutMotion.Phase == SpoutStage.None || phase == SpoutStage.None)
        {
            _observedSpoutRoll = phase == SpoutStage.None ? 0f : roll;
            _observedSpoutDepth = phase == SpoutStage.None ? 0f : depth;
        }
        _spoutMotion.ReceivePose(phase, roll, depth);
    }

    private void SyncWaterspoutPose()
    {
        SpoutStage phase = _spoutMotion.Phase;
        if (Main.netMode != NetmodeID.MultiplayerClient ||
            (phase == _lastSentSpoutStage && (phase == SpoutStage.None || Main.GameUpdateCount % 6 != 0)))
            return;
        _lastSentSpoutStage = phase;
        GetInstance<OlympusVoyage>().SendWaterspoutPose(Player, phase, _spoutMotion.Roll, _spoutMotion.Depth);
    }

    public override void PostUpdateEquips()
    {
        if (OlympusDarkSea.At(Player.Center.X) && _ejection is { RiderAirborne: false })
            Player.accFlipper = true;
    }
}
