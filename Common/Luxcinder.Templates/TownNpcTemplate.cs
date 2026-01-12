#nullable enable
using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Luxcinder.Templates;

public static class TownNpcTemplate
{
    public const int DefVersion = 1;
    public const int TownNpcFrameCount = 25;

    private const string PlaceholderPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+XU6kAAAAASUVORK5CYII=";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed class TownNpcDefFile
    {
        [JsonPropertyName("version")]
        public int Version { get; set; } = DefVersion;

        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("script")]
        public string? Script { get; set; }

        [JsonPropertyName("defaultPortrait")]
        public string? DefaultPortrait { get; set; }

        [JsonPropertyName("alsoToTerraChat")]
        public bool AlsoToTerraChat { get; set; } = false;
    }

    public static bool TryCreateOrUpdate(string repoRoot, string targetId, string displayName, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(repoRoot))
        {
            error = "repoRoot 为空。";
            return false;
        }

        string id = (targetId ?? string.Empty).Trim();
        if (!IsValidCSharpIdentifier(id))
        {
            error = $"TargetId 不合法：{id}（必须是合法 C# 标识符，建议 PascalCase）";
            return false;
        }

        string shown = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim();

        try
        {
            EnsureNpcDef(repoRoot, id, shown, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureNpcScript(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureRuntimePlaceholders(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureGeneratedModNpc(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static void EnsureNpcDef(string repoRoot, string id, string displayName, out string? error)
    {
        error = null;

        string path = Path.Combine(repoRoot, "Assets", "Defs", "NPCs", "TownNPCs", $"{id}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        TownNpcDefFile file;
        if (File.Exists(path))
        {
            file = JsonSerializer.Deserialize<TownNpcDefFile>(File.ReadAllText(path, Encoding.UTF8), JsonOptions) ??
                   new TownNpcDefFile();
        }
        else
        {
            file = new TownNpcDefFile();
        }

        file.Version = DefVersion;
        file.Id = id;
        file.DisplayName = displayName;
        file.Script = $"{id}.luxscript";
        file.DefaultPortrait = GetDefaultPortraitPath(id);

        string json = JsonSerializer.Serialize(file, JsonOptions);
        File.WriteAllText(path, json + Environment.NewLine, new UTF8Encoding(false));
    }

    private static void EnsureNpcScript(string repoRoot, string id, out string? error)
    {
        error = null;

        string abs = Path.Combine(repoRoot, "Assets", "Defs", "NPCs", "TownNPCs", $"{id}.luxscript");
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);

        if (File.Exists(abs))
            return;

        string textId = $"npc.{id}.greeting";
        string script = $$"""
                        npcTalk {
                          say [{{textId}}] "你好，我是 {{id}}。";
                          return;
                        }
                        """;

        File.WriteAllText(abs, script.Replace("\r\n", "\n") + "\n", new UTF8Encoding(false));
    }

    private static void EnsureGeneratedModNpc(string repoRoot, string id, out string? error)
    {
        error = null;

        string dir = Path.Combine(repoRoot, "Generated", "NPCs");
        Directory.CreateDirectory(dir);

        string path = Path.Combine(dir, $"{id}.g.cs");
        File.WriteAllText(path, GenerateModNpcCode(id), new UTF8Encoding(false));
    }

    private static void EnsureRuntimePlaceholders(string repoRoot, string id, out string? error)
    {
        error = null;

        string npcPng = GetNpcTextureRepoPngPath(repoRoot, id);
        string portraitPng = GetNpcPortraitRepoPngPath(repoRoot, id);

        EnsurePlaceholderPng(npcPng);
        EnsurePlaceholderPng(portraitPng);
    }

    private static void EnsurePlaceholderPng(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
            return;

        byte[] bytes = Convert.FromBase64String(PlaceholderPngBase64);
        File.WriteAllBytes(path, bytes);
    }

    private static string GenerateModNpcCode(string id)
    {
        string texture = GetNpcTexturePath(id);

        return $$"""
                 // <auto-generated />
                 #nullable enable
                 using Luxcinder.Content.NPCs.TownNPCs;

                 namespace Luxcinder.Generated.NPCs;

                 public sealed class {{id}} : LuxTownNpcBase
                 {
                     public override string Texture => "{{texture}}";

                     public const string NPCInternalName = "{{id}}";

                     public override string TownNpcId => "{{id}}";
                 }
                 """;
    }

    private static string GetNpcTexturePath(string id) =>
        $"Luxcinder/Assets/Textures/NPCs/TownNPCs/{id}";

    private static string GetDefaultPortraitPath(string id) =>
        $"Luxcinder/Assets/Textures/NPCs/TownNPCs/{id}Portrait";

    public static string GetNpcTextureRepoPngPath(string repoRoot, string id) =>
        Path.Combine(repoRoot, "Assets", "Textures", "NPCs", "TownNPCs", $"{id}.png");

    public static string GetNpcPortraitRepoPngPath(string repoRoot, string id) =>
        Path.Combine(repoRoot, "Assets", "Textures", "NPCs", "TownNPCs", $"{id}Portrait.png");

    private static bool IsValidCSharpIdentifier(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return false;

        return Regex.IsMatch(s, @"^[_\p{L}][_\p{L}\p{Nd}]*$");
    }
}

