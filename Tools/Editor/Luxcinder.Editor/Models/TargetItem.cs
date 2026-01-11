using System;
using System.IO;
using Avalonia.Media.Imaging;
using Luxcinder.Templates.Flow;

namespace Luxcinder.Editor.Models;

public sealed class TargetItem
{
    private Bitmap? _icon;

    public TargetItem(string id, string? displayName, string? portraitModPath, string? portraitFilePath)
    {
        Id = id;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim();
        PortraitModPath = portraitModPath;
        PortraitFilePath = portraitFilePath;
    }

    public string Id { get; }
    public string DisplayName { get; }

    // e.g. Luxcinder/Content/NPCs/Siay/SiayPortrait (mod resource path)
    public string? PortraitModPath { get; }

    // e.g. <RepoRoot>/Content/NPCs/Siay/SiayPortrait.png (repo file path)
    public string? PortraitFilePath { get; }

    public Bitmap? Icon
    {
        get
        {
            if (_icon != null)
                return _icon;
            if (string.IsNullOrWhiteSpace(PortraitFilePath) || !File.Exists(PortraitFilePath))
                return null;

            try
            {
                _icon = new Bitmap(PortraitFilePath);
                return _icon;
            }
            catch
            {
                return null;
            }
        }
    }

    public static TargetItem FromFlowNpcTarget(string repoRoot, FlowNpcTarget target)
    {
        string id = target?.Id?.Trim() ?? string.Empty;
        string? portraitModPath = target?.DefaultPortrait;
        string? portraitFilePath = TryResolvePortraitFilePath(repoRoot, portraitModPath);
        return new TargetItem(id, target?.DisplayName, portraitModPath, portraitFilePath);
    }

    private static string? TryResolvePortraitFilePath(string repoRoot, string? portraitModPath)
    {
        if (string.IsNullOrWhiteSpace(portraitModPath))
            return null;

        string p = portraitModPath.Replace('\\', '/').Trim();
        const string modPrefix = "Luxcinder/";
        if (p.StartsWith(modPrefix, StringComparison.OrdinalIgnoreCase))
            p = p[modPrefix.Length..];

        // Try common repo layout: Content/.../*.png  (legacy)
        string contentCandidate = Path.Combine(repoRoot, p.Replace('/', Path.DirectorySeparatorChar) + ".png");
        if (File.Exists(contentCandidate))
            return contentCandidate;

        // Future layout: Assets/Game/.../*.png (template-driven)
        string assetsCandidate = Path.Combine(repoRoot, "Assets", "Game", p.Replace('/', Path.DirectorySeparatorChar) + ".png");
        if (File.Exists(assetsCandidate))
            return assetsCandidate;

        return contentCandidate;
    }
}
