using System;
using System.IO;
using Avalonia.Media.Imaging;
using Luxcinder.Templates;

namespace Luxcinder.Editor.Models;

public sealed class TargetItem
{
    private Bitmap? _icon;
    private DateTime? _iconLastWriteUtc;

    public TargetItem(string id, string? displayName, string? portraitModPath, string? portraitFilePath)
    {
        Id = id;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim();
        PortraitModPath = portraitModPath;
        PortraitFilePath = portraitFilePath;
    }

    public string Id { get; }
    public string DisplayName { get; }

    public string? PortraitModPath { get; }
    public string? PortraitFilePath { get; }

    public Bitmap? Icon
    {
        get
        {
            if (string.IsNullOrWhiteSpace(PortraitFilePath) || !File.Exists(PortraitFilePath))
                return null;

            try
            {
                DateTime last = File.GetLastWriteTimeUtc(PortraitFilePath);
                if (_icon != null && _iconLastWriteUtc == last)
                    return _icon;

                using var fs = File.Open(PortraitFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                _icon = new Bitmap(fs);
                _iconLastWriteUtc = last;
                return _icon;
            }
            catch
            {
                return null;
            }
        }
    }

    public static TargetItem FromTownNpcDef(string repoRoot, string id, string? displayName, string? portraitModPath)
    {
        string? portraitFilePath = TryResolvePortraitFilePath(repoRoot, portraitModPath);

        string authoringPortrait = TownNpcTemplate.GetNpcAuthoringPortraitRepoPngPath(repoRoot, id);
        if (File.Exists(authoringPortrait))
            portraitFilePath = authoringPortrait;

        return new TargetItem(id, displayName, portraitModPath, portraitFilePath);
    }

    private static string? TryResolvePortraitFilePath(string repoRoot, string? portraitModPath)
    {
        if (string.IsNullOrWhiteSpace(portraitModPath))
            return null;

        string p = portraitModPath.Replace('\\', '/').Trim();
        const string modPrefix = "Luxcinder/";
        if (p.StartsWith(modPrefix, StringComparison.OrdinalIgnoreCase))
            p = p[modPrefix.Length..];

        string abs = Path.Combine(repoRoot, p.Replace('/', Path.DirectorySeparatorChar) + ".png");
        return abs;
    }
}

