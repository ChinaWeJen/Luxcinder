using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private static Asset<Effect> _puzzleEffect;
    internal static void UnloadPuzzles() => _puzzleEffect = null;
    internal string PuzzleHintKey() => IsPhaseTransition ? "Transition"
        : _ritualRetry > 0 ? "Retry" : _lockActive && !_miniResolved ? (_tridentPrimed ? "GuidePrimed" : "Guide")
        : _fenceActive && !_miniResolved ? (_fenceSafeValid ? "Safety" : "NoSpace")
        : _tridentSealActive ? "Trident" : _sideActive ? "Side" : _puzzleFeedback > 0 ? "Solved" : "Observe";
    internal string PuzzleHint()
    {
        string key = PuzzleHintKey();
        string hint = Language.GetTextValue("Mods.Luxcinder.AquariusPuzzle." + key);
        if (key is "Guide" or "GuidePrimed")
            hint = string.Format(hint, Language.GetTextValue("Mods.Luxcinder.AquariusPuzzle.Glyph" + _guideReceiver));
        return hint;
    }
    private void DrawPuzzleMarks(SpriteBatch batch, Vector2 screen)
    {
        if (NPC.ai[3] != 2 || IsPhaseTransition || NPC.life <= 0) return;
        Effect effect = (_puzzleEffect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AquariusPuzzle", AssetRequestMode.ImmediateLoad)).Value;
        batch.End();
        effect.Parameters["MatrixTransform"].SetValue(Main.GameViewMatrix.TransformationMatrix
            * Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1));
        effect.Parameters["uTime"].SetValue((float)Main.GameUpdateCount / 60);
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            for (int slot = 0; slot < 4; slot++)
            {
                Vector2 point = _lockActive ? LockPillarPosition(slot) - new Vector2(0, 44) : LockSource(slot);
                bool receiver = _lockActive && slot == _guideReceiver;
                // Keep identity above the sprite; the separate halo describes the actual receiver hit area.
                if (receiver) Mark(point, 112.2f, 4, slot, 1.15f);
                Mark(point - new Vector2(0, receiver ? 74 : 38), receiver ? 64 : 56, 0, slot, receiver ? 1.15f : .85f);
            }
            if (_fenceActive && _fenceSafeValid && !FenceReturning && FenceRoundTick >= LaserFenceRules.MoveTicks(_fenceFast))
                Mark(_fenceSafePoint, 100, 1, 0, 1.2f);
            if (_tridentSealActive) Mark(_tridentSeal, 160, 2, 0, 1.2f);
            Mark(NPC.Center, 190, 3, _mechanismsSolved, _puzzleFeedback > 0 ? 1.6f : .35f);
        }
        finally
        {
            batch.End(); batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
        void Mark(Vector2 point, float size, float mode, float symbol, float power)
        {
            effect.Parameters["uCenter"].SetValue(point - screen); effect.Parameters["uSize"].SetValue(new Vector2(size));
            effect.Parameters["uMode"].SetValue(mode); effect.Parameters["uSymbol"].SetValue(symbol); effect.Parameters["uPower"].SetValue(power);
            batch.Draw(TextureAssets.MagicPixel.Value, point - screen, new Rectangle(0, 0, 1, 1), Color.White,
                0, new Vector2(.5f), new Vector2(size), SpriteEffects.None, 0);
        }
    }
}

public sealed class AquariusPuzzleHud : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;
    public override void OnModUnload() => AquariusMirus.UnloadPuzzles();
    public override void ModifyInterfaceLayers(System.Collections.Generic.List<Terraria.UI.GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new Terraria.UI.LegacyGameInterfaceLayer("Luxcinder: Aquarius Puzzle Hint", () =>
        {
            if (Main.gameMenu || Main.LocalPlayer.dead || global::Luxcinder.Functions.AuthoritySkill.AuthoritySkillSystem.IsActive) return true;
            AquariusMirus nearest = null; float distance = 2600 * 2600;
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active && Main.npc[i].ModNPC is AquariusMirus boss && boss.NPC.ai[3] == 2)
                {
                    float d = Vector2.DistanceSquared(Main.LocalPlayer.Center, boss.NPC.Center);
                    if (d < distance) { nearest = boss; distance = d; }
                }
            if (nearest != null)
            {
                float uiScale = Math.Max(.5f, Main.UIScale), scale = .85f;
                Vector2 viewport = new(Main.screenWidth / uiScale, Main.screenHeight / uiScale);
                var font = FontAssets.MouseText.Value;
                string[] lines = WrapHint(nearest.PuzzleHint(), Math.Min(760, Math.Max(80, viewport.X - 48)) / scale,
                    value => font.MeasureString(value).X);
                float lineHeight = font.LineSpacing * scale;
                for (int line = 0; line < lines.Length; line++)
                    Utils.DrawBorderString(Main.spriteBatch, lines[line],
                        new Vector2(viewport.X * .5f, viewport.Y * .81f + (line - (lines.Length - 1) * .5f) * lineHeight),
                        new Color(215, 240, 255), scale, .5f, .5f);
            }
            return true;
        }, Terraria.UI.InterfaceScaleType.UI));
    }
    internal static string[] WrapHint(string text, float width, Func<string, float> measure)
    {
        var lines = new System.Collections.Generic.List<string>();
        string line = "";
        foreach (char c in text)
        {
            if (c == '\n') { lines.Add(line.TrimEnd()); line = ""; continue; }
            if (line.Length == 0 && char.IsWhiteSpace(c)) continue;
            if (line.Length > 0 && measure(line + c) > width)
            {
                int space = line.LastIndexOf(' ');
                if (space > 0) { lines.Add(line[..space]); line = line[(space + 1)..]; }
                else { lines.Add(line); line = ""; }
            }
            if (line.Length > 0 || !char.IsWhiteSpace(c)) line += c;
        }
        if (line.Length > 0) lines.Add(line.TrimEnd());
        return lines.ToArray();
    }
}
