#nullable enable
using System;
using System.IO;
using System.Text.Json;
using Terraria;

namespace Luxcinder.Content.Menu;

internal sealed class LuxcinderTeamTipsPopupSettings
{
    public bool DisableAutoPopup { get; set; }
    public bool HasSeenAutoPopup { get; set; }

    public static LuxcinderTeamTipsPopupSettings Load()
    {
        try
        {
            string path = GetPath();
            if (!File.Exists(path))
                return new LuxcinderTeamTipsPopupSettings();

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<LuxcinderTeamTipsPopupSettings>(json) ?? new LuxcinderTeamTipsPopupSettings();
        }
        catch
        {
            return new LuxcinderTeamTipsPopupSettings();
        }
    }

    public void Save()
    {
        try
        {
            string path = GetPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch
        {
            // ignore
        }
    }

    private static string GetPath()
        => Path.Combine(Main.SavePath ?? string.Empty, "Luxcinder", "TeamTipsPopup.json");
}

