using System.Diagnostics;
using Luxcinder.Content.Achievements;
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

public sealed partial class OlympusVoyagePlayer : ModPlayer
{
    private const float BoardingRange = 176f;
    private float? _parkedBoatX;
    private int _parkedBoatDirection;
    private float _mainlandSafeX;
    private Vector2 _previousFeet;
    private Vector2? _parkedDeckContact;
    private bool _rightHeld;
    private bool _consumeBoatClick;
    private uint _crossingIncidentSerial;
    private int _crossingWaveMask;
    private OlympusBoatWaveMotion _waveMotion;

    internal bool EastLandingAssigned;
    internal bool AtHelm { get; private set; }
    internal bool Afloat => AtHelm && (InVoyageWorld || MainlandWaterline.HasValue);
    internal bool BoatAirborne => _waveMotion.Airborne || _spoutMotion.Airborne;
    internal float WaterspoutDrawDepth => AtHelm
        ? IsLocal ? _spoutMotion.Depth : _observedSpoutDepth
        : _ejectedPose?.Depth ?? 0f;
    internal float? MainlandWaterline { get; private set; }
    internal BoatWaterWake WaterWake { get; private set; }

    internal bool InVoyageWorld => OlympusDarkSea.At(Player.Center.X) || OlympusIsland.At(Player.Center.X);
    private bool HasBoatAccess => InVoyageWorld || OlympusBoatItem.IsEquipped(Player) ||
        (SubworldSystem.Current == null && (AtHelm && _returningAboard ||
            IsLocal && _deployedBoatId != null && _parkedBoatX.HasValue));
    private bool _returningAboard;
    private bool _achievementHarborApproach;
    internal bool SailingToHarbor => OlympusIsland.Present && AtHelm &&
        (!OlympusIsland.Connected || Player.Center.X >= OlympusIsland.HarborApproachExitX && Player.Center.X <= OlympusIsland.PierWestX + 32f);
    private BoatDriver Driver => Player.GetModPlayer<BoatDriver>();
    private bool IsLocal => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;

    public override void PlayerDisconnect()
    {
        EastLandingAssigned = false;
        ResetBoat();
    }

    public override void OnEnterWorld()
    {
        EastLandingAssigned = false;
        _rightHeld = Main.mouseRight;
        _consumeBoatClick = false;
        _crossingIncidentSerial = 0;
        _crossingWaveMask = 0;
        ResetBoat();
        _needsBoatMooring = _deployedBoatId != null;
        if (IsLocal && OlympusMainWorld.Active)
            GetInstance<OlympusSeaReflectionSystem>().PrepareCoast();
        else if (IsLocal)
            GetInstance<OlympusPassagePreloader>().Prepare();
    }

    public override void UpdateDead()
    {
        _needsBoatMooring = _deployedBoatId != null;
        ResetBoat();
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        if (IsLocal) _needsBoatMooring = _deployedBoatId != null;
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode != NetmodeID.Server || !HasBoatAccess) return;
        var voyage = GetInstance<OlympusVoyage>();
        if (AtHelm)
        {
            voyage.SendHelm(Player, true, toWho);
            if (OlympusDarkSea.At(Player.Center.X) && _spoutMotion.Phase != SpoutStage.None)
                voyage.SendWaterspoutPose(Player, _spoutMotion.Phase, _spoutMotion.Roll, _spoutMotion.Depth, toWho);
        }
        else if (OlympusDarkSea.Active && _receivedEjectedPose is { } pose)
            voyage.SendEjectedBoat(Player, pose, toWho);
    }

    public override void PreUpdate()
    {
        if (IsLocal) UpdateBoatMooring();
        if (!OlympusDarkSea.At(Player.Center.X))
        {
            ResetWaterspoutMotion();
            if (_ejection != null || _ejectedPose.HasValue)
            {
                ResetEjection();
                if (_deployedBoatId == null) ClearParkedBoat();
            }
        }
        if (!HasBoatAccess)
        {
            if (AtHelm || _parkedBoatX.HasValue || Driver.Mounted || WaterWake != null)
                ResetBoat();
            return;
        }

        if (IsLocal)
        {
            _previousFeet = Player.Bottom;
            if (!AtHelm) _parkedHull.Update(Vector2.Zero, 1f / 60f);
            if (OlympusDarkSea.LegacyActive && !AtHelm && !_boatStowed && !_parkedBoatX.HasValue)
                SetHelm(true);
        }
        if (AtHelm && !Player.dead)
            Driver.Board();
    }

#if !LUXCINDER_PRODUCTION
    internal void MoveToDevelopmentView(Vector2 position, bool atHelm)
    {
        ResetBoat();
        Player.RemoveAllGrapplingHooks();
        Player.gravDir = 1f;
        if (Player.mount.Active) Player.mount.Dismount(Player);
        Player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        Player.velocity = Vector2.Zero;
        Player.fallStart = (int)(position.Y / 16f);
        Player.direction = 1;
        if (atHelm)
        {
            SetHelm(true);
            KeepFeetOnDeck();
        }
        else
        {
            // A parked boat keeps the crossing from boarding the diver automatically.
            _parkedBoatX = Player.Center.X;
            _parkedBoatDirection = Player.direction;
        }
    }
#endif

    internal void StartHarborApproach()
    {
        _waveMotion = default;
        ResetWaterspoutMotion();
        Driver.ResetMotion();
        WaterWake = null;
        ClearParkedBoat();
        float approachX = OlympusIsland.HarborApproachX;
        Player.Bottom = new Vector2(approachX, OlympusVoyageBoat.DeckWorldY(approachX));
        Player.velocity = Vector2.Zero;
        Player.direction = 1;
        SetHelm(true);
        KeepFeetOnDeck();
    }

    internal void ExpectAchievementLandfall() => _achievementHarborApproach = true;

    private void FinishAchievementLandfall()
    {
        if (!_achievementHarborApproach || !OlympusIsland.At(Player.Center.X) || Player.wet || Player.velocity.Y != 0f ||
            Collision.TileCollision(Player.position, Vector2.UnitY, Player.width, Player.height).Y >= 1f)
            return;
        _achievementHarborApproach = false;
        LuxAchievementProgress.Grant(Player, AchievementEvent.Landfall);
    }

    private float _arrivalDeckOffset;
    private float _arrivalRoll;
    private uint _arrivalTick;

    internal void ResumePassage(Vector2 surface, int direction, float speed, float deckOffset, float roll,
        float thrust, BoatWaterWake wake, Vector2 previousSurface)
    {
        _returningAboard = !InVoyageWorld && SubworldSystem.Current == null;
        ClearParkedBoat();
        MainlandWaterline = InVoyageWorld ? null : surface.Y;
        _mainlandSafeX = surface.X;
        _arrivalDeckOffset = deckOffset;
        _arrivalRoll = roll;
        _arrivalTick = Main.GameUpdateCount;
        Player.direction = direction;
        Player.Bottom = surface + new Vector2(0f, deckOffset);
        Player.velocity = new Vector2(speed, 0f);
        SetHelm(true);
        Driver.ResumeMotion(speed, thrust);
        WaterWake = wake;
        wake?.Translate(surface - previousSurface);
        KeepFeetOnDeck();
    }

    internal void SetHelm(bool atHelm)
    {
        if (AtHelm == atHelm) return;
        AtHelm = atHelm;
        if (atHelm)
        {
            TrackDeployedBoat();
            _parkedDeckContact = null;
            if (_ejection != null)
                _spoutMotion.DelayRecapture();
            ResetEjection();
            Driver.Board();
        }
        else
        {
            _returningAboard = false;
            MainlandWaterline = null;
            _waveMotion = default;
            ResetWaterspoutMotion();
            Driver.LeaveBoat();
            WaterWake?.Detach();
        }
        if (IsLocal && Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (atHelm && !InVoyageWorld)
                NetMessage.SendData(MessageID.PlayerControls, number: Player.whoAmI);
            GetInstance<OlympusVoyage>().SendHelm(Player, atHelm);
        }
    }

    private void ResetBoat()
    {
        _achievementHarborApproach = false;
        ClearParkedBoat();
        _parkedDeckContact = null;
        MainlandWaterline = null;
        WaterWake = null;
        _arrivalTick = 0;
        ResetEjection();
        SetHelm(false);
        if (Driver.Mounted)
            Driver.LeaveBoat();
    }

    public override void SetControls()
    {
        if (!IsLocal) return;
        bool right = Main.mouseRight || Player.controlUseTile;
        bool canInteract = HasBoatAccess && !GetInstance<OlympusVoyage>().Sailing && !Player.dead &&
            Main.hasFocus && !Main.gamePaused && (!Main.playerInventory || !AtHelm) && !Main.mapFullscreen &&
            !Main.drawingPlayerChat && !Player.mouseInterface && !Player.controlInv && !Player.controlMap &&
            Player.talkNPC < 0;
        UpdateBoatClick(right, canInteract);
        if (_consumeBoatClick)
        {
            Player.controlUseTile = Player.releaseUseTile = false;
            Main.mouseRightRelease = false;
        }
        if (AtHelm)
            Driver.ReadControls();

        if (_ejection is not { RiderAirborne: true } && !GetInstance<OlympusVoyage>().Leaving(Player)) return;
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown =
            Player.controlJump = Player.controlHook = Player.controlMount =
            Player.controlUseItem = Player.controlUseTile = Player.controlThrow = Player.controlMap = false;
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        OlympusDarkSeaLighting.TintPlayer(ref drawInfo);
        if (!AtHelm && _ejectedPose is { } pose && pose.RiderRoll != 0f)
        {
            drawInfo.rotation = pose.RiderRoll;
            drawInfo.rotationOrigin = Player.Size * .5f;
        }
    }
}
