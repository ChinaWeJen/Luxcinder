#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Luxcinder.Common.Systems;
using Luxcinder.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

public sealed class MainMenuFontSystem : ModSystem
{
    internal const int AtlasResolution = 2;
    private const float GlyphScale = 1f / AtlasResolution;
    private static readonly HashSet<Texture2D> AtlasTextures = new();
    private static readonly MenuFont ChineseHeading = new("MainMenuChineseHeading");
    private static readonly MenuFont ChineseBody = new("MainMenuChineseBody");
    private static readonly MenuFont TraditionalHeading = new("MainMenuTraditionalHeading");
    private static readonly MenuFont TraditionalBody = new("MainMenuTraditionalBody");
    private static readonly MenuFont EnglishHeading = new("MainMenuEnglishHeading");
    private static readonly MenuFont EnglishBody = new("MainMenuEnglishBody");
    private static readonly MenuFont JapaneseHeading = new("MainMenuJapaneseHeading");
    private static readonly MenuFont JapaneseBody = new("MainMenuJapaneseBody");
    private ILHook? _glyphHook;

    private static bool IsLuxcinderHome => Main.gameMenu && Main.menuMode == 0 &&
        MenuLoader.CurrentMenu is LuxcinderModMenu;

    private static bool CustomFontEnabled => IsLuxcinderHome && LuxcinderClientConfig.Instance.UseChineseMainMenuFont;

    internal static float PanelTextScale => IsLuxcinderHome ? GetPanelTextScale(LuxcinderClientConfig.Instance.MenuFontSize) : 1f;

    internal static float GetPanelTextScale(MainMenuFontSize size) => size switch
    {
        MainMenuFontSize.Small => 0.90f,
        MainMenuFontSize.Large => 1.50f,
        _ => 1.10f,
    };

    internal static bool UseChineseFont => CustomFontEnabled && LuxcinderLanguageSystem.CultureName == LuxcinderLanguageSystem.SimplifiedChinese;
    internal static bool UseTraditionalFont => CustomFontEnabled && LuxcinderLanguageSystem.CultureName == LuxcinderLanguageSystem.TraditionalChinese;
    internal static bool UseEnglishFont => CustomFontEnabled && LuxcinderLanguageSystem.CultureName == LuxcinderLanguageSystem.English &&
        Language.ActiveCulture?.Name == LuxcinderLanguageSystem.English;
    internal static bool UseJapaneseFont => CustomFontEnabled && LuxcinderLanguageSystem.CultureName == LuxcinderLanguageSystem.Japanese;

    internal static DynamicSpriteFont Heading => SelectHeading(FontAssets.DeathText.Value);
    internal static DynamicSpriteFont Body => SelectBody(FontAssets.MouseText.Value);

    internal static bool IsCustom(DynamicSpriteFont font) => ChineseHeading.Owns(font) || ChineseBody.Owns(font)
        || TraditionalHeading.Owns(font) || TraditionalBody.Owns(font)
        || EnglishHeading.Owns(font) || EnglishBody.Owns(font) || JapaneseHeading.Owns(font) || JapaneseBody.Owns(font);

    internal static bool IsHdAtlas(Texture2D texture) => AtlasTextures.Contains(texture);

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        MethodInfo draw = typeof(DynamicSpriteFont).GetMethod("InternalDraw", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(DynamicSpriteFont), "InternalDraw");
        _glyphHook = new ILHook(draw, ScaleAtlasGlyphs);
        ChineseHeading.SetMod(Mod);
        ChineseBody.SetMod(Mod);
        TraditionalHeading.SetMod(Mod);
        TraditionalBody.SetMod(Mod);
        EnglishHeading.SetMod(Mod);
        EnglishBody.SetMod(Mod);
        JapaneseHeading.SetMod(Mod);
        JapaneseBody.SetMod(Mod);
    }

    public override void OnModLoad() => Main.OnPreDraw += InstallNativeHook;

    public override void OnModUnload()
    {
        Main.OnPreDraw -= InstallNativeHook;
        IL_Main.DrawMenu -= ReplaceHomeFont;
        _glyphHook?.Dispose();
        _glyphHook = null;
        ChineseHeading.Clear();
        ChineseBody.Clear();
        TraditionalHeading.Clear();
        TraditionalBody.Clear();
        EnglishHeading.Clear();
        EnglishBody.Clear();
        JapaneseHeading.Clear();
        JapaneseBody.Clear();
        AtlasTextures.Clear();
    }

    private void InstallNativeHook(GameTime _)
    {
        if (!Program.LoadedEverything || !Main.gameMenu || Main.menuMode != 0)
            return;

        Main.OnPreDraw -= InstallNativeHook;
        try
        {
            IL_Main.DrawMenu += ReplaceHomeFont;
        }
        catch (Exception error)
        {
            Mod.Logger.Warn("Could not load custom fonts for the native home menu entries.", error);
        }
    }

    private static DynamicSpriteFont SelectHeading(DynamicSpriteFont fallback) =>
        UseTraditionalFont ? TraditionalHeading.WithFallback(fallback)
            : UseChineseFont ? ChineseHeading.WithFallback(fallback) : UseEnglishFont ? EnglishHeading.WithFallback(fallback)
            : UseJapaneseFont ? JapaneseHeading.WithFallback(fallback) : fallback;

    private static DynamicSpriteFont SelectBody(DynamicSpriteFont fallback) =>
        UseTraditionalFont ? TraditionalBody.WithFallback(fallback)
            : UseChineseFont ? ChineseBody.WithFallback(fallback) : UseEnglishFont ? EnglishBody.WithFallback(fallback)
            : UseJapaneseFont ? JapaneseBody.WithFallback(fallback) : fallback;

    private static void ScaleAtlasGlyphs(ILContext il)
    {
        var cursor = new ILCursor(il);
        cursor.GotoNext(MoveType.Before, i => i.MatchCallvirt<SpriteBatch>(nameof(SpriteBatch.Draw)));
        // Preserve native advances and hitboxes while sampling the packed glyph at full resolution.
        cursor.Remove();
        cursor.EmitDelegate<GlyphDraw>(DrawGlyph);
    }

    private delegate void GlyphDraw(SpriteBatch batch, Texture2D texture, Vector2 position, Rectangle? source,
        Color color, float rotation, Vector2 origin, Vector2 scale, SpriteEffects effects, float depth);

    private static void DrawGlyph(SpriteBatch batch, Texture2D texture, Vector2 position, Rectangle? source,
        Color color, float rotation, Vector2 origin, Vector2 scale, SpriteEffects effects, float depth)
    {
        if (IsHdAtlas(texture))
            scale *= GlyphScale;
        batch.Draw(texture, position, source, color, rotation, origin, scale, effects, depth);
    }

    private void ReplaceHomeFont(ILContext il)
    {
        var cursor = new ILCursor(il);
        bool replacedHeading = false;
        while (cursor.TryGotoNext(MoveType.After,
            i => i.MatchLdsfld(typeof(FontAssets), nameof(FontAssets.DeathText)) ||
                 i.MatchLdsfld(typeof(FontAssets), nameof(FontAssets.MouseText)),
            i => i.MatchCallvirt(typeof(Asset<DynamicSpriteFont>), "get_Value")))
        {
            bool heading = cursor.Prev.Previous.MatchLdsfld(typeof(FontAssets), nameof(FontAssets.DeathText));
            cursor.EmitDelegate<Func<DynamicSpriteFont, DynamicSpriteFont>>(heading ? SelectHeading : SelectBody);
            replacedHeading |= heading;
        }
        if (!replacedHeading)
            Mod.Logger.Warn("Could not locate the native home menu font.");
    }

    private sealed class MenuFont(string name)
    {
        private Mod? _mod;
        private Asset<Texture2D>? _texture;
        private float[][]? _glyphs;
        private DynamicSpriteFont? _fallback;
        private DynamicSpriteFont? _font;

        public void SetMod(Mod mod) => _mod = mod;

        private void Load(Mod mod)
        {
            string path = $"Assets/Textures/Font/{name}";
            _glyphs = JsonSerializer.Deserialize<float[][]>(mod.GetFileBytes(path + ".json"))
                ?? throw new InvalidOperationException($"Missing glyphs for {name}.");
            _texture = ModContent.Request<Texture2D>($"{mod.Name}/{path}", AssetRequestMode.ImmediateLoad);
            AtlasTextures.Add(_texture.Value);
        }

        public bool Owns(DynamicSpriteFont font) => _font == font;

        public DynamicSpriteFont WithFallback(DynamicSpriteFont fallback)
        {
            if (_font != null && _fallback == fallback)
                return _font;
            if (_texture == null && _mod != null)
                Load(_mod);
            if (_glyphs == null || _texture == null)
                return fallback;

            Texture2D texture = _texture.Value;
            var font = new DynamicSpriteFont(0f, fallback.LineSpacing, fallback.DefaultCharacter);
            var characters = font.SpriteCharacters;
            characters.EnsureCapacity(char.MaxValue + 1);
            // DynamicSpriteFont only sets its internal default glyph when loaded from an XNB.
            for (int code = 0; code <= char.MaxValue; code++)
            {
                char character = (char)code;
                characters[character] = fallback.SpriteCharacters.GetValueOrDefault(character, fallback.DefaultCharacterData);
            }

            foreach (float[] glyph in _glyphs)
            {
                int width = (int)glyph[3];
                characters[(char)glyph[0]] = new DynamicSpriteFont.SpriteCharacterData(texture,
                    new Rectangle((int)glyph[1], (int)glyph[2], width, (int)glyph[4]),
                    new Rectangle((int)glyph[5], (int)glyph[6] + fallback.LineSpacing / 2, (int)(width * GlyphScale), fallback.LineSpacing),
                    new Vector3(0f, glyph[7], 0f));
            }

            _fallback = fallback;
            return _font = font;
        }

        public void Clear()
        {
            _font = null;
            _fallback = null;
            _texture = null;
            _glyphs = null;
            _mod = null;
        }
    }
}
