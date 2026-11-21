#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Luxcinder.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.UI;

/// <summary>Loads the selected high-resolution typeface while preserving native pixel-font contours.</summary>
public sealed class DialogueFontSystem : ModSystem
{
    private static readonly Dictionary<DialogueFontPreset, DynamicSpriteFont> Fonts = new();
    private static Mod? _mod;
    public const float BodyScale = DialogueTextSizing.BodyScale;
    public const float CaptionScale = DialogueTextSizing.CaptionScale;
    public const float NameScale = DialogueTextSizing.NameScale;
    public const float UiScale = DialogueTextSizing.UiScale;
    public static DialogueFontPreset SelectedPreset => LuxcinderClientConfig.Instance.DialogueFont == DialogueFontPreset.Pixel11px
        ? DialogueFontPreset.Pixel11px : DialogueFontPreset.OrangeFont;
    public static DynamicSpriteFont Font => GetFont(SelectedPreset);
    public static SamplerState TextSampler => SamplerState.LinearClamp;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public sealed class AtlasMetadata
    {
        public int LineSpacing { get; set; }
        public int RasterScale { get; set; }
        public float[][] Glyphs { get; set; } = Array.Empty<float[]>();
    }

    public override void Load()
    {
        _mod = Mod;
        _ = Font;
    }

    internal static DynamicSpriteFont GetFont(DialogueFontPreset preset)
    {
        if (Fonts.TryGetValue(preset, out DynamicSpriteFont? existing))
            return existing;
        if (_mod == null)
            throw new InvalidOperationException("Dialogue fonts are not loaded.");
        string atlasName = preset == DialogueFontPreset.Pixel11px ? "DialoguePixelAtlas" : "DialogueOrangeAtlas";
        AtlasMetadata atlas = JsonSerializer.Deserialize<AtlasMetadata>(
            _mod.GetFileBytes($"Assets/Textures/Font/{atlasName}.json"))
            ?? throw new InvalidOperationException("Dialogue font atlas metadata is missing.");
        if (atlas.RasterScale != DialogueTextSizing.FontRasterScale)
            throw new InvalidOperationException("Dialogue font atlas resolution does not match the text layout scale.");
        Texture2D texture = ModContent.Request<Texture2D>($"Luxcinder/Assets/Textures/Font/{atlasName}",
            AssetRequestMode.ImmediateLoad).Value;
        var font = new DynamicSpriteFont(0f, atlas.LineSpacing, '?');
        DynamicSpriteFont.SpriteCharacterData Glyph(float[] data) => new(texture,
            new Rectangle((int)data[1], (int)data[2], (int)data[3], (int)data[4]),
            new Rectangle((int)data[5], (int)data[6], (int)data[3], atlas.LineSpacing),
            new Vector3(0f, data[7], 0f));
        var fallback = Glyph(atlas.Glyphs.First(glyph => glyph[0] == '?'));
        font.SpriteCharacters.EnsureCapacity(char.MaxValue + 1);
        // DynamicSpriteFont's default glyph setter is internal; map other UTF-16 units to '?'.
        for (int code = 0; code <= char.MaxValue; code++)
            font.SpriteCharacters[(char)code] = fallback;
        foreach (float[] glyph in atlas.Glyphs)
            font.SpriteCharacters[(char)glyph[0]] = Glyph(glyph);
        Fonts[preset] = font;
        return font;
    }

    public override void Unload()
    {
        Fonts.Clear();
        _mod = null;
    }
}
