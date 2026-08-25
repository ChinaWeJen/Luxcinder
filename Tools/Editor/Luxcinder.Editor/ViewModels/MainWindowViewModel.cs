using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Luxcinder.Editor.Models;
using Luxcinder.Editor.Services;
using Luxcinder.Templates;

namespace Luxcinder.Editor.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public MainWindowViewModel()
    {
        ContentKinds = new ObservableCollection<ContentKindItem>(ContentKindItem.Defaults);
        TargetGroups = new ObservableCollection<TargetGroup>();

        // Avoid triggering change callbacks before collections are initialized.
        SelectedContentKind = ContentKinds.FirstOrDefault();
        Reload();
    }

    public ObservableCollection<ContentKindItem> ContentKinds { get; }

    public ObservableCollection<TargetGroup> TargetGroups { get; }

    [ObservableProperty]
    private ContentKindItem? selectedContentKind;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private TargetItem? selectedTarget;

    [ObservableProperty]
    private string? repoRoot;

    [ObservableProperty]
    private string statusText = string.Empty;

    [ObservableProperty]
    private string? activeBindingPath;

    [ObservableProperty]
    private string? activeScriptPath;

    [ObservableProperty]
    private string activeScriptText = string.Empty;

    [ObservableProperty]
    private string? townNpcAuthoringTexturePath;

    [ObservableProperty]
    private string? townNpcAuthoringPortraitPath;

    [ObservableProperty]
    private string? townNpcRuntimeTexturePath;

    [ObservableProperty]
    private string? townNpcRuntimePortraitPath;

    [ObservableProperty]
    private Bitmap? townNpcAuthoringTexturePreview;

    [ObservableProperty]
    private Bitmap? townNpcAuthoringPortraitPreview;

    [ObservableProperty]
    private bool isJunctionOk;

    [ObservableProperty]
    private string junctionStatusText = string.Empty;

    [ObservableProperty]
    private string newTargetId = string.Empty;

    [ObservableProperty]
    private string newTargetDisplayName = string.Empty;

    [RelayCommand]
    private void Reload()
    {
        try
        {
            RepoRoot = RepoLocator.TryFindRepoRoot(AppContext.BaseDirectory);
            if (RepoRoot == null)
            {
                StatusText = "找不到仓库根目录（缺少 tmodproject.json）。";
                return;
            }

            LoadTargets();
            RefreshJunctionStatus();
            StatusText = "就绪。";
        }
        catch (Exception ex)
        {
            StatusText = $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenJunctionSetup))]
    private void OpenJunctionSetup()
    {
        if (RepoRoot == null)
            return;

        string ps1 = Path.Combine(RepoRoot, "Tools", "Dev", "setup_defs_override_link.ps1");
        if (!File.Exists(ps1))
        {
            StatusText = "找不到脚本：Tools/Dev/setup_defs_override_link.ps1";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = ps1,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            StatusText = $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    private bool CanOpenJunctionSetup() => RepoRoot != null;

    [RelayCommand(CanExecute = nameof(CanCreateTownNpc))]
    private void CreateTownNpc()
    {
        if (RepoRoot == null)
            return;

        string id = (NewTargetId ?? string.Empty).Trim();
        string displayName = string.IsNullOrWhiteSpace(NewTargetDisplayName) ? id : NewTargetDisplayName.Trim();

        if (!TownNpcTemplate.TryCreateOrUpdate(RepoRoot, id, displayName, out string? error))
        {
            StatusText = error ?? "创建失败。";
            return;
        }

        StatusText = $"已生成 TownNPC：{id}";
        LoadTargets();
        SelectedTarget = TargetGroups.SelectMany(g => g.Items).FirstOrDefault(t =>
            string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    private bool CanCreateTownNpc() =>
        RepoRoot != null &&
        SelectedContentKind?.Kind == ContentKind.Npcs &&
        !string.IsNullOrWhiteSpace(NewTargetId);

    [RelayCommand(CanExecute = nameof(CanSaveScript))]
    private void SaveScript()
    {
        if (RepoRoot == null || string.IsNullOrWhiteSpace(ActiveScriptPath))
            return;

        string scriptAbs = Path.Combine(
            RepoRoot,
            "Assets",
            "Defs",
            DefinitionPaths.NormalizeDefsRelativePath(ActiveScriptPath)
        );

        Directory.CreateDirectory(Path.GetDirectoryName(scriptAbs)!);
        File.WriteAllText(
            scriptAbs,
            ActiveScriptText ?? string.Empty,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        );

        StatusText = $"已保存脚本：{ActiveScriptPath}";
    }

    private bool CanSaveScript() =>
        RepoRoot != null && !string.IsNullOrWhiteSpace(ActiveScriptPath); 

    [RelayCommand(CanExecute = nameof(CanImportTownNpcAssets))]
    private async Task ImportTownNpcTexture()
    {
        if (RepoRoot == null || SelectedTarget == null)
            return;

        string? src = await PickPngFileAsync("导入 TownNPC 贴图（PNG，25 帧纵向）");
        if (src == null)
            return;

        if (!TryValidateTownNpcTexture(src, out string? error))
        {
            StatusText = error ?? "贴图校验失败。";
            return;
        }

        string dest = TownNpcTemplate.GetNpcAuthoringTextureRepoPngPath(RepoRoot, SelectedTarget.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(src, dest, overwrite: true);

        StatusText = $"已导入贴图：{ToRepoRelPath(RepoRoot, dest)}";
        RefreshTownNpcAssets();
    }

    [RelayCommand(CanExecute = nameof(CanImportTownNpcAssets))]
    private async Task ImportTownNpcPortrait()
    {
        if (RepoRoot == null || SelectedTarget == null)
            return;

        string? src = await PickPngFileAsync("导入 TownNPC 头像（PNG）");
        if (src == null)
            return;

        if (!TryValidateAnyPng(src, out string? error))
        {
            StatusText = error ?? "头像校验失败。";
            return;
        }

        string dest = TownNpcTemplate.GetNpcAuthoringPortraitRepoPngPath(RepoRoot, SelectedTarget.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(src, dest, overwrite: true);

        StatusText = $"已导入头像：{ToRepoRelPath(RepoRoot, dest)}";
        RefreshTownNpcAssets();
    }

    [RelayCommand(CanExecute = nameof(CanExportTownNpcAssets))]
    private void ExportTownNpcAssets()
    {
        if (RepoRoot == null || SelectedTarget == null)
            return;

        string id = SelectedTarget.Id;
        string authoringTexture = TownNpcTemplate.GetNpcAuthoringTextureRepoPngPath(RepoRoot, id);
        string authoringPortrait = TownNpcTemplate.GetNpcAuthoringPortraitRepoPngPath(RepoRoot, id);
        if (!File.Exists(authoringTexture))
        {
            StatusText = $"缺少贴图：{ToRepoRelPath(RepoRoot, authoringTexture)}";
            return;
        }

        if (!File.Exists(authoringPortrait))
        {
            StatusText = $"缺少头像：{ToRepoRelPath(RepoRoot, authoringPortrait)}";
            return;
        }

        if (!TryValidateTownNpcTexture(authoringTexture, out string? texError))
        {
            StatusText = texError ?? "贴图校验失败。";
            return;
        }

        string runtimeTexture = TownNpcTemplate.GetNpcTextureRepoPngPath(RepoRoot, id);
        string runtimePortrait = TownNpcTemplate.GetNpcPortraitRepoPngPath(RepoRoot, id);
        Directory.CreateDirectory(Path.GetDirectoryName(runtimeTexture)!);
        File.Copy(authoringTexture, runtimeTexture, overwrite: true);
        File.Copy(authoringPortrait, runtimePortrait, overwrite: true);

        if (!TownNpcTemplate.TryCreateOrUpdate(RepoRoot, id, SelectedTarget.DisplayName, out string? templateError))
        {
            StatusText =
                $"已导出运行时素材，但模板同步失败：{templateError ?? "未知错误"}";
        }
        else
        {
            StatusText =
                $"已导出运行时素材：{ToRepoRelPath(RepoRoot, runtimeTexture)}；{ToRepoRelPath(RepoRoot, runtimePortrait)}";
        }

        RefreshTownNpcAssets();
        LoadTargets();
    }

    private bool CanImportTownNpcAssets() =>
        RepoRoot != null && SelectedTarget != null && SelectedContentKind?.Kind == ContentKind.Npcs;

    private bool CanExportTownNpcAssets()
    {
        if (RepoRoot == null || SelectedTarget == null || SelectedContentKind?.Kind != ContentKind.Npcs)
            return false;

        string id = SelectedTarget.Id;
        return File.Exists(TownNpcTemplate.GetNpcAuthoringTextureRepoPngPath(RepoRoot, id)) &&
               File.Exists(TownNpcTemplate.GetNpcAuthoringPortraitRepoPngPath(RepoRoot, id));
    }

    partial void OnSelectedTargetChanged(TargetItem? value)
    {
        if (value == null)
            return;
        LoadSelectedTargetScript(value);
        RefreshTownNpcAssets();
    }

    partial void OnSearchTextChanged(string value) => LoadTargets();      

    partial void OnSelectedContentKindChanged(ContentKindItem? value) => LoadTargets();

    partial void OnNewTargetIdChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(NewTargetDisplayName))
            NewTargetDisplayName = value?.Trim() ?? string.Empty;
    }

    private void LoadTargets()
    {
        TargetGroups.Clear();

        if (RepoRoot == null)
            return;

        if (SelectedContentKind?.Kind != ContentKind.Npcs)
        {
            TargetGroups.Add(new TargetGroup("未实现", Array.Empty<TargetItem>()));
            return;
        }

        string defsDir = Path.Combine(RepoRoot, "Assets", "Defs", "NPCs", "TownNPCs");
        if (!Directory.Exists(defsDir))
        {
            TargetGroups.Add(new TargetGroup("TownNPCs", Array.Empty<TargetItem>()));
            StatusText = "缺少目录：Content/NPCs/TownNPCs";
            return;
        }

        var items = Directory.EnumerateFiles(defsDir, "*.json", SearchOption.TopDirectoryOnly)
            .Select(path =>
            {
                try
                {
                    string fallbackId = Path.GetFileNameWithoutExtension(path);
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    JsonElement root = doc.RootElement;

                    string id = fallbackId;
                    if (root.ValueKind == JsonValueKind.Object &&
                        root.TryGetProperty("id", out JsonElement idEl) &&
                        idEl.ValueKind == JsonValueKind.String)
                    {
                        id = idEl.GetString() ?? fallbackId;
                    }

                    string? displayName = null;
                    if (root.TryGetProperty("displayName", out JsonElement dnEl) &&
                        dnEl.ValueKind == JsonValueKind.String)
                    {
                        displayName = dnEl.GetString();
                    }

                    string? portraitModPath = null;
                    if (root.TryGetProperty("defaultPortrait", out JsonElement pEl) &&
                        pEl.ValueKind == JsonValueKind.String)
                    {
                        portraitModPath = pEl.GetString();
                    }

                    return TargetItem.FromTownNpcDef(RepoRoot, id.Trim(), displayName, portraitModPath);
                }
                catch
                {
                    return null;
                }
            })
            .Where(t => t != null && !string.IsNullOrWhiteSpace(t.Id))
            .Select(t => t!)
            .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            string q = SearchText.Trim();
            items = items.Where(i =>
                    i.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    i.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        TargetGroups.Add(new TargetGroup("TownNPCs", items));

        if (SelectedTarget == null)
        {
            SelectedTarget = TargetGroups
                .SelectMany(g => g.Items)
                .FirstOrDefault();
        }

        RefreshTownNpcAssets();
    }

    private void LoadSelectedTargetScript(TargetItem target)
    {
        ActiveBindingPath = null;
        ActiveScriptPath = null;
        ActiveScriptText = string.Empty;

        if (RepoRoot == null)
            return;

        string defAbs = Path.Combine(RepoRoot, "Assets", "Defs", "NPCs", "TownNPCs", $"{target.Id}.json");
        if (!File.Exists(defAbs))
        {
            StatusText = $"找不到 Def：Defs/NPCs/TownNPCs/{target.Id}.json";
            return;
        }

        ActiveBindingPath = $"Defs/NPCs/TownNPCs/{target.Id}.json";

        string scriptRel = $"{target.Id}.luxscript";
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(defAbs));
            JsonElement root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("script", out JsonElement scriptEl) &&
                scriptEl.ValueKind == JsonValueKind.String)
            {
                string? v = scriptEl.GetString();
                if (!string.IsNullOrWhiteSpace(v))
                    scriptRel = v.Trim();
            }
        }
        catch
        {
            // ignore
        }

        scriptRel = scriptRel.Replace('\\', '/').TrimStart('/');
        ActiveScriptPath = scriptRel.Contains('/') ? scriptRel : $"NPCs/TownNPCs/{scriptRel}";

        string scriptAbs = Path.Combine(RepoRoot, "Assets", "Defs", DefinitionPaths.NormalizeDefsRelativePath(ActiveScriptPath));
        if (!File.Exists(scriptAbs))
        {
            StatusText = $"找不到脚本：{ActiveScriptPath}";
            return;
        }

        ActiveScriptText = File.ReadAllText(scriptAbs, Encoding.UTF8);
    }

    private void RefreshTownNpcAssets()
    {
        TownNpcAuthoringTexturePreview = null;
        TownNpcAuthoringPortraitPreview = null;
        TownNpcAuthoringTexturePath = null;
        TownNpcAuthoringPortraitPath = null;
        TownNpcRuntimeTexturePath = null;
        TownNpcRuntimePortraitPath = null;

        if (RepoRoot == null || SelectedTarget == null || SelectedContentKind?.Kind != ContentKind.Npcs)
        {
            ImportTownNpcTextureCommand.NotifyCanExecuteChanged();
            ImportTownNpcPortraitCommand.NotifyCanExecuteChanged();
            ExportTownNpcAssetsCommand.NotifyCanExecuteChanged();
            return;
        }

        string id = SelectedTarget.Id;
        string authoringTexture = TownNpcTemplate.GetNpcAuthoringTextureRepoPngPath(RepoRoot, id);
        string authoringPortrait = TownNpcTemplate.GetNpcAuthoringPortraitRepoPngPath(RepoRoot, id);
        string runtimeTexture = TownNpcTemplate.GetNpcTextureRepoPngPath(RepoRoot, id);
        string runtimePortrait = TownNpcTemplate.GetNpcPortraitRepoPngPath(RepoRoot, id);

        TownNpcAuthoringTexturePath = ToRepoRelPath(RepoRoot, authoringTexture);
        TownNpcAuthoringPortraitPath = ToRepoRelPath(RepoRoot, authoringPortrait);
        TownNpcRuntimeTexturePath = ToRepoRelPath(RepoRoot, runtimeTexture);
        TownNpcRuntimePortraitPath = ToRepoRelPath(RepoRoot, runtimePortrait);

        if (File.Exists(authoringTexture))
            TownNpcAuthoringTexturePreview = TryLoadBitmap(authoringTexture);
        if (File.Exists(authoringPortrait))
            TownNpcAuthoringPortraitPreview = TryLoadBitmap(authoringPortrait);

        ImportTownNpcTextureCommand.NotifyCanExecuteChanged();
        ImportTownNpcPortraitCommand.NotifyCanExecuteChanged();
        ExportTownNpcAssetsCommand.NotifyCanExecuteChanged();
    }

    private static Bitmap? TryLoadBitmap(string path)
    {
        try
        {
            using var fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return new Bitmap(fs);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string?> PickPngFileAsync(string title)
    {
        if (TryGetMainWindow() is not { } window)
            return null;

        IReadOnlyList<IStorageFile> picked = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("PNG")
                {
                    Patterns = new List<string> { "*.png" },
                    MimeTypes = new List<string> { "image/png" },
                }
            }
        });

        return picked.FirstOrDefault()?.TryGetLocalPath();
    }

    private static Window? TryGetMainWindow()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            return desktop.MainWindow;
        return null;
    }

    private static bool TryValidateTownNpcTexture(string path, out string? error)
    {
        error = null;
        if (!TryGetPngPixelSize(path, out PixelSize size, out error))
            return false;

        if (size.Width <= 0 || size.Height <= 0)
        {
            error = "贴图尺寸不合法。";
            return false;
        }

        if (size.Height % TownNpcTemplate.TownNpcFrameCount != 0)
        {
            error =
                $"贴图高度必须能被 {TownNpcTemplate.TownNpcFrameCount} 整除（当前：{size.Width}x{size.Height}）。";
            return false;
        }

        return true;
    }

    private static bool TryValidateAnyPng(string path, out string? error)
    {
        error = null;
        if (!TryGetPngPixelSize(path, out PixelSize size, out error))
            return false;
        if (size.Width <= 0 || size.Height <= 0)
        {
            error = "图片尺寸不合法。";
            return false;
        }

        return true;
    }

    private static bool TryGetPngPixelSize(string path, out PixelSize size, out string? error)
    {
        size = default;
        error = null;
        try
        {
            using var fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var bmp = new Bitmap(fs);
            size = bmp.PixelSize;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static string ToRepoRelPath(string repoRoot, string abs)
    {
        try
        {
            return Path.GetRelativePath(repoRoot, abs).Replace('\\', '/');
        }
        catch
        {
            return abs.Replace('\\', '/');
        }
    }

    private void RefreshJunctionStatus()
    {
        IsJunctionOk = false;
        if (RepoRoot == null)
            return;

        string savePath = TmlPaths.GetDefaultTmlSavePath();
        string linkPath = Path.Combine(savePath, "Mods", "Luxcinder", "defs");
        string expectedTarget = Path.Combine(RepoRoot, "Assets", "Defs");
        IsJunctionOk = JunctionChecker.IsDirectoryLinkTo(linkPath, expectedTarget);
        JunctionStatusText = IsJunctionOk
            ? "Junction: OK（override 已联接到仓库 Content）"
            : "Junction: 未配置（先跑 Tools/Dev/setup_defs_override_link.ps1）";
    }
}
