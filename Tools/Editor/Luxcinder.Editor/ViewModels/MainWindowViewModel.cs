using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Luxcinder.Editor.Models;
using Luxcinder.Editor.Services;
using Luxcinder.Templates;
using Luxcinder.Templates.Flow;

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

        string ps1 = Path.Combine(RepoRoot, "Tools", "Dev", "setup_flow_override_link.ps1");
        if (!File.Exists(ps1))
        {
            StatusText = "找不到脚本：Tools/Dev/setup_flow_override_link.ps1";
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
            "Flow",
            FlowPaths.NormalizeFlowRelativePath(ActiveScriptPath)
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

    partial void OnSelectedTargetChanged(TargetItem? value)
    {
        if (value == null)
            return;
        LoadSelectedTargetScript(value);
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

        string flowTargetsPath = Path.Combine(RepoRoot, "Assets", "Flow", "Api", "flow_targets.json");
        if (!File.Exists(flowTargetsPath))
        {
            TargetGroups.Add(new TargetGroup("TownNPCs", Array.Empty<TargetItem>()));
            StatusText = "缺少 Assets/Flow/Api/flow_targets.json";
            return;
        }

        FlowTargetsFile decoded =
            JsonSerializer.Deserialize<FlowTargetsFile>(File.ReadAllText(flowTargetsPath), TownNpcTemplate.JsonOptions) ??
            new FlowTargetsFile();

        var items = (decoded.Npcs ?? new())
            .Select(n => TargetItem.FromFlowNpcTarget(RepoRoot, n))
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
    }

    private void LoadSelectedTargetScript(TargetItem target)
    {
        ActiveBindingPath = null;
        ActiveScriptPath = null;
        ActiveScriptText = string.Empty;

        if (RepoRoot == null)
            return;

        string bindingAbs = Path.Combine(RepoRoot, "Assets", "Flow", "Bindings", "NPC", $"{target.Id}.json");
        if (!File.Exists(bindingAbs))
        {
            StatusText = $"找不到 Binding：Bindings/NPC/{target.Id}.json";
            return;
        }

        ActiveBindingPath = $"Bindings/NPC/{target.Id}.json";

        FlowBindingFile decoded =
            JsonSerializer.Deserialize<FlowBindingFile>(File.ReadAllText(bindingAbs), TownNpcTemplate.JsonOptions) ??
            new FlowBindingFile();

        FlowBinding? talk = decoded.Bindings?
            .Where(b => string.Equals(b.Trigger?.Type, "npcTalk", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(b => b.Priority)
            .FirstOrDefault();

        string scriptRel = talk?.Entry?.Script ?? string.Empty;
        if (string.IsNullOrWhiteSpace(scriptRel))
        {
            StatusText = $"Binding 缺少 entry.script：{ActiveBindingPath}";
            return;
        }

        ActiveScriptPath = scriptRel.Replace('\\', '/');

        string scriptAbs = Path.Combine(RepoRoot, "Assets", "Flow", FlowPaths.NormalizeFlowRelativePath(ActiveScriptPath));
        if (!File.Exists(scriptAbs))
        {
            StatusText = $"找不到脚本：{ActiveScriptPath}";
            return;
        }

        ActiveScriptText = File.ReadAllText(scriptAbs, Encoding.UTF8);
    }

    private void RefreshJunctionStatus()
    {
        IsJunctionOk = false;
        if (RepoRoot == null)
            return;

        string savePath = TmlPaths.GetDefaultTmlSavePath();
        string linkPath = Path.Combine(savePath, "Mods", "Luxcinder", "flow");
        string expectedTarget = Path.Combine(RepoRoot, "Assets", "Flow");
        IsJunctionOk = JunctionChecker.IsDirectoryLinkTo(linkPath, expectedTarget);
        JunctionStatusText = IsJunctionOk
            ? "Junction: OK（override 已联接到仓库 Assets/Flow）"
            : "Junction: 未配置（先跑 Tools/Dev/setup_flow_override_link.ps1）";
    }
}
