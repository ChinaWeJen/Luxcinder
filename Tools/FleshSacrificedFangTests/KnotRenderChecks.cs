using Luxcinder.Common.Systems;
using Luxcinder.Content.World.FangCrimson;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static void RunKnotRendering()
    {
        var boss = StartNest(); Main.netMode = NetmodeID.SinglePlayer;
        Main.mouseRight = false; Main.screenPosition = boss.NPC.Center - new Vector2(800, 700);
        Main.MouseWorld = FangArenaSystem.KnotWorld; Main.GlobalTimeWrappedHourly = 0;
        var input = Main.player[0].GetModPlayer<FangNestInteractionPlayer>(); input.OnEnterWorld();
        var world = new FangNestKnotSystem(); boss.Load();
        Main.spriteBatch = new SpriteBatch(); Utils.Text.Clear(); world.PostDrawInterface(Main.spriteBatch);
        Check(Utils.Text.Count == 1 && Utils.Text[0].text.EndsWith("KnotHint"), "reachable hovered knot has a localized interaction prompt");
        Collision.Blocked = true; Main.spriteBatch = new SpriteBatch(); world.PostDrawTiles();
        Check(Main.spriteBatch.Commands.Count == 0, "a constructed obstruction hides the knot instead of drawing it through solid tiles");
        Collision.Blocked = false;
        Main.UIScale = 1.5f; Main.screenWidth = 800; Main.screenHeight = 600;
        Main.screenPosition = FangArenaSystem.KnotWorld - new Vector2(4f, 200f);
        Utils.Text.Clear(); world.PostDrawInterface(Main.spriteBatch);
        Check(Utils.Text.All(t => t.position.X - t.size.X / 2 >= 0 && t.position.X + t.size.X / 2 <= Main.screenWidth / Main.UIScale
            && t.position.Y >= 0 && t.position.Y + t.size.Y <= Main.screenHeight / Main.UIScale), "entire measured prompt remains on-screen at smaller resolution and increased UI scale");
        Main.UIScale = 1f; Main.screenWidth = 1600; Main.screenHeight = 1200;
        Main.screenPosition = boss.NPC.Center - new Vector2(800, 700);

        int tick = 0;
        void Capture()
        {
            Main.netMode = NetmodeID.SinglePlayer; Main.GlobalTimeWrappedHourly = tick / 60f;
            var batch = Main.spriteBatch = new SpriteBatch(); world.PostDrawTiles();
            Check(batch.Begins == 1 && batch.Ends == 1, "knot world renderer balances its native sprite batch");
            foreach (var c in batch.Commands)
            {
                Check(c.Source is Rectangle r && r.Width == 1 && r.Height == 1, "silk always samples one MagicPixel texel instead of its full native texture");
                Check(c.Size.X <= 64f && c.Size.Y <= 4.1f, "silk and cocoon strokes remain local and cannot cover the screen");
            }
            // World hook receives screen-space positions; put them back in world space for the common export format.
            for (int i = 0; i < batch.Commands.Count; i++)
                batch.Commands[i] = batch.Commands[i] with { Position = batch.Commands[i].Position + Main.screenPosition };
            boss.PreDraw(batch, Vector2.Zero, Color.White);
            CaptureDrawing(boss, "NestActivation", tick, batch);
        }
        Main.mouseRight = true;
        for (; tick < 72; tick++)
        {
            Main.netMode = NetmodeID.SinglePlayer; input.SetControls();
            if (tick % 3 == 0) Capture();
            Tick(boss, NetmodeID.SinglePlayer);
        }
        Check(boss.IsNestAwakening, "captured interaction drives the real boss into awakening");
        Main.mouseRight = false; input.SetControls();
        while (boss.IsNestAwakening && tick < 600)
        {
            if (tick % 3 == 0) Capture(); Tick(boss, NetmodeID.SinglePlayer); tick++;
        }
        Check(!boss.IsNestPassive, "captured scene reaches its combat handoff");
        Utils.Text.Clear(); world.PostDrawInterface(new SpriteBatch());
        Check(Utils.Text.Count == 0, "committed activation removes the interaction prompt");
        for (int t = 0; t < 90; t++, tick++) { if (tick % 3 == 0) Capture(); Tick(boss, NetmodeID.SinglePlayer); }
        boss.Unload(); Main.mouseRight = false;
        Console.WriteLine("PASS native knot rendering: bounded one-texel strokes, balanced batches, localized/UI-scaled hint and complete activation capture");
    }
}
