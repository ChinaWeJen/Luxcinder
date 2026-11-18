using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using BossNPC = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed partial class AuthoritySkillSystem
{
    private static Asset<Texture2D> _dialogueBar;
    private const string DialogueTexturePath = "Luxcinder/Content/NPCs/Bosses/AquariusMirus/AquariusMirusDialogueBar";

    private static void DrawBossDialogue()
    {
        if (Main.gameMenu || Main.LocalPlayer.dead) return;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.ModNPC is not BossNPC boss || IsActiveForNpc(i)
                || !boss.TryGetHitDialogue(out byte line, out float opacity)) continue;
            DrawDialogueFrame(npc, Language.GetTextValue("Mods.Luxcinder.AuthorityRitual.HitDialogue" + line), opacity);
        }
        if (!IsLocalParticipant || !TryGetBoss(out NPC ritualBoss)) return;
        int remaining = _session.Phase switch
        {
            RitualPhase.Success => RitualSession.SuccessTicks - _session.PhaseTick,
            RitualPhase.Failure => RitualSession.FailureTicks - _session.PhaseTick,
            _ => 12
        };
        float ritualOpacity = MathHelper.Clamp(_session.Tick / 18f, 0f, 1f) * MathHelper.Clamp(remaining / 12f, 0f, 1f);
        DrawDialogueFrame(ritualBoss, Language.GetTextValue("Mods.Luxcinder.AuthorityRitual.Dialogue" + _session.DialogueLine), ritualOpacity);
    }

    private static void DrawDialogueFrame(NPC boss, string text, float opacity)
    {
        _dialogueBar ??= ModContent.Request<Texture2D>(DialogueTexturePath, AssetRequestMode.ImmediateLoad);
        Texture2D texture = _dialogueBar.Value;
        float scale = Main.UIScale;
        AquariusTuning tuning = AquariusTuning.Current;
        float frameScale = scale * Math.Min(1f, tuning.DialogueBarHeight / texture.Height);
        int width = Math.Max((int)MathF.Ceiling(texture.Width * frameScale), (int)MathF.Round(tuning.DialogueBarWidth * scale));
        int height = Math.Max((int)MathF.Ceiling(texture.Height * frameScale), (int)MathF.Round(tuning.DialogueBarHeight * scale));
        Vector2 bottom = ToScreen(boss.Top - new Vector2(0f, tuning.DialogueBarOffsetY));
        Rectangle panel = new((int)MathF.Round(bottom.X - width * 0.5f), (int)MathF.Round(bottom.Y - height), width, height);
        if (panel.Right < 0 || panel.Left > Main.screenWidth || panel.Bottom < 0 || panel.Top > Main.screenHeight) return;

        DrawCenteredDialogueFrame(Main.spriteBatch, texture, panel, frameScale, Color.White * opacity);

        Vector2 textSize = FontAssets.MouseText.Value.MeasureString(text);
        float textScale = Math.Min(0.8f * scale, Math.Min(
            (width - 40f * scale) / Math.Max(1f, textSize.X),
            (height - 16f * scale) / Math.Max(1f, textSize.Y)));
        Utils.DrawBorderString(Main.spriteBatch, text, panel.Center.ToVector2(),
            new Color(225, 235, 255) * opacity, textScale, 0.5f, 0.5f);
    }

    private static void DrawCenteredDialogueFrame(SpriteBatch batch, Texture2D texture, Rectangle destination, float scale, Color color)
    {
        // Only the central 1-2 source pixels stretch on each axis; all surrounding artwork keeps its proportions.
        int centerWidth = texture.Width % 2 == 0 ? 2 : 1;
        int centerHeight = texture.Height % 2 == 0 ? 2 : 1;
        int side = (texture.Width - centerWidth) / 2;
        int cap = (texture.Height - centerHeight) / 2;
        int destSide = (int)MathF.Round(side * scale);
        int destCap = (int)MathF.Round(cap * scale);
        for (int row = 0; row < 3; row++)
        {
            int sy = row == 0 ? 0 : row == 1 ? cap : cap + centerHeight;
            int sh = row == 1 ? centerHeight : cap;
            int dy = row == 0 ? destination.Top : row == 1 ? destination.Top + destCap : destination.Bottom - destCap;
            int dh = row == 1 ? destination.Height - destCap * 2 : destCap;
            for (int column = 0; column < 3; column++)
            {
                int sx = column == 0 ? 0 : column == 1 ? side : side + centerWidth;
                int sw = column == 1 ? centerWidth : side;
                int dx = column == 0 ? destination.Left : column == 1 ? destination.Left + destSide : destination.Right - destSide;
                int dw = column == 1 ? destination.Width - destSide * 2 : destSide;
                if (sw > 0 && sh > 0 && dw > 0 && dh > 0)
                    batch.Draw(texture, new Rectangle(dx, dy, dw, dh), new Rectangle(sx, sy, sw, sh), color);
            }
        }
    }
}
