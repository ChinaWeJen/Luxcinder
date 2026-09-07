#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.UI;

internal sealed class NightmaresNucleusCombatDialogueSystem : ModSystem
{
    private sealed class DialogueLine
    {
        public int NpcWhoAmI;
        public int NpcType;
        public Vector2 WorldAnchor;
        public string Text = string.Empty;
        public int DisplayedCharacters;
        public float TypewriterRemainder;
        public float SoundCooldown;
        public int AgeTicks;
        public int HoldTicks;
        public int FadeOutTicks;
    }

    private const string FrameTexturePath =
        "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Dialogue/NightmareCoreDialogueBox";
    private const float AnchorOffsetY = 24f;
    private const float CharactersPerSecond = 14f;
    private const int HorizontalPadding = 24;
    private const int VerticalPadding = 14;
    private const int MinimumWidth = 180;
    private const int MaximumWidth = 460;
    private const int FadeInTicks = 12;
    private const int HoldAfterTypingTicks = 105;
    private const int FadeOutTicks = 24;

    private static Asset<Texture2D>? _frameAsset;
    private static DialogueLine? _active;
    private static readonly Queue<DialogueLine> PendingLines = new();

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        _frameAsset = ModContent.Request<Texture2D>(FrameTexturePath, AssetRequestMode.ImmediateLoad);
    }

    public override void Unload()
    {
        _frameAsset = null;
        _active = null;
        PendingLines.Clear();
    }

    internal static void Show(NPC npc, string localizationKey, bool interrupt = false)
    {
        if (Main.dedServ || Main.netMode == NetmodeID.Server || npc == null)
            return;

        string text = Language.GetTextValue(localizationKey);
        if (string.IsNullOrWhiteSpace(text) || string.Equals(text, localizationKey, StringComparison.Ordinal))
            return;

        if (!interrupt && _active is { } active
            && active.NpcWhoAmI == npc.whoAmI
            && active.NpcType == npc.type
            && string.Equals(active.Text, text, StringComparison.Ordinal))
        {
            return;
        }

        DialogueLine line = new()
        {
            NpcWhoAmI = npc.whoAmI,
            NpcType = npc.type,
            WorldAnchor = npc.Bottom + new Vector2(0f, AnchorOffsetY),
            Text = text,
        };

        if (interrupt)
        {
            PendingLines.Clear();
            _active = line;
        }
        else if (_active == null)
        {
            _active = line;
        }
        else if (PendingLines.Count < 3)
        {
            PendingLines.Enqueue(line);
        }
    }

    public override void PostUpdateNPCs()
    {
        if (_active == null)
            return;

        NPC? npc = ResolveNpc(_active);
        if (npc != null)
            _active.WorldAnchor = npc.Bottom + new Vector2(0f, AnchorOffsetY);

        _active.AgeTicks++;
        _active.SoundCooldown = Math.Max(0f, _active.SoundCooldown - 1f / 60f);

        if (_active.DisplayedCharacters < _active.Text.Length)
        {
            _active.TypewriterRemainder += CharactersPerSecond / 60f;
            int startIndex = _active.DisplayedCharacters;
            while (_active.TypewriterRemainder >= 1f && _active.DisplayedCharacters < _active.Text.Length)
            {
                _active.TypewriterRemainder -= 1f;
                _active.DisplayedCharacters++;
            }

            int addedCount = _active.DisplayedCharacters - startIndex;
            DialogueTypewriterEngine.Play(
                DialogueTypewriterKind.Boss,
                null,
                _active.Text,
                startIndex,
                addedCount,
                ref _active.SoundCooldown);
            return;
        }

        if (_active.HoldTicks++ < HoldAfterTypingTicks)
            return;

        if (++_active.FadeOutTicks >= FadeOutTicks)
            _active = PendingLines.Count > 0 ? PendingLines.Dequeue() : null;
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (_active == null || _frameAsset == null)
            return;

        float opacity = GetOpacity(_active);
        if (opacity <= 0.001f)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float uiWidth = Main.screenWidth / Main.UIScale;
        float uiHeight = Main.screenHeight / Main.UIScale;
        int maximumWidth = Math.Max(MinimumWidth, Math.Min(MaximumWidth, (int)uiWidth - 24));
        int contentMaximumWidth = maximumWidth - HorizontalPadding * 2;
        string wrappedText = font.CreateWrappedText(_active.Text, contentMaximumWidth);
        Vector2 textSize = font.MeasureString(wrappedText);
        int width = Math.Clamp(
            (int)MathF.Ceiling(textSize.X) + HorizontalPadding * 2,
            MinimumWidth,
            maximumWidth);
        int height = Math.Max(
            _frameAsset.Value.Height,
            (int)MathF.Ceiling(textSize.Y) + VerticalPadding * 2);

        Vector2 anchor = WorldToUi(_active.WorldAnchor);
        int x = (int)MathF.Round(anchor.X - width * 0.5f);
        int y = (int)MathF.Round(anchor.Y);
        x = Math.Clamp(x, 12, Math.Max(12, (int)uiWidth - width - 12));
        y = Math.Clamp(y, 12, Math.Max(12, (int)uiHeight - height - 12));
        Rectangle bounds = new(x, y, width, height);

        UIStretchBoxEffect.Draw(spriteBatch, _frameAsset.Value, bounds, Color.White * opacity);

        int visibleCount = Math.Clamp(_active.DisplayedCharacters, 0, _active.Text.Length);
        string visibleText = _active.Text[..visibleCount];
        string wrappedVisibleText = font.CreateWrappedText(visibleText, contentMaximumWidth);
        TextSnippet[] snippets = ChatManager.ParseMessage(wrappedVisibleText, Color.White * opacity).ToArray();
        ChatManager.ConvertNormalSnippets(snippets);

        Vector2 textPosition = new(bounds.X + HorizontalPadding, bounds.Y + VerticalPadding);
        ChatManager.DrawColorCodedStringShadow(
            spriteBatch, font, snippets, textPosition, Color.Black * (0.8f * opacity),
            0f, Vector2.Zero, Vector2.One, -1f, 1.5f);
        ChatManager.DrawColorCodedString(
            spriteBatch, font, snippets, textPosition, new Color(214, 205, 218) * opacity,
            0f, Vector2.Zero, Vector2.One, out _, -1f);
    }

    private static NPC? ResolveNpc(DialogueLine line)
    {
        if ((uint)line.NpcWhoAmI >= (uint)Main.maxNPCs)
            return null;

        NPC npc = Main.npc[line.NpcWhoAmI];
        return npc.active && npc.type == line.NpcType ? npc : null;
    }

    private static Vector2 WorldToUi(Vector2 worldPosition)
    {
        Vector2 screenPosition = worldPosition - Main.screenPosition;
        Vector2 zoomedPosition = Vector2.Transform(screenPosition, Main.GameViewMatrix.ZoomMatrix);
        return Vector2.Transform(zoomedPosition, Matrix.Invert(Main.UIScaleMatrix));
    }

    private static float GetOpacity(DialogueLine line)
    {
        float fadeIn = UIEasing.SmootherStep(line.AgeTicks / (float)FadeInTicks);
        if (line.FadeOutTicks <= 0)
            return fadeIn;

        return fadeIn * (1f - UIEasing.SmootherStep(line.FadeOutTicks / (float)FadeOutTicks));
    }
}
