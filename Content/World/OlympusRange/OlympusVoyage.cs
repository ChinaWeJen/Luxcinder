using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using ReLogic.Graphics;
using SubworldLibrary;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using System.Diagnostics;
using System.IO;
using SpoutStage = Luxcinder.Content.World.OlympusRange.OlympusWaterspoutBoatMotion.Stage;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusVoyage : ModSystem
{
    private const string TextRoot = "Mods.Luxcinder.OlympusVoyage.";
    private const int BoundaryCooldownTicks = 240;
    private const float BoundaryContactTolerance = 1f;
    private const float BoundaryRearmDistance = 6 * 16f;
    private enum Destination { Mainland, CrossingFromMainland, CrossingFromOlympus, Olympus }
    private enum VoyagePacket : byte { Depart, RestoreMooring, MooringReady, ArriveFromOlympus, CrossingReady, Helm, WaterspoutPose, EjectedBoat }

    private ModKeybind _sail;
    private long _departure;
    private long _arrival;
    private long _transferAt;
    private long _landedAt;
    private Destination _destination;
    private bool _coveredFrame;
    private int _landingFrames;
    private float? _departureHorizon;
    private float _landingHorizon;
    private long _horizonChangedAt;
    private bool _returnReady;
    private long _returnRequested;
    private int _crossingArrivalAttempts;
    private ulong _boundaryCooldownUntil;
    private bool _mainlandApproachPrepared;
    private bool _avatarCapturePending;
    private bool _avatarPrepared;
    private bool _mainlandBoundaryLatched;
    private readonly Dictionary<string, Vector2> _mainlandMoorings = new(StringComparer.Ordinal);
    private Guid _mainWorld;
    private Vector2 _returnPosition;

    internal bool Sailing => _departure != 0;
    private bool Westbound => _destination is Destination.Mainland or Destination.CrossingFromOlympus;

    public override void ClearWorld() => _mainlandMoorings.Clear();

    public override void Load()
    {
        if (Main.dedServ) return;
        _sail = KeybindLoader.RegisterKeybind(Mod, "OlympusSail", "J");
        On_Main.Draw += DrawVoyage;
        On_Main.DrawPlayers_AfterProjectiles += DrawVoyageBoatEffects;
        On_PlayerDrawLayers.DrawPlayer_TransformDrawData += DrawPlayerAtWaterspoutDepth;
    }

    public override void Unload()
    {
        On_Main.Draw -= DrawVoyage;
        On_Main.DrawPlayers_AfterProjectiles -= DrawVoyageBoatEffects;
        On_PlayerDrawLayers.DrawPlayer_TransformDrawData -= DrawPlayerAtWaterspoutDepth;
        _sail = null;
        Stop();
    }

    internal static bool CanSail(Player player)
    {
        if ((!Main.dedServ && Main.gameMenu) || !player.active || player.dead) return false;
        Point tile = player.Center.ToTileCoordinates();
        if (OlympusIsland.Active)
            return !player.GetModPlayer<OlympusVoyagePlayer>().SailingToHarbor && OlympusIsland.AtHarbor(tile);

        if (!OlympusMainlandSea.IsEastOcean(tile.X))
            return false;

        // A swimmer can already be below the generated surface height at the ocean.
        for (int y = Math.Max(2, (int)(player.Top.Y / 16f)); y <= tile.Y + 10; y++)
        {
            if (!WorldGen.InWorld(tile.X, y, 2))
                break;

            Tile sea = Main.tile[tile.X, y];
            if (sea.HasTile && Main.tileSolid[sea.TileType]) break;
            if (sea.LiquidAmount >= 128 && sea.LiquidType == LiquidID.Water) return true;
        }
        return false;
    }

    internal void CheckInput(Player player)
    {
        if (_sail?.JustPressed != true || Sailing || !player.active || player.dead) return;
        if (OlympusIsland.Active && CanSail(player))
            Begin(Destination.CrossingFromOlympus);
        else if (OlympusMainlandSea.CanUseBoat)
            player.GetModPlayer<OlympusVoyagePlayer>().TryLaunchFromMainland();
    }

#if !LUXCINDER_PRODUCTION
    internal bool BeginDevelopmentCrossing()
    {
        if (Sailing || SubworldSystem.Current != null) return false;
        Begin(Destination.CrossingFromMainland);
        return true;
    }
#endif

    private void Begin(Destination destination, bool crossedBoundary = false)
    {
        Main.mapFullscreen = false;
        _destination = destination;
        _departure = Stopwatch.GetTimestamp();
        _arrival = _transferAt = _landedAt = 0;
        _coveredFrame = false;
        _landingFrames = 0;
        _departureHorizon = null;
        _horizonChangedAt = 0;
        _returnReady = false;
        _returnRequested = 0;
        _crossingArrivalAttempts = 0;
        if (!_avatarPrepared)
            _avatarCapturePending = true;
        if (crossedBoundary)
            _boundaryCooldownUntil = Main.GameUpdateCount + BoundaryCooldownTicks;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu) return;
        Player player = Main.LocalPlayer;
        if (!Sailing)
        {
            if (OlympusVoyagePlayer.InVoyageWorld || OlympusMainlandSea.CanUseBoat)
                OlympusVoyageBoat.UpdateLanternLights(player);

            if (player.active && !player.dead && OlympusIsland.Active &&
                player.GetModPlayer<OlympusVoyagePlayer>().SailingToHarbor &&
                player.Center.X <= OlympusIsland.HarborApproachExitX)
            {
                Begin(Destination.CrossingFromOlympus);
                return;
            }

            if (Main.GameUpdateCount >= _boundaryCooldownUntil && OlympusCrossing.Active && player.active && !player.dead &&
                player.GetModPlayer<OlympusVoyagePlayer>().AtHelm)
            {
                int side = OlympusCrossing.ExitSide(player);
                if (side != 0)
                {
                    Begin(side < 0 ? Destination.Mainland : Destination.Olympus, crossedBoundary: true);
                    return;
                }
            }

            bool inMainland = SubworldSystem.Current == null;
            if (inMainland && player.Right.X < EastBoundary - BoundaryRearmDistance)
                _mainlandBoundaryLatched = false;
            bool approachingMainland = inMainland &&
                !player.GetModPlayer<OlympusVoyagePlayer>().MainlandWaterline.HasValue && CanSail(player);
            if (!approachingMainland)
            {
                _mainlandApproachPrepared = false;
                _avatarCapturePending = false;
                _avatarPrepared = false;
                return;
            }

            if (!_mainlandApproachPrepared)
            {
                _mainlandApproachPrepared = true;
                _avatarCapturePending = true;
            }

            if (!_mainlandBoundaryLatched && AtMainlandBoundary(player))
            {
                _mainlandBoundaryLatched = true;
                Begin(Destination.CrossingFromMainland);
            }
            return;
        }

        if (_arrival != 0)
        {
            if (Stopwatch.GetElapsedTime(_arrival).TotalSeconds >= OlympusVoyageMist.RevealSeconds)
                Stop();
            return;
        }
        if (_transferAt == 0)
        {
            // Submit the switch only after an opaque frame has been drawn.
            if (!_coveredFrame) return;
            if (!CanDepart(player))
            {
                _arrival = Stopwatch.GetTimestamp();
                return;
            }
            _transferAt = Stopwatch.GetTimestamp();
            if (!RequestTransfer(player)) Fail();
            return;
        }

        if (_landedAt == 0 && AtDestination() && player.active && !player.dead)
        {
            if (PrepareLanding(player))
                _landedAt = Stopwatch.GetTimestamp();
            return;
        }
        if (_landedAt == 0 && Stopwatch.GetElapsedTime(_transferAt).TotalSeconds > 25)
            Fail();
        else if (_landingFrames >= 2 && Stopwatch.GetElapsedTime(_transferAt).TotalSeconds >= .55)
            _arrival = Stopwatch.GetTimestamp();
        else if (_landedAt != 0 && Stopwatch.GetElapsedTime(_landedAt).TotalSeconds > 6)
            Fail();
    }

    private bool PrepareLanding(Player player)
    {
        if (_destination == Destination.Olympus)
        {
            player.GetModPlayer<OlympusVoyagePlayer>().StartHarborApproach();
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
            return true;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && Westbound)
        {
            if (_returnReady) return true;
            if (_returnRequested == 0)
            {
                _returnRequested = Stopwatch.GetTimestamp();
                SendVoyage(_destination == Destination.Mainland ? VoyagePacket.RestoreMooring : VoyagePacket.ArriveFromOlympus);
                return false;
            }
            double waiting = Stopwatch.GetElapsedTime(_returnRequested).TotalSeconds;
            if (_destination == Destination.CrossingFromOlympus && waiting >= 1 && _crossingArrivalAttempts < 2)
            {
                _crossingArrivalAttempts++;
                _returnRequested = Stopwatch.GetTimestamp();
                SendVoyage(VoyagePacket.ArriveFromOlympus);
                return false;
            }
            if (waiting < 3) return false;
            ShowUnavailable();
            return true;
        }

        if (_destination == Destination.CrossingFromOlympus)
            MoveToMooring(player, OlympusCrossing.EastBoatPosition(player));
        else if (_destination == Destination.Mainland && Main.ActiveWorldFileData.UniqueId == _mainWorld &&
            !Collision.SolidCollision(_returnPosition, player.width, player.height))
            MoveToMooring(player, _returnPosition);
        return true;
    }

    private bool CanDepart(Player player) => player.active && !player.dead && (_destination switch
    {
        Destination.Mainland or Destination.Olympus => OlympusCrossing.Active,
        Destination.CrossingFromMainland => SubworldSystem.Current == null,
        _ => CanSail(player) || OlympusIsland.Active && player.GetModPlayer<OlympusVoyagePlayer>().SailingToHarbor
    });

    // Match both clamps in Player.BordersMovement and the normal player update.
    private static float PlayerEdgePadding => Math.Max(640f, Lighting.OffScreenTiles * 16f);
    internal static float EastBoundary => Main.rightWorld - PlayerEdgePadding - 32f;

    private static bool AtMainlandBoundary(Player player) =>
        player.Right.X >= EastBoundary - BoundaryContactTolerance;

    internal static int WorldBoundarySide(Player player)
    {
        float westBoundary = Main.leftWorld + PlayerEdgePadding + 16f;
        if (player.Left.X <= westBoundary + BoundaryContactTolerance)
            return -1;
        return AtMainlandBoundary(player) ? 1 : 0;
    }

    private bool RequestTransfer(Player player)
    {
        switch (_destination)
        {
            case Destination.Mainland:
                SubworldSystem.Exit();
                return true;
            case Destination.Olympus:
                return SubworldSystem.Enter<OlympusIsland>();
            case Destination.CrossingFromOlympus:
                return SubworldSystem.Enter<OlympusCrossing>();
            default:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    SendVoyage(VoyagePacket.Depart);
                    return true;
                }
                _mainWorld = Main.ActiveWorldFileData.UniqueId;
                _returnPosition = player.position;
                return SubworldSystem.Enter<OlympusCrossing>();
        }
    }

    private bool AtDestination() => _destination switch
    {
        Destination.Mainland => SubworldSystem.Current == null,
        Destination.Olympus => OlympusIsland.Active,
        _ => OlympusCrossing.Active
    };

    internal bool Leaving(Player player) => Sailing && _arrival == 0 && player.whoAmI == Main.myPlayer;

    private void Stop()
    {
        if (_destination is Destination.Mainland or Destination.Olympus)
            _boundaryCooldownUntil = Main.GameUpdateCount + BoundaryCooldownTicks;
        _departure = _arrival = _transferAt = _landedAt = 0;
        _returnRequested = 0;
        _crossingArrivalAttempts = 0;
        _landingFrames = 0;
        _departureHorizon = null;
        _horizonChangedAt = 0;
        _coveredFrame = _returnReady = false;
        _mainlandApproachPrepared = false;
        _avatarCapturePending = false;
        _avatarPrepared = false;
        if (!Main.dedServ && Main.LocalPlayer is { active: true } player)
        {
            OlympusVoyagePlayer boat = player.GetModPlayer<OlympusVoyagePlayer>();
            if (!OlympusIsland.Active || !boat.SailingToHarbor)
                player.GetModPlayer<BoatDriver>().ResetMotion();
        }
    }

    private void SendVoyage(VoyagePacket action, int to = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)action);
        packet.Send(to);
    }

    internal void ReceiveVoyage(BinaryReader reader, int whoAmI)
    {
        var action = (VoyagePacket)reader.ReadByte();
        if (action == VoyagePacket.Helm)
        {
            ReceiveHelm(reader, whoAmI);
            return;
        }
        if (action == VoyagePacket.WaterspoutPose)
        {
            ReceiveWaterspoutPose(reader, whoAmI);
            return;
        }
        if (action == VoyagePacket.EjectedBoat)
        {
            ReceiveEjectedBoat(reader, whoAmI);
            return;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            bool ready = action == VoyagePacket.MooringReady && _destination == Destination.Mainland ||
                action == VoyagePacket.CrossingReady && _destination == Destination.CrossingFromOlympus;
            if (ready && _returnRequested != 0 && _arrival == 0 && AtDestination())
                _returnReady = true;
            return;
        }

        if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers ||
            !Main.player[whoAmI].active) return;
        Player player = Main.player[whoAmI];
        if (OlympusCrossing.Active && action == VoyagePacket.ArriveFromOlympus)
        {
            var traveler = player.GetModPlayer<OlympusVoyagePlayer>();
            if (traveler.EastLandingAssigned)
                SendVoyage(VoyagePacket.CrossingReady, whoAmI);
            else if (!player.dead && OlympusCrossing.AtWestBoat(player))
            {
                traveler.EastLandingAssigned = true;
                SendToMooring(player, OlympusCrossing.EastBoatPosition(player));
                SendVoyage(VoyagePacket.CrossingReady, whoAmI);
            }
            return;
        }
        if (SubworldSystem.Current != null) return;
        if (action == VoyagePacket.Depart && CanSail(player) && AtMainlandBoundary(player))
        {
            _mainlandMoorings[player.name] = player.position;
            SubworldSystem.MovePlayerToSubworld<OlympusCrossing>(whoAmI);
        }
        else if (action == VoyagePacket.RestoreMooring)
        {
            if (!player.dead && _mainlandMoorings.Remove(player.name, out Vector2 mooring) &&
                !Collision.SolidCollision(mooring, player.width, player.height))
            {
                SendToMooring(player, mooring);
            }
            SendVoyage(VoyagePacket.MooringReady, whoAmI);
        }
    }

    internal void SendHelm(Player player, bool atHelm, int to = -1, int ignore = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.Helm);
        packet.Write((byte)player.whoAmI);
        packet.Write(atHelm);
        packet.Send(to, ignore);
    }

    private void ReceiveHelm(BinaryReader reader, int whoAmI)
    {
        int rider = reader.ReadByte();
        bool atHelm = reader.ReadBoolean();
        if (Main.netMode == NetmodeID.Server)
            rider = whoAmI;
        if (!OlympusVoyagePlayer.InVoyageWorld || (uint)rider >= Main.maxPlayers ||
            !Main.player[rider].active || (atHelm && Main.player[rider].dead))
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient && rider == Main.myPlayer)
            return;

        Player player = Main.player[rider];
        player.GetModPlayer<OlympusVoyagePlayer>().SetHelm(atHelm);
        if (Main.netMode == NetmodeID.Server)
            SendHelm(player, atHelm, ignore: rider);
    }

    internal void SendWaterspoutPose(Player player, SpoutStage phase, float roll, float depth, int to = -1, int ignore = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.WaterspoutPose);
        packet.Write((byte)player.whoAmI);
        packet.Write((byte)phase);
        packet.Write(roll);
        packet.Write(depth);
        packet.Send(to, ignore);
    }

    private void ReceiveWaterspoutPose(BinaryReader reader, int sender)
    {
        int rider = reader.ReadByte();
        var phase = (SpoutStage)reader.ReadByte();
        float roll = reader.ReadSingle();
        float depth = reader.ReadSingle();
        bool server = Main.netMode == NetmodeID.Server;
        if (server) rider = sender;
        if (!OlympusCrossing.Active || (uint)rider >= Main.maxPlayers || (!server && rider == Main.myPlayer) ||
            phase > SpoutStage.Righting || !(Math.Abs(roll) <= MathHelper.Pi && Math.Abs(depth) <= 1f) ||
            Main.player[rider] is not { active: true, dead: false } player)
            return;

        var voyage = player.GetModPlayer<OlympusVoyagePlayer>();
        if (!voyage.AtHelm) return;
        voyage.ReceiveWaterspoutPose(phase, roll, depth);
        if (server)
            SendWaterspoutPose(player, phase, roll, depth, ignore: rider);
    }

    internal void SendEjectedBoat(Player player, OlympusEjectedBoatPose pose, int to = -1, int ignore = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.EjectedBoat);
        packet.Write((byte)player.whoAmI);
        packet.WriteVector2(pose.Deck);
        packet.Write(pose.HullRoll);
        packet.Write(pose.RiderRoll);
        packet.Write(pose.Depth);
        packet.Write((sbyte)pose.Heading);
        packet.Write(pose.Settled);
        packet.Send(to, ignore);
    }

    private void ReceiveEjectedBoat(BinaryReader reader, int sender)
    {
        int rider = reader.ReadByte();
        Vector2 deck = reader.ReadVector2();
        float hullRoll = reader.ReadSingle();
        float riderRoll = reader.ReadSingle();
        float depth = reader.ReadSingle();
        int heading = reader.ReadSByte();
        bool settled = reader.ReadBoolean();
        bool server = Main.netMode == NetmodeID.Server;
        if (server) rider = sender;
        if (!OlympusCrossing.Active || (uint)rider >= Main.maxPlayers || (!server && rider == Main.myPlayer) ||
            !(deck.X >= Main.leftWorld && deck.X <= Main.rightWorld && deck.Y >= 0f &&
                deck.Y <= OlympusCrossingWaterDepth.SurfaceWorldY + 32f) ||
            !(Math.Abs(hullRoll) <= MathHelper.Pi && Math.Abs(riderRoll) <= MathHelper.Pi && Math.Abs(depth) <= 1f) ||
            heading is not (-1 or 1) || Main.player[rider] is not { active: true, dead: false } player)
            return;

        var voyage = player.GetModPlayer<OlympusVoyagePlayer>();
        if (voyage.AtHelm) return;
        var pose = new OlympusEjectedBoatPose(deck, hullRoll, riderRoll, depth, heading, settled);
        voyage.ReceiveEjectedBoat(pose);
        if (server)
            SendEjectedBoat(player, pose, ignore: rider);
    }

    private static void SendToMooring(Player player, Vector2 position)
    {
        RemoteClient.CheckSection(player.whoAmI, position);
        MoveToMooring(player, position);
        NetMessage.SendData(MessageID.TeleportEntity, number: 0, number2: player.whoAmI,
            number3: position.X, number4: position.Y, number5: TeleportationStyleID.RodOfDiscord);
    }

    private static void MoveToMooring(Player player, Vector2 position)
    {
        player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(position.Y / 16f);
    }

    private void Fail()
    {
        _arrival = Stopwatch.GetTimestamp();
        ShowUnavailable();
    }

    private static void ShowUnavailable()
    {
        if (!OlympusCrossing.Active)
            Main.NewText(Language.GetTextValue(TextRoot + "Unavailable"), Color.LightSkyBlue);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (cursor < 0) return;
        layers.Insert(cursor, new LegacyGameInterfaceLayer("Luxcinder: Olympus Passage", () =>
        {
            if (Sailing || OlympusCrossing.Active) return true;
            Player player = Main.LocalPlayer;
            OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
            string caption = null;
            if (traveler.AtHelm)
            {
                string directions = traveler.SailingToHarbor ? "HarborDirections" : "MainlandDirections";
                caption = OlympusCrossing.Text(directions) +
                    "    " + OlympusCrossing.Text("Boost") + "    " + OlympusCrossing.Text("LeaveBoat");
            }
            else if ((OlympusIsland.Active && CanSail(player)) || traveler.TryGetMainlandLaunch(out _))
            {
                var assigned = _sail.GetAssignedKeys();
                caption = assigned.Count == 0
                    ? Language.GetTextValue(TextRoot + "BindKey")
                    : Language.GetTextValue(TextRoot + (OlympusIsland.Active ? "Return" : "MainlandBoard"),
                        string.Join(" / ", assigned));
            }
            if (!traveler.AtHelm && traveler.TryGetBoardingDeck(out _, out _))
            {
                string board = OlympusCrossing.Text("BoardBoat");
                caption = caption == null ? board : caption + "    " + board;
            }
            if (caption != null)
                DrawCaption(caption, new Vector2(Main.screenWidth, Main.screenHeight) / Main.UIScale, .82f);
            return true;
        }, InterfaceScaleType.UI));
    }

    private void DrawVoyage(On_Main.orig_Draw orig, Main game, GameTime time)
    {
        if (_avatarCapturePending && !Main.gameMenu)
        {
            SubworldStarflightSystem starflight = ModContent.GetInstance<SubworldStarflightSystem>();
            starflight.ResetDepartureAvatar();
            starflight.CaptureAvatar(fullbright: true);
            OlympusVoyageScene.PrepareTextures();
            _avatarCapturePending = false;
            _avatarPrepared = true;
        }

        orig(game, time);
        if (Main.gameMenu && (!_coveredFrame || _transferAt == 0 || Main.menuMode == 0))
        {
            if (Sailing) Stop();
            return;
        }
        if (!Sailing) return;

        var viewport = Main.instance.GraphicsDevice.Viewport;
        Rectangle screen = new(0, 0, viewport.Width, viewport.Height);

        if (!Main.gameMenu)
        {
            _departureHorizon ??= FindSeaHorizon(screen) ?? OlympusVoyageMist.DefaultHorizon;
            if (_landedAt != 0 && _arrival == 0)
            {
                _landingFrames = LandingInView(screen) ? _landingFrames + 1 : 0;
                if (_landingFrames > 0 && _horizonChangedAt == 0)
                {
                    _landingHorizon = FindSeaHorizon(screen) ?? _departureHorizon.Value;
                    _horizonChangedAt = Stopwatch.GetTimestamp();
                }
            }
        }

        double seconds = Stopwatch.GetElapsedTime(_departure).TotalSeconds;
        double? reveal = _arrival == 0 ? null : Stopwatch.GetElapsedTime(_arrival).TotalSeconds;
        float coverage = OlympusVoyageMist.Coverage(seconds, reveal);
        float horizon = _departureHorizon ?? OlympusVoyageMist.DefaultHorizon;
        if (_horizonChangedAt != 0)
            horizon = MathHelper.SmoothStep(horizon, _landingHorizon,
                (float)(Stopwatch.GetElapsedTime(_horizonChangedAt).TotalSeconds / .46));
        OlympusVoyageScene.Draw(Main.spriteBatch, TextureAssets.MagicPixel.Value, screen,
            (float)seconds, Westbound, horizon, coverage, VoyageBoatAnchor(screen),
            ModContent.GetInstance<SubworldStarflightSystem>());
        if (coverage >= 1f && !screen.IsEmpty)
            _coveredFrame = true;
    }

    private static void DrawVoyageBoatEffects(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main game)
    {
        bool draw = !Main.gameMenu && !Main.mapFullscreen;
        if (draw && OlympusCrossing.Active)
            GetInstance<OlympusCrossingRain>().DrawSeaBeforePlayers(Main.spriteBatch);
        if (draw && (OlympusVoyagePlayer.InVoyageWorld || OlympusMainlandSea.CanUseBoat))
            OlympusVoyageBoat.DrawWorldEffects(Main.spriteBatch, TextureAssets.MagicPixel.Value);
        orig(game);
    }

    private static void DrawPlayerAtWaterspoutDepth(On_PlayerDrawLayers.orig_DrawPlayer_TransformDrawData orig,
        ref PlayerDrawSet drawInfo)
    {
        orig(ref drawInfo);
        if (!OlympusCrossing.Active) return;
        float depth = drawInfo.drawPlayer.GetModPlayer<OlympusVoyagePlayer>().WaterspoutDrawDepth;
        if (depth == 0f) return;

        PlayerDrawLayers.DrawPlayer_ScaleDrawData(ref drawInfo, OlympusWaterspoutBoatMotion.ScaleAtDepth(depth));
        float opacity = OlympusWaterspoutBoatMotion.OpacityAtDepth(depth);
        if (opacity >= 1f) return;

        for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
        {
            DrawData draw = drawInfo.DrawDataCache[i];
            draw.color *= opacity;
            drawInfo.DrawDataCache[i] = draw;
        }
    }

    private float VoyageBoatAnchor(Rectangle screen)
    {
        float departureAnchor = Westbound ? .32f : .68f;
        if (_landedAt == 0 || _horizonChangedAt == 0 || !LandingInView(screen) || screen.Width <= 0)
            return departureAnchor;

        Vector2 playerScreen = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix);
        float destinationAnchor = Math.Clamp(playerScreen.X / screen.Width, .08f, .92f);
        float blend = (float)(Stopwatch.GetElapsedTime(_horizonChangedAt).TotalSeconds / .46);
        return MathHelper.SmoothStep(departureAnchor, destinationAnchor, blend);
    }

    private static float? FindSeaHorizon(Rectangle screen)
    {
        if (screen.Height <= 0) return null;
        Player player = Main.LocalPlayer;
        int? water = OlympusCrossing.Active ? OlympusCrossing.WaterY
            : OlympusIsland.Active ? OlympusIsland.SeaLevel
            : NearbyWaterSurface(player.Center.ToTileCoordinates());
        if (water is not int waterY) return null;
        Vector2 surface = new(player.Center.X, waterY * 16f);
        float y = Vector2.Transform(surface - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix).Y;
        return Math.Clamp(y / screen.Height, .32f, .76f);
    }

    private static int? NearbyWaterSurface(Point player)
    {
        ReadOnlySpan<int> offsets = [0, -5, 5, -12, 12];
        foreach (int offset in offsets)
        {
            int x = player.X + offset;
            for (int y = player.Y - 8; y <= player.Y + 14; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                Tile tile = Main.tile[x, y];
                if (tile.LiquidType == LiquidID.Water && tile.LiquidAmount >= 128 &&
                    Main.tile[x, y - 1].LiquidAmount < 128 && Main.tile[x, y + 1].LiquidAmount >= 128)
                    return y;
            }
        }
        return null;
    }

    private static bool LandingInView(Rectangle screen)
    {
        Player player = Main.LocalPlayer;
        Vector2 camera = Main.screenPosition;
        Vector2 position = player.Center - camera;
        if (!player.active || player.dead || !screen.Contains((int)position.X, (int)position.Y))
            return false;
        if (Main.netMode != NetmodeID.MultiplayerClient) return true;

        Point topLeft = (camera + new Vector2(8f)).ToTileCoordinates();
        Point bottomRight = (camera + new Vector2(screen.Width - 8, screen.Height - 8)).ToTileCoordinates();
        return Main.sectionManager?.TilesLoaded(
            Math.Clamp(topLeft.X, 0, Main.maxTilesX - 1), Math.Clamp(topLeft.Y, 0, Main.maxTilesY - 1),
            Math.Clamp(bottomRight.X, 0, Main.maxTilesX - 1), Math.Clamp(bottomRight.Y, 0, Main.maxTilesY - 1)) == true;
    }

    private static void DrawCaption(string text, Vector2 view, float opacity)
    {
        var font = FontAssets.MouseText.Value;
        Vector2 origin = new(font.MeasureString(text).X * .5f, 0f);
        Main.spriteBatch.DrawString(font, text, new Vector2(view.X * .5f, view.Y * .78f) + new Vector2(1, 2),
            Color.Black * opacity, 0f, origin, 1f, SpriteEffects.None, 0f);
        Main.spriteBatch.DrawString(font, text, new Vector2(view.X * .5f, view.Y * .78f),
            Color.White * opacity, 0f, origin, 1f, SpriteEffects.None, 0f);
    }
}

public sealed class OlympusVoyagePlayer : ModPlayer
{
    private const float DockingSpeed = 3f;
    private const float BoardingRange = 176f;
    private float? _parkedBoatX;
    private int _parkedBoatDirection;
    private float _mainlandSafeX;
    private Vector2 _previousFeet;
    private bool _rightHeld;
    private bool _consumeBoatClick;
    private uint _crossingIncidentSerial;
    private int _crossingWaveMask;
    private OlympusBoatWaveMotion _waveMotion;
    private OlympusWaterspoutBoatMotion _spoutMotion;
    private SpoutStage _lastSentSpoutStage;
    private float _observedSpoutRoll;
    private float _observedSpoutDepth;
    private OlympusWaterspoutEjection _ejection;
    private OlympusEjectedBoatPose? _ejectedPose;
    private OlympusEjectedBoatPose? _receivedEjectedPose;
    private bool _sentEjectionAtRest;

    internal bool EastLandingAssigned;
    internal bool AtHelm { get; private set; }
    internal bool BoatAirborne => _waveMotion.Airborne || _spoutMotion.Airborne;
    internal float WaterspoutDrawDepth => AtHelm
        ? IsLocal ? _spoutMotion.Depth : _observedSpoutDepth
        : _ejectedPose?.Depth ?? 0f;
    internal float? MainlandWaterline { get; private set; }
    internal BoatWaterWake WaterWake { get; private set; }

    internal static bool InVoyageWorld => OlympusCrossing.Active || OlympusIsland.Active;
    private static bool HasBoatAccess => InVoyageWorld || OlympusMainlandSea.CanUseBoat;
    internal bool SailingToHarbor => OlympusIsland.Active && AtHelm;
    internal bool OnGangway => SailingToHarbor && Player.Center.X >= OlympusIsland.MooredBoatX;
    private BoatDriver Driver => Player.GetModPlayer<BoatDriver>();
    private bool IsLocal => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;

    public override void ProcessTriggers(TriggersSet triggersSet) => GetInstance<OlympusVoyage>().CheckInput(Player);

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
    }

    public override void UpdateDead() => ResetBoat();

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode != NetmodeID.Server || !InVoyageWorld) return;
        var voyage = GetInstance<OlympusVoyage>();
        if (AtHelm)
        {
            voyage.SendHelm(Player, true, toWho);
            if (OlympusCrossing.Active && _spoutMotion.Phase != SpoutStage.None)
                voyage.SendWaterspoutPose(Player, _spoutMotion.Phase, _spoutMotion.Roll, _spoutMotion.Depth, toWho);
        }
        else if (OlympusCrossing.Active && _receivedEjectedPose is { } pose)
            voyage.SendEjectedBoat(Player, pose, toWho);
    }

    public override void PreUpdate()
    {
        if (!OlympusCrossing.Active)
        {
            ResetWaterspoutMotion();
            if (_ejection != null || _ejectedPose.HasValue)
            {
                ResetEjection();
                _parkedBoatX = null;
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
            if (OlympusCrossing.Active && !AtHelm && !_parkedBoatX.HasValue)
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
        _parkedBoatX = null;
        float approachX = OlympusIsland.HarborApproachX;
        Player.Bottom = new Vector2(approachX, OlympusVoyageBoat.DeckWorldY(approachX));
        Player.velocity = Vector2.Zero;
        Player.direction = 1;
        SetHelm(true);
        KeepFeetOnDeck();
    }

    internal void SetHelm(bool atHelm)
    {
        if (AtHelm == atHelm) return;
        AtHelm = atHelm;
        if (atHelm)
        {
            if (_ejection != null)
                _spoutMotion.DelayRecapture();
            ResetEjection();
            Driver.Board();
        }
        else
        {
            _waveMotion = default;
            ResetWaterspoutMotion();
            Driver.LeaveBoat();
            WaterWake?.Detach();
        }
        if (IsLocal && Main.netMode == NetmodeID.MultiplayerClient && InVoyageWorld)
            GetInstance<OlympusVoyage>().SendHelm(Player, atHelm);
    }

    private void ResetBoat()
    {
        _parkedBoatX = null;
        MainlandWaterline = null;
        WaterWake = null;
        ResetEjection();
        SetHelm(false);
        if (Driver.Mounted)
            Driver.LeaveBoat();
    }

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

    internal bool TryGetMainlandLaunch(out Vector2 launch)
    {
        launch = default;
        return !AtHelm && !_parkedBoatX.HasValue && OlympusMainlandSea.TryFindLaunch(Player, out launch);
    }

    internal void TryLaunchFromMainland()
    {
        if (!TryGetMainlandLaunch(out Vector2 launch)) return;

        _mainlandSafeX = launch.X;
        MainlandWaterline = launch.Y;
        Player.Bottom = new Vector2(launch.X, OlympusVoyageBoat.DeckWorldY(launch.X, waterline: launch.Y));
        Player.velocity = Vector2.Zero;
        Player.direction = 1;
        SetHelm(true);
        KeepFeetOnDeck();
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
        return OlympusIsland.Active && (!AtHelm || OnGangway);
    }

    internal bool TryGetBoardingDeck(out Vector2 deck, out int direction)
    {
        deck = default;
        if (!TryGetParkedBoat(out float x, out direction) || Player.dead ||
            Math.Abs(Player.Center.X - x) > BoardingRange)
            return false;
        deck = new Vector2(x, OlympusVoyageBoat.DeckWorldY(x, waterline: MainlandWaterline));
        return Vector2.DistanceSquared(Player.Center, deck) <= BoardingRange * BoardingRange;
    }

    public override void PreUpdateMovement()
    {
        if (Player.dead || !IsLocal) return;
        if (!AtHelm)
        {
            if (OlympusCrossing.Active)
                _ejection?.MoveRider(Player);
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
        if (OlympusCrossing.Active)
        {
            float tileX = Player.Center.X / 16f;
            var incidents = OlympusCrossingIncidents.Current;
            float wind = OlympusCrossing.WindAt(tileX);
            float storm = incidents.StrengthAt(Player.Center.X, OlympusCrossing.StormStrengthAt(tileX));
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
            _waveMotion.PrepareMovement(Player);
        }

        float speedLimit = SailingToHarbor && Player.Center.X >= OlympusIsland.MooredBoatX - BoatDriver.BoostSpeed
            ? DockingSpeed : BoatDriver.BoostSpeed;
        Driver.Drive(speedMultiplier, speedLimit, OlympusCrossing.Active, BoatAirborne, steeringAuthority);
        if (MainlandWaterline is float previousSurface &&
            !OlympusMainlandSea.TryFollowSurface(Player, Player.Center.X + Player.velocity.X, previousSurface, out _))
            Driver.Stop();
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
            if (OlympusCrossing.Active)
                UpdateEjection();
            return;
        }

        if (MainlandWaterline is float previousSurface)
        {
            if (!OlympusMainlandSea.TryFollowSurface(Player, Player.Center.X, previousSurface, out float waterline))
            {
                if (!OlympusMainlandSea.TryFollowSurface(Player, _mainlandSafeX, previousSurface, out waterline))
                {
                    ResetBoat();
                    return;
                }
                Player.position.X = _mainlandSafeX - Player.width * .5f;
                Driver.Stop();
            }
            _mainlandSafeX = Player.Center.X;
            MainlandWaterline = waterline;
        }

        Vector2 contact = KeepFeetOnDeck();
        if (IsLocal)
        {
            if (OlympusCrossing.Active)
                SyncWaterspoutPose();
            if (OnGangway)
                WaterWake?.Detach();
            else
            {
                Vector2 surface = new(Player.Center.X, MainlandWaterline ?? OlympusVoyageBoat.DefaultWaterline);
                (WaterWake ??= new BoatWaterWake()).Update(surface, Main.GameUpdateCount, contact, Driver.Thrust);
            }
        }
        if (IsLocal && SailingToHarbor && Player.Center.X >= OlympusIsland.PierWestX + 16f)
            SetHelm(false);
    }

    private Vector2 KeepFeetOnDeck()
    {
        float worldX = Player.Center.X;
        float speed = Player.velocity.X;
        float deckY = OnGangway ? OlympusVoyageBoat.GangwayDeckY(worldX) :
            OlympusVoyageBoat.DeckWorldY(worldX, speed, MainlandWaterline);
        float roll = OlympusVoyageBoat.CalmRollAt(worldX, speed);
        float riderRoll = 0f;
        bool airborne = false;
        bool crossing = OlympusCrossing.Active;
        bool drivingWaves = crossing && IsLocal && !GetInstance<OlympusVoyage>().Leaving(Player);
        float calmDeck = deckY;
        if (crossing)
        {
            calmDeck = OlympusVoyageBoat.CalmDeckWorldY(worldX, speed, MainlandWaterline);
            if (drivingWaves)
            {
                _spoutMotion.ResolveWaterContact(Player, Driver, ref _waveMotion, calmDeck, roll);
                if (!_spoutMotion.Airborne)
                    _waveMotion.Update(Player, Driver, calmDeck, canTakeOff: _spoutMotion.Phase == SpoutStage.None);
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
        if (!airborne)
            Driver.PlaceRiderOnDeck(deckY);
        float night = OlympusCrossing.NightAmount();
        if (_spoutMotion.Airborne)
            roll = riderRoll;
        else if (airborne)
            roll = MathHelper.Lerp(Driver.Roll, OlympusBoatWaveMotion.AirRoll(Player), .27f);
        else
        {
            roll += riderRoll;
            if (crossing)
                roll += OlympusWaterspoutBoatMotion.SmallSpoutRoll(OlympusCrossingIncidents.Current, worldX);
        }
        Driver.SetHullPose(!OnGangway, OlympusVoyageBoat.HullTint(night), roll,
            OlympusVoyageBoat.LanternIntensityAt(worldX, night), riderRoll);
        if (_spoutMotion.Airborne || Math.Abs(riderRoll) > .35f)
            return Vector2.Zero;
        return drivingWaves ? _waveMotion.WakeContact(calmDeck, Player.Bottom.Y, roll, Player.direction) : Vector2.One;
    }

    private void LandOnParkedBoat()
    {
        if (Player.gravDir != 1f || Player.velocity.Y < 0f || !TryGetParkedBoat(out float x, out _) ||
            !OlympusVoyageBoat.TryGetPlatformY(Player.Bottom.X, x, out float deckY, MainlandWaterline))
            return;

        // Compare both feet positions so descending players can land and walking players can climb the ramp.
        float previousDeck = OlympusVoyageBoat.TryGetPlatformY(_previousFeet.X, x, out float previousY, MainlandWaterline)
            ? previousY : deckY;
        if (_previousFeet.Y > previousDeck + 3f || Player.Bottom.Y < deckY - 3f)
            return;
        if (!Collision.SolidCollision(new Vector2(Player.position.X, deckY - Player.height), Player.width, Player.height))
            Driver.PlaceRiderOnDeck(deckY);
    }

    private bool InteractWithBoat()
    {
        if (AtHelm)
        {
            if (_spoutMotion.Phase != SpoutStage.None)
                return true;
            _parkedBoatX = OnGangway ? OlympusIsland.MooredBoatX : Player.Center.X;
            _parkedBoatDirection = OnGangway ? 1 : Player.direction;
            Player.velocity = Vector2.Zero;
            SetHelm(false);
            return true;
        }

        if (!TryGetBoardingDeck(out Vector2 deck, out int direction) ||
            !BoatMount.Instance.HoveringHull(deck, OlympusVoyageBoat.RollAt(deck.X, 0f)) ||
            Collision.SolidCollision(deck - new Vector2(Player.width * .5f, Player.defaultHeight),
                Player.width, Player.defaultHeight))
            return false;

        _parkedBoatX = null;
        Player.Bottom = deck;
        Player.velocity = Vector2.Zero;
        Player.direction = direction;
        if (MainlandWaterline.HasValue)
            _mainlandSafeX = deck.X;
        SetHelm(true);
        KeepFeetOnDeck();
        return true;
    }

    public override void SetControls()
    {
        if (!IsLocal) return;
        bool right = Main.mouseRight || Player.controlUseTile;
        if (!right)
            _consumeBoatClick = false;
        else if (!_rightHeld && HasBoatAccess && !GetInstance<OlympusVoyage>().Sailing && !Player.dead &&
            Main.hasFocus && !Main.gamePaused && !Main.playerInventory && !Main.mapFullscreen &&
            !Main.drawingPlayerChat && !Player.mouseInterface && !Player.controlInv && !Player.controlMap &&
            Player.talkNPC < 0)
            _consumeBoatClick = InteractWithBoat();
        _rightHeld = right;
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

    public override void PostUpdateEquips()
    {
        if (OlympusCrossing.Active && _ejection is { RiderAirborne: false })
            Player.accFlipper = true;
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (!AtHelm && _ejectedPose is { } pose && pose.RiderRoll != 0f)
        {
            drawInfo.rotation = pose.RiderRoll;
            drawInfo.rotationOrigin = Player.Size * .5f;
        }
    }
}
