using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using System;
using System.Collections.Generic;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>Loose PNG contracts keep replacement artwork separate from pursuit and collision rules.</summary>
[Autoload(Side = ModSide.Client)]
public sealed class FangFearArt : ModSystem
{
    internal const string Root = "Luxcinder/Assets/Textures/FangFear/";
    private static Asset<Texture2D> gate, nerve, backdrop;
    internal static Texture2D Gate => gate?.Value;
    internal static Texture2D Nerve => nerve?.Value;
    private static readonly List<(Vector2 point, int age)> ruptures = new();
    internal static void Rupture(Vector2 point) { if (!Main.dedServ) ruptures.Add((point, 0)); }
    public override void Load()
    {
        gate = ModContent.Request<Texture2D>(Root + "BloodGate");
        nerve = ModContent.Request<Texture2D>(Root + "BloodNerve");
        backdrop = ModContent.Request<Texture2D>(Root + "ShaftBackdrop");
        On_Main.DoDraw_WallsTilesNPCs += DrawShaft;
    }
    public override void Unload() { On_Main.DoDraw_WallsTilesNPCs -= DrawShaft; gate = nerve = backdrop = null; ruptures.Clear(); }
    public override void PostUpdateEverything()
    {
        if (!FangFearSystem.Active) { ruptures.Clear(); return; }
        for (int i = ruptures.Count - 1; i >= 0; i--)
            if (ruptures[i].age >= 26) ruptures.RemoveAt(i); else ruptures[i] = (ruptures[i].point, ruptures[i].age + 1);
    }
    private static void DrawShaft(On_Main.orig_DoDraw_WallsTilesNPCs orig, Main self)
    {
        if (!FangFearSystem.Active || backdrop?.IsLoaded != true) { orig(self); return; }
        Texture2D texture = backdrop.Value;
        int fromX = System.Math.Max(FangPursuitRules.ShaftLeft, (int)(Main.screenPosition.X / 16) - 1);
        int toX = System.Math.Min(FangPursuitRules.ShaftLeft + FangPursuitRules.ShaftWidth, (int)((Main.screenPosition.X + Main.screenWidth) / 16) + 2);
        int fromY = System.Math.Max(0, (int)(Main.screenPosition.Y / 16) - 1);
        int toY = System.Math.Min(Main.maxTilesY, (int)((Main.screenPosition.Y + Main.screenHeight) / 16) + 2);
        // Tile-sized patches sample vanilla light: an unlit background stays black,
        // while torches and projectiles illuminate only their local neighbourhood.
        for (int y = fromY; y < toY; y++)
            for (int x = fromX; x < toX; x++)
            {
                int localX = (x - FangPursuitRules.ShaftLeft) * 16;
                int span = FangPursuitRules.ShaftWidth * 16, edge = Math.Min(96, texture.Width / 4 / 16 * 16);
                int sx = texture.Width == span ? localX : localX < edge ? localX : localX >= span - edge
                    ? texture.Width - (span - localX) : edge + (localX - edge) % (texture.Width - edge * 2);
                int sy = y * 16 % texture.Height;
                Rectangle source = new(sx, sy, 16, 16);
                Color light = new(Lighting.GetColor(x, y).ToVector3() * .65f);
                Main.spriteBatch.Draw(texture, new Vector2(x * 16, y * 16) - Main.screenPosition, source, light,
                    0, Vector2.Zero, 1.0f, SpriteEffects.None, 0);
            }
        if (FangFearSystem.Boss is NPC boss)
        {
            Vector2 mouth = boss.Center + new Vector2(0, FangFearEncounter.MouthReach);
            float ceiling = mouth.Y + 12;
            Color silk = new Color(105, 77, 77) * .42f;
            float left = FangPursuitRules.ShaftLeft * 16f, right = left + FangPursuitRules.ShaftWidth * 16;
            for (float x = left; x < right; x += 32)
            {
                Vector2 from = new(x, ceiling + 6), to = new(Math.Min(x + 32, right), ceiling + (x / 32 % 2 < 1 ? -5 : 9));
                Line(Main.spriteBatch, from, to, silk, 1.3f);
                Line(Main.spriteBatch, from + new Vector2(0, -14), to + new Vector2(0, 10), silk * .7f, 1);
            }
            NPC nearest = null;
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.ModNPC is FangBloodGate gate && !gate.Crumbling && npc.Top.Y >= Main.LocalPlayer.Bottom.Y - 8 &&
                    npc.Top.Y < Main.LocalPlayer.Bottom.Y + 600 && (nearest == null || npc.Top.Y < nearest.Top.Y)) nearest = npc;
            if (nearest != null && FangPursuitRules.ControlsMembrane(mouth.Y, nearest.Top.Y))
            {
                Line(Main.spriteBatch, mouth, nearest.Top + new Vector2(-40, 0), new Color(50, 28, 33), 1);
                Line(Main.spriteBatch, mouth, nearest.Top + new Vector2(40, 0), new Color(50, 28, 33), 1);
            }
        }
        foreach (var rupture in ruptures)
        {
            float t = rupture.age / 26f;
            for (int i = 0; i < 7; i++)
            {
                Vector2 direction = new(MathF.Cos(i * MathHelper.TwoPi / 7), MathF.Sin(i * MathHelper.TwoPi / 7));
                Line(Main.spriteBatch, rupture.point + direction * (8 + 18 * t), rupture.point + direction * (15 + 24 * t),
                    new Color(164, 94, 83) * (1 - t), 2);
            }
        }
        DrawBloodVents(fromY, toY);
        orig(self);
    }

    private static void DrawBloodVents(int fromY, int toY)
    {
        if (!FangFearSystem.Running) return;
        for (int row = FangFearTerrain.RowTop(fromY); row < toY; row += FangPursuitRules.GateSpacing)
        {
            Rectangle vent = FangFearTerrain.VentBounds(row);
            if (vent.IsEmpty) continue;
            var phase = FangFearTerrain.VentPhase(row, FangFearSystem.ShiftPixels, FangFearSystem.Clock);
            bool firing = phase == FangFearVentPhase.Firing;
            Color vein = firing ? new Color(246, 92, 112) : phase == FangFearVentPhase.Warning
                ? new Color(234, 156, 91) : new Color(93, 44, 54);

            Vector2 mouth = new(vent.Center.X, vent.Top + 4);
            Line(Main.spriteBatch, new Vector2(vent.Left, vent.Top), mouth + new Vector2(0, 10), vein, 3);
            Line(Main.spriteBatch, mouth + new Vector2(0, 10), new Vector2(vent.Right, vent.Top), vein, 3);
            if (phase == FangFearVentPhase.Resting) continue;

            Rectangle screen = vent;
            screen.Offset(-(int)Main.screenPosition.X, -(int)Main.screenPosition.Y);
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, screen, new Rectangle(0, 0, 1, 1), vein * (firing ? .34f : .10f));
            for (int x = vent.Left; x <= vent.Right; x += vent.Width)
                Line(Main.spriteBatch, new Vector2(x, vent.Top), new Vector2(x, vent.Bottom), vein * .72f, 2);
            int stream = FangFearSystem.Clock * 4 % 44;
            for (int y = vent.Top + stream; y < vent.Bottom - 12; y += 44)
            {
                Vector2 tip = new(vent.Center.X, y + 12);
                Line(Main.spriteBatch, tip + new Vector2(-12, -8), tip, vein, 2);
                Line(Main.spriteBatch, tip + new Vector2(12, -8), tip, vein, 2);
            }
        }
    }

    private static void Line(SpriteBatch batch, Vector2 from, Vector2 to, Color color, float width)
    {
        Vector2 delta = to - from;
        batch.Draw(TextureAssets.MagicPixel.Value, from - Main.screenPosition, new Rectangle(0, 0, 1, 1), color,
            MathF.Atan2(delta.Y, delta.X), Vector2.Zero, new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }
    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (!FangFearSystem.Active) return;
        var state = Main.LocalPlayer.GetModPlayer<FangFearPlayer>();
        string text = Language.GetTextValue("Mods.Luxcinder.FangFear.Hud");
        Utils.DrawBorderString(spriteBatch, text, new Vector2(24, Main.screenHeight - 86), new Color(232, 218, 203), .86f);
        if (state.TearProgress > 0)
            Utils.DrawBorderString(spriteBatch, Language.GetTextValue("Mods.Luxcinder.FangFear.Tearing", (int)(state.TearProgress * 100)),
                new Vector2(24, Main.screenHeight - 56), new Color(230, 183, 115), .84f);
        if (FangFearSystem.Boss?.ModNPC is global::Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang boss && boss.FearWarningTicks > 0)
            Utils.DrawBorderString(spriteBatch, Language.GetTextValue("Mods.Luxcinder.FangFear." + boss.FearWarningKey),
                new Vector2(Main.screenWidth * .5f, 115), new Color(255, 210, 160), 1f, .5f);
        float fade = FangFearSystem.VictoryFade;
        if (fade > 0) spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Rectangle(0, 0, 1, 1), Color.Black * fade);
    }
}

public sealed class FangFearBackgroundWall : GlobalWall
{
    public override void ModifyLight(int i, int j, int type, ref float r, ref float g, ref float b)
    {
        if (!FangFearSystem.Active) return;
        int x = i - FangPursuitRules.ShaftLeft;
        if (x == -1 || x == FangPursuitRules.ShaftWidth)
        {
            r = Math.Max(r, .16f); g = Math.Max(g, .045f); b = Math.Max(b, .055f);
        }
        else if ((uint)x < FangPursuitRules.ShaftWidth && j + 1 < Main.maxTilesY && !Main.tile[i, j].HasTile && Main.tile[i, j + 1].HasTile)
        {
            r = Math.Max(r, .26f); g = Math.Max(g, .085f); b = Math.Max(b, .10f);
        }
    }
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch)
        => !FangFearSystem.Active || i < FangPursuitRules.ShaftLeft || i >= FangPursuitRules.ShaftLeft + FangPursuitRules.ShaftWidth;
}
