using Luxcinder.Configs;
using Luxcinder.Functions.Networking;
using ReLogic.Content;
using ReLogic.Graphics;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using System.Diagnostics;
using System.IO;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusVoyage : ModSystem
{
    private const string TextRoot = "Mods.Luxcinder.OlympusVoyage.";
    private enum Destination { Mainland, CrossingFromMainland, CrossingFromOlympus, Olympus }
    private enum VoyagePacket : byte { Depart, RestoreMooring, MooringReady, ArriveFromOlympus, CrossingReady }

    private ModKeybind _sail;
    private Asset<Effect> _mist;
    private Asset<Effect> _nightFog;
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
        _mist = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/OlympusVoyageMist", AssetRequestMode.ImmediateLoad);
        _nightFog = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusNightSeaFog", AssetRequestMode.ImmediateLoad);
        On_Main.Draw += DrawVoyage;
    }

    public override void Unload()
    {
        On_Main.Draw -= DrawVoyage;
        _sail = null;
        _mist = null;
        _nightFog = null;
        Stop();
    }

    internal static bool CanSail(Player player)
    {
        if ((!Main.dedServ && Main.gameMenu) || !player.active || player.dead) return false;
        Point tile = player.Center.ToTileCoordinates();
        if (OlympusIsland.Active)
            return OlympusIsland.AtHarbor(tile);

        if (SubworldSystem.Current != null || !LuxcinderWorldGenConfig.Instance.EnableOlympusRange ||
            tile.X < Main.maxTilesX - 220 || tile.Y >= Main.worldSurface || !WorldGen.InWorld(tile.X, tile.Y, 12))
            return false;

        // Let the installed world's actual ocean determine the approach height.
        for (int y = tile.Y; y <= tile.Y + 10; y++)
        {
            Tile sea = Main.tile[tile.X, y];
            if (sea.HasTile && Main.tileSolid[sea.TileType]) break;
            if (sea.LiquidAmount >= 128 && sea.LiquidType == LiquidID.Water) return true;
        }
        return false;
    }

    internal void CheckInput(Player player)
    {
        if (_sail?.JustPressed != true || Sailing || !CanSail(player)) return;
        if (OlympusIsland.Active)
        {
            Begin(Destination.CrossingFromOlympus);
            return;
        }

        Begin(Destination.CrossingFromMainland);
    }

    private void Begin(Destination destination)
    {
        Main.mapFullscreen = false;
        _destination = destination;
        _departure = Stopwatch.GetTimestamp();
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu) return;
        Player player = Main.LocalPlayer;
        if (!Sailing)
        {
            if (OlympusCrossing.Active && player.active && !player.dead)
            {
                int side = OlympusCrossing.ExitSide(player);
                if (side != 0)
                    Begin(side < 0 ? Destination.Mainland : Destination.Olympus);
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
        else if (_landingFrames >= 2)
            _arrival = Stopwatch.GetTimestamp();
        else if (_landedAt != 0 && Stopwatch.GetElapsedTime(_landedAt).TotalSeconds > 6)
            Fail();
    }

    private bool PrepareLanding(Player player)
    {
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
        Destination.Mainland => OlympusCrossing.Active && OlympusCrossing.ExitSide(player) < 0,
        Destination.Olympus => OlympusCrossing.Active && OlympusCrossing.ExitSide(player) > 0,
        _ => CanSail(player)
    });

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
        _departure = _arrival = _transferAt = _landedAt = 0;
        _returnRequested = 0;
        _crossingArrivalAttempts = 0;
        _landingFrames = 0;
        _departureHorizon = null;
        _horizonChangedAt = 0;
        _coveredFrame = _returnReady = false;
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
        if (action == VoyagePacket.Depart && CanSail(player))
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
        Main.NewText(Language.GetTextValue(TextRoot + "Unavailable"), Color.LightSkyBlue);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (cursor < 0) return;
        layers.Insert(cursor, new LegacyGameInterfaceLayer("Luxcinder: Olympus Passage", () =>
        {
            if (!Sailing && OlympusCrossing.Active)
            {
                string route = OlympusCrossing.Text("CrossingDirections");
                DrawCaption(route, new Vector2(Main.screenWidth, Main.screenHeight) / Main.UIScale, .82f);
            }
            else if (!Sailing && CanSail(Main.LocalPlayer))
            {
                var assigned = _sail.GetAssignedKeys();
                string caption = assigned.Count == 0
                    ? Language.GetTextValue(TextRoot + "BindKey")
                    : Language.GetTextValue(TextRoot + (OlympusIsland.Active ? "Return" : "Depart"), string.Join(" / ", assigned));
                DrawCaption(caption, new Vector2(Main.screenWidth, Main.screenHeight) / Main.UIScale, .82f);
            }
            return true;
        }, InterfaceScaleType.UI));
    }

    private void DrawVoyage(On_Main.orig_Draw orig, Main game, GameTime time)
    {
        orig(game, time);
        if (Main.gameMenu && (!_coveredFrame || _transferAt == 0 || Main.menuMode == 0))
        {
            if (Sailing) Stop();
            return;
        }
        if (!Sailing && !OlympusCrossing.Active) return;

        var viewport = Main.instance.GraphicsDevice.Viewport;
        Rectangle screen = new(0, 0, viewport.Width, viewport.Height);
        if (!Main.gameMenu && OlympusCrossing.Active)
        {
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            try { Main.LocalPlayer.GetModPlayer<OlympusCrossingWeather>().Draw(Main.spriteBatch); }
            finally { Main.spriteBatch.End(); }
            float fog = OlympusNightSeaFog.Density(Main.moonPhase, Main.dayTime, Main.time);
            OlympusNightSeaFog.Draw(Main.spriteBatch, TextureAssets.MagicPixel.Value, _nightFog.Value, screen,
                Main.screenPosition, Main.GameViewMatrix.TransformationMatrix, Main.GameUpdateCount / 60f, fog);
            OlympusCrossing.DrawBoat(Main.spriteBatch, TextureAssets.MagicPixel.Value);
        }
        if (!Sailing) return;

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
        OlympusVoyageMist.Draw(Main.spriteBatch, TextureAssets.MagicPixel.Value, _mist.Value, screen,
            (float)seconds, Westbound, coverage, reveal.HasValue, horizon, Main.gameMenu);
        if (coverage >= 1f && !screen.IsEmpty)
            _coveredFrame = true;

        if (_transferAt != 0 && !Main.gameMenu)
        {
            float hold = (float)Stopwatch.GetElapsedTime(_transferAt).TotalSeconds;
            float opacity = MathHelper.SmoothStep(0f, 1f, (hold - 1.5f) / .55f) * coverage;
            if (opacity > 0f)
            {
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
                try { DrawCaption(OlympusCrossing.Text("AtSea"), new Vector2(screen.Width, screen.Height) / Main.UIScale, opacity); }
                finally { Main.spriteBatch.End(); }
            }
        }
    }

    internal void DrawLoading()
    {
        if (Main.dedServ || _mist == null || Main.instance?.GraphicsDevice == null) return;
        Viewport viewport = Main.instance.GraphicsDevice.Viewport;
        Rectangle screen = new(0, 0, viewport.Width, viewport.Height);
        float elapsed = _departure == 0
            ? Main.GameUpdateCount / 60f
            : (float)Stopwatch.GetElapsedTime(_departure).TotalSeconds;
        OlympusVoyageMist.Draw(Main.spriteBatch, TextureAssets.MagicPixel.Value, _mist.Value, screen,
            elapsed, Westbound, 1f, revealing: false, fogOnly: true);
    }

    private static float? FindSeaHorizon(Rectangle screen)
    {
        if (screen.Height <= 0) return null;
        Player player = Main.LocalPlayer;
        int? water = OlympusCrossing.Active ? OlympusCrossing.WaterY : NearbyWaterSurface(player.Center.ToTileCoordinates());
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
    internal bool EastLandingAssigned;

    public override void ProcessTriggers(TriggersSet triggersSet) => GetInstance<OlympusVoyage>().CheckInput(Player);
    public override void PlayerDisconnect() => EastLandingAssigned = false;

    public override void PostUpdate()
    {
        if (!OlympusCrossing.Active || Player.dead) return;

        float deckY = OlympusCrossing.BoatDeckWorldY(Player.Center.X);
        Player.position.Y = deckY - Player.height;
        Player.velocity.Y = 0f;
        Player.fallStart = (int)(deckY / 16f);
    }

    public override void SetControls()
    {
        if (OlympusCrossing.Active)
            Player.controlUp = Player.controlDown = Player.controlJump = Player.controlHook = Player.controlMount = false;
        if (!GetInstance<OlympusVoyage>().Leaving(Player)) return;
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown =
            Player.controlJump = Player.controlHook = Player.controlMount =
            Player.controlUseItem = Player.controlUseTile = Player.controlThrow = Player.controlMap = false;
    }
}
