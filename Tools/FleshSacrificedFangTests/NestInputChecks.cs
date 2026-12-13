using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Content.World.FangCrimson;
using Terraria;
using Terraria.ID;

namespace Terraria
{
    internal static class Utils
    {
        internal static Point ToPoint(this Vector2 value) => new((int)value.X, (int)value.Y);
        internal static readonly List<(string text, Vector2 position, Vector2 size)> Text = new();
        internal static void DrawBorderString(Microsoft.Xna.Framework.Graphics.SpriteBatch batch, string text, Vector2 position,
            Color color, float scale, float anchorX = 0f) => Text.Add((text, position, Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(text) * scale));
    }
}

internal static partial class RuntimeChecks
{
    private static void RunNestInput()
    {
        var boss = StartNest(); Main.netMode = NetmodeID.SinglePlayer; Main.myPlayer = 0;
        Main.gameMenu = Main.gamePaused = Main.playerInventory = Main.mapFullscreen = Main.drawingPlayerChat = false;
        Main.hasFocus = true; Main.MouseWorld = FangArenaSystem.KnotWorld;
        var input = Main.player[0].GetModPlayer<FangNestInteractionPlayer>();
        Main.mouseRight = true; input.OnEnterWorld(); input.SetControls();
        Check(!input.Pulling, "entering the world with right held cannot accidentally activate the nest");
        Main.mouseRight = false; input.SetControls();
        Main.playerInventory = true; Main.mouseRight = true; input.SetControls();
        Check(!input.Pulling, "inventory interaction cannot latch the world knot");
        Main.playerInventory = false; input.SetControls();
        Check(!input.Pulling, "closing a UI while still holding right requires a fresh press");
        Main.mouseRight = false; input.SetControls();
        Main.player[0].mouseInterface = true; Main.mouseRight = true; input.SetControls();
        Check(!input.Pulling, "hovering a UI cannot activate the knot beneath it");
        Main.player[0].mouseInterface = false; Main.mouseRight = false; input.SetControls();
        Main.mouseRight = true; Main.player[0].controlLeft = Main.player[0].controlJump = true;
        Main.player[0].controlUseTile = Main.player[0].releaseUseTile = true;
        Main.player[0].altFunctionUse = 2; Main.player[0].controlUseItem = true;
        input.SetControls();
        Check(input.Pulling && input.LocalTicks == 1, "fresh press over a reachable knot begins a hold");
        Check(Main.player[0].controlLeft && Main.player[0].controlJump, "knot interaction preserves locomotion controls");
        Check(!Main.player[0].controlUseTile && !Main.player[0].controlUseItem && Main.player[0].altFunctionUse == 0,
            "knot consumes tile use and weapon alternate fire without leaving mouse-interface state behind");
        for (int i = 0; i < 25; i++) { Tick(boss, NetmodeID.SinglePlayer); input.SetControls(); }
        Check(input.Pulling && boss.NestPullProgress > 0f && boss.IsNestDormant, "continuous input renews the lease instead of self-cancelling");
        Main.MouseWorld += new Vector2(80f, 0f);
        input.SetControls();
        Check(input.Pulling, "cursor drift does not break a latched hold");
        Main.MouseWorld = FangArenaSystem.KnotWorld;
        Main.mouseRight = false; input.SetControls(); Tick(boss, NetmodeID.SinglePlayer);
        Check(!input.Pulling && boss.NestPullProgress == 0f, "release clears local and authoritative progress");
        Main.mouseRight = true; input.SetControls(); Main.player[0].Center += new Vector2(300f, 0);
        input.SetControls(); Check(!input.Pulling, "moving outside reach cancels the local hold");
        Main.player[0].Center = FangArenaSystem.KnotWorld; input.SetControls();
        Check(!input.Pulling, "returning within reach while holding right cannot restart a cancelled interaction");
        Main.mouseRight = false; input.SetControls(); Main.mouseRight = true; input.SetControls();
        Main.playerInventory = true; input.SetControls();
        Check(!input.Pulling, "opening inventory interrupts an already active hold");
        Main.playerInventory = false;

        // Exercise the actual client writer against the actual authoritative reader.
        boss = StartNest(); Main.netMode = NetmodeID.MultiplayerClient; Main.mouseRight = false;
        Main.MouseWorld = FangArenaSystem.KnotWorld; input = Main.player[0].GetModPlayer<FangNestInteractionPlayer>(); input.OnEnterWorld();
        int packets = 0;
        Terraria.ModLoader.ModPacket.Sent = bytes =>
        {
            using var stream = new MemoryStream(bytes); using var reader = new BinaryReader(stream);
            Check(reader.ReadByte() == 101, "client writes the assigned nest packet route");
            Main.netMode = NetmodeID.Server; FleshSacrificedFang.ReceiveNestPull(reader, 0); Main.netMode = NetmodeID.MultiplayerClient;
            Check(stream.Position == stream.Length, "client payload exactly matches server reader"); packets++;
        };
        try
        {
            Main.mouseRight = true;
            for (int i = 0; i < FangNestPull.RequiredTicks; i++)
            {
                Main.netMode = NetmodeID.MultiplayerClient; input.SetControls(); Tick(boss, NetmodeID.Server);
            }
            Check(boss.IsNestAwakening && packets == 12, "client heartbeat cadence completes exactly one server-owned awakening");
        }
        finally
        {
            Terraria.ModLoader.ModPacket.Sent = null; Main.mouseRight = false; Main.netMode = NetmodeID.SinglePlayer;
        }
        Console.WriteLine("PASS native input hook: fresh press, UI exclusion, cancellation, preserved movement and client/server payload roundtrip");
    }
}
