#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Hjson;
using Terraria;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Common.Systems;

internal sealed class LuxcinderLanguageSystem : ModSystem
{
    private const string PreferenceKey = "Culture";
    private const string GameCulturePreferenceKey = "GameCulture";
    private const string ModDescriptionKey = "Mods.Luxcinder.Menu.ModDescription";
    internal const string English = "en-US";
    internal const string SimplifiedChinese = "zh-Hans";
    internal const string TraditionalChinese = "zh-Hant";
    internal const string Japanese = "ja-JP";
    internal const string FollowGame = "";

    internal static IReadOnlyList<(string Code, string Name)> Languages { get; } = new[]
    {
        (SimplifiedChinese, "简体中文"),
        (TraditionalChinese, "繁體中文"),
        (English, "English"),
        (Japanese, "日本語"),
    };

    private readonly Dictionary<string, string> _overlays = new(StringComparer.Ordinal);
    private static Preferences? _preferences;
    private static Action<LanguageManager, bool>? _reloadLanguage;
    private static FieldInfo? _modInfoName;
    private static FieldInfo? _modInfoDescription;
    private static readonly Dictionary<string, string> GeneratedSignKeys = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> GeneratedChestKeys = new(StringComparer.Ordinal);

    private static string _selection = FollowGame;
    private static string? _lastGameCulture;

    internal static string Selection => GetSelection(_selection, Language.ActiveCulture?.Name, _lastGameCulture);
    internal static string CultureName => Selection == FollowGame ? FromGame(Language.ActiveCulture?.Name) : Selection;
    internal static bool IsChinese(string? culture) => culture is SimplifiedChinese or TraditionalChinese
        or "zh-CN" or "zh-SG" or "zh-TW" or "zh-HK" or "zh-MO";

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        string preferencePath = Path.Combine(Main.SavePath, "LuxcinderLanguage.json");
        _preferences = new Preferences(preferencePath);
        _lastGameCulture = Language.ActiveCulture?.Name;
        if (File.Exists(preferencePath) && _preferences.Load())
        {
            _selection = Normalize(_preferences.Get(PreferenceKey, FollowGame));
            _lastGameCulture = _preferences.Get(GameCulturePreferenceKey, _lastGameCulture);
        }
        _reloadLanguage = typeof(LanguageManager)
            .GetMethod("ReloadLanguage", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<LanguageManager, bool>>();
        foreach (var (code, _) in Languages)
            _overlays.Add(code, ReadLocalization(code));
        On_LanguageManager.LoadActiveCultureTranslationsFromSources += ApplyLanguage;
        LanguageManager.Instance.OnLanguageChanged += OnGameLanguageChanged;
        On_Main.GUIChatDrawInner += DrawGeneratedSign;
        On_Main.DrawMap_FindChestName += DrawMapChestName;
        On_ChestUI.DrawName += DrawGeneratedChestName;

        const BindingFlags instanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        Type? modInfo = typeof(Mod).Assembly.GetType("Terraria.ModLoader.UI.UIModInfo");
        _modInfoName = modInfo?.GetField("_modName", instanceFields);
        _modInfoDescription = modInfo?.GetField("_info", instanceFields);
        On_UIElement.Activate += ActivateModInfo;
    }

    public override void Unload()
    {
        On_LanguageManager.LoadActiveCultureTranslationsFromSources -= ApplyLanguage;
        LanguageManager.Instance.OnLanguageChanged -= OnGameLanguageChanged;
        On_Main.GUIChatDrawInner -= DrawGeneratedSign;
        On_Main.DrawMap_FindChestName -= DrawMapChestName;
        On_ChestUI.DrawName -= DrawGeneratedChestName;
        On_UIElement.Activate -= ActivateModInfo;
        _overlays.Clear();
        GeneratedSignKeys.Clear();
        GeneratedChestKeys.Clear();
        _modInfoName = null;
        _modInfoDescription = null;
        _preferences = null;
        _reloadLanguage = null;
        _selection = FollowGame;
        _lastGameCulture = null;
    }

    internal static void Select(string selection)
    {
        selection = Normalize(selection);
        if (_reloadLanguage == null)
            return;

        GameCulture? gameCulture = selection switch
        {
            SimplifiedChinese or TraditionalChinese => GameCulture.FromCultureName(GameCulture.CultureName.Chinese),
            English => GameCulture.FromCultureName(GameCulture.CultureName.English),
            _ => Language.ActiveCulture,
        };
        if (_selection == selection && gameCulture == Language.ActiveCulture && _lastGameCulture == gameCulture?.Name)
            return;

        _selection = selection;
        _lastGameCulture = gameCulture?.Name;
        if (gameCulture != null && Language.ActiveCulture != gameCulture)
        {
            LanguageManager.Instance.SetLanguage(gameCulture);
            if (!Main.SaveSettings())
                ModContent.GetInstance<LuxcinderLanguageSystem>().Mod.Logger.Warn("Could not save the Terraria language selection.");
        }
        else
        {
            _reloadLanguage(LanguageManager.Instance, true);
        }
        SaveSelection();
    }

    private static void OnGameLanguageChanged(LanguageManager manager)
    {
        if (_selection != Japanese || manager.ActiveCulture?.Name == _lastGameCulture)
            return;

        _selection = FollowGame;
        _lastGameCulture = manager.ActiveCulture?.Name;
        SaveSelection();
    }

    private static void SaveSelection()
    {
        _preferences?.Put(PreferenceKey, _selection);
        _preferences?.Put(GameCulturePreferenceKey, _lastGameCulture);
        if (_preferences?.Save() == false)
            ModContent.GetInstance<LuxcinderLanguageSystem>().Mod.Logger.Warn("Could not save the Luxcinder language selection.");
    }

    private static string Normalize(string? culture) => culture switch
    {
        English or SimplifiedChinese or TraditionalChinese or Japanese => culture,
        _ => FollowGame,
    };

    internal static string GetSelection(string selection, string? gameCulture, string? previousGameCulture) => selection switch
    {
        SimplifiedChinese or TraditionalChinese when IsChinese(gameCulture) => selection,
        English when gameCulture == English => English,
        Japanese when gameCulture == previousGameCulture => Japanese,
        _ => FollowGame,
    };

    private static string FromGame(string? culture) => culture switch
    {
        SimplifiedChinese or "zh-CN" or "zh-SG" => SimplifiedChinese,
        TraditionalChinese or "zh-TW" or "zh-HK" or "zh-MO" => TraditionalChinese,
        Japanese or "ja" => Japanese,
        _ => English,
    };

    private void ApplyLanguage(On_LanguageManager.orig_LoadActiveCultureTranslationsFromSources original, LanguageManager manager)
    {
        original(manager);
        string culture = CultureName;
        string? gameCulture = manager.ActiveCulture?.Name;
        if (Selection == FollowGame && (culture == gameCulture || culture == English))
            return;

        // Replace only Luxcinder values before tML expands references and updates its bound texts.
        manager.LoadLanguageFromFileTextJson(_overlays[English], false);
        if (culture != English)
            manager.LoadLanguageFromFileTextJson(_overlays[culture], false);
    }

    private string ReadLocalization(string culture)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Mod.GetFileNames())
        {
            if (!path.StartsWith("Localization/", StringComparison.Ordinal) ||
                !path.EndsWith(".hjson", StringComparison.OrdinalIgnoreCase))
                continue;

            string name = Path.GetFileNameWithoutExtension(path);
            if (name != culture && !name.StartsWith(culture + "_", StringComparison.Ordinal))
                continue;

            string prefix = name.Length == culture.Length ? "" : name[(culture.Length + 1)..];
            using var reader = new StreamReader(Mod.GetFileStream(path));
            string text = reader.ReadToEnd();
            JsonValue localization;
            try
            {
                localization = HjsonValue.Parse(text);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"Invalid localization file '{path}': {ex.Message}", ex);
            }

            if (localization is not JsonObject root)
                throw new InvalidDataException($"Localization file '{path}' must contain an HJSON object.");

            ReadValues(root, prefix, values);
        }

        // Generated vanilla signs and chests in existing worlds store text in the generator's language.
        foreach (var (key, value) in values)
        {
            if (key is "Luxcinder.ShimmerSluice.ChannelHint" or "Luxcinder.ShimmerSluice.Ledger" or "Luxcinder.ShimmerSluice.LastWatch")
                GeneratedSignKeys.TryAdd(value, "Mods." + key);
            if (key is "Luxcinder.SnowfieldRefuge.HallStock" or "Luxcinder.SnowfieldRefuge.GaugeStock"
                or "Luxcinder.SnowfieldRefuge.BerthStock" or "Luxcinder.SnowfieldRefuge.RepairStock")
                GeneratedChestKeys.TryAdd(value, "Mods." + key);
        }

        return JsonSerializer.Serialize(new Dictionary<string, Dictionary<string, string>> { ["Mods"] = values });
    }

    private static void ActivateModInfo(On_UIElement.orig_Activate original, UIElement element)
    {
        if (_modInfoName?.DeclaringType == element.GetType() &&
            _modInfoName.GetValue(element) is string name && name == "Luxcinder" &&
            Language.Exists(ModDescriptionKey))
        {
            _modInfoDescription?.SetValue(element, Language.GetTextValue(ModDescriptionKey));
        }
        original(element);
    }

    private static void DrawGeneratedSign(On_Main.orig_GUIChatDrawInner original, Main main)
    {
        string text = Main.npcChatText;
        if (Main.LocalPlayer.sign < 0 || Main.editSign || string.IsNullOrEmpty(text) ||
            !GeneratedSignKeys.TryGetValue(text, out string? key))
        {
            original(main);
            return;
        }

        try
        {
            Main.npcChatText = Language.GetTextValue(key);
            original(main);
        }
        finally
        {
            Main.npcChatText = text;
        }
    }

    private static string DrawMapChestName(On_Main.orig_DrawMap_FindChestName original,
        LocalizedText[] names, Tile tile, int tileType, int x, int y) =>
        TranslateChestName(original(names, tile, tileType, x, y));

    private static void DrawGeneratedChestName(On_ChestUI.orig_DrawName original, Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch)
    {
        int index = Main.LocalPlayer.chest;
        Chest? chest = (uint)index < Main.chest.Length ? Main.chest[index] : null;
        string? name = chest?.name;
        if (chest == null || Main.editChest || string.IsNullOrEmpty(name))
        {
            original(spriteBatch);
            return;
        }

        try
        {
            chest.name = TranslateChestName(name);
            original(spriteBatch);
        }
        finally
        {
            chest.name = name;
        }
    }

    private static string TranslateChestName(string name) => name != null && GeneratedChestKeys.TryGetValue(name, out string? key)
        ? Language.GetTextValue(key) : name!;

    private static void ReadValues(JsonObject node, string prefix, Dictionary<string, string> values)
    {
        foreach (var entry in node)
        {
            string key = entry.Key == "$parentVal" ? prefix : prefix.Length == 0 ? entry.Key : prefix + "." + entry.Key;
            if (entry.Value is JsonObject child)
            {
                // Descriptive file suffixes can accompany a fully qualified root.
                ReadValues(child, entry.Key == "Mods" ? "Mods" : key, values);
            }
            else if (entry.Value.JsonType == JsonType.String && key.StartsWith("Mods.Luxcinder.", StringComparison.Ordinal))
            {
                string value = entry.Value.Qs();
                if (value != key)
                    values[key["Mods.".Length..]] = value;
            }
        }
    }
}
