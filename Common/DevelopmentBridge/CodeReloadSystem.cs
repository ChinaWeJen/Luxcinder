#if !LUXCINDER_PRODUCTION
using System;
using System.IO;
using System.Reflection.Metadata;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.DevelopmentBridge;

internal sealed class CodeReloadSystem : ModSystem
{
    private const string StartHint = "C#：请用 Tools/CodeReload/Start.ps1 启动开发会话";
    private int _tick, _generation;
    private Guid? _baseline;
    private Acknowledgement _pendingAck;
    private string _session;
    private bool _failed;
    private static string Status { get; set; } = StartHint;
    private static bool _showCompilerStatus;

    public override void Load() => _session = Environment.GetEnvironmentVariable("LUXCINDER_CODE_SESSION");

    public override void UpdateUI(Microsoft.Xna.Framework.GameTime time)
    {
        if (string.IsNullOrEmpty(_session) || ++_tick % 30 != 0) return;
        _showCompilerStatus = false;
        if (!FlushAcknowledgement() || _failed) return;
        if (!MetadataUpdater.IsSupported)
        {
            Fail("此进程未启用 MetadataUpdater，请使用专用启动脚本");
            return;
        }
        if (Main.netMode != NetmodeID.SinglePlayer) { Status = "C#：仅支持单人开发会话"; return; }

        int generation = _generation + 1;
        bool applying = false;
        try
        {
            var assembly = typeof(Luxcinder).Assembly;
            if (!_baseline.HasValue)
            {
                using var info = ReadJson(Path.Combine(_session, "baseline.json"));
                if (info == null) { Status = "C#：等待编译器基线"; return; }
                Guid mvid = info.RootElement.GetProperty("mvid").GetGuid();
                if (assembly.ManifestModule.ModuleVersionId != mvid)
                {
                    Fail($"已加载包与编译器基线不匹配（loaded={assembly.ManifestModule.ModuleVersionId}, baseline={mvid}）");
                    return;
                }
                _baseline = mvid;
                Mod.Logger.Info($"[CodeReload] Ready: MVID={mvid}, probe={CodeReloadProbe.Value()}.");
            }

            _showCompilerStatus = true;
            Status = _generation == 0 ? "C#：方法体热更新就绪，等待保存源码" : AppliedMessage(_generation);
            using var delta = ReadJson(Path.Combine(_session, "delta.json"));
            if (delta == null) return;
            generation = delta.RootElement.GetProperty("generation").GetInt32();
            if (generation <= _generation) return;
            if (generation != _generation + 1 || delta.RootElement.GetProperty("mvid").GetGuid() != _baseline.Value)
                throw new InvalidOperationException("C# delta sequence or module identity mismatch.");

            byte[] metadata = File.ReadAllBytes(Path.Combine(_session, $"{generation}.metadata"));
            byte[] il = File.ReadAllBytes(Path.Combine(_session, $"{generation}.il"));
            byte[] pdb = File.ReadAllBytes(Path.Combine(_session, $"{generation}.pdb"));
            applying = true;
            MetadataUpdater.ApplyUpdate(assembly, metadata, il, pdb);
            _generation = generation;
            Status = AppliedMessage(generation);
            int probe = CodeReloadProbe.Value();
            _pendingAck = new(generation, true, Status, probe);
            Mod.Logger.Info($"[CodeReload] Applied generation {generation}, probe={probe}.");
        }
        catch (IOException ex) when (!applying)
        {
            _showCompilerStatus = false;
            Status = "C#：等待差量文件 · " + ex.Message;
        }
        catch (Exception ex)
        {
            Fail(ex.GetBaseException().Message);
            _pendingAck = new(generation, false, Status, null);
        }
        FlushAcknowledgement();
    }

    private bool FlushAcknowledgement()
    {
        if (_pendingAck == null) return true;
        try
        {
            string path = Path.Combine(_session, "ack.json");
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(_pendingAck));
            File.Move(path + ".tmp", path, true);
            Status = _pendingAck.message;
            _pendingAck = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _showCompilerStatus = false;
            Status = _pendingAck.message + " · 等待写入回执";
            return false;
        }
    }

    private void Fail(string reason)
    {
        _failed = true;
        _showCompilerStatus = false;
        Status = "C#：会话已停止，请重新启动 · " + reason;
        Mod.Logger.Error("[CodeReload] " + Status);
    }

    private static string AppliedMessage(int generation) =>
        $"C#：差量 {generation} 已应用，下次方法调用生效；可点击重演";

    private static JsonDocument ReadJson(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonDocument.Parse(stream);
        }
        catch (FileNotFoundException) { return null; }
    }

    internal static string ReadStatus()
    {
        if (!_showCompilerStatus) return Status;
        try
        {
            string session = Environment.GetEnvironmentVariable("LUXCINDER_CODE_SESSION");
            using var doc = ReadJson(Path.Combine(session, "status.json"));
            if (doc != null && !doc.RootElement.GetProperty("ok").GetBoolean())
                return "C# 编译拒绝：" + doc.RootElement.GetProperty("message").GetString();
        }
        catch (Exception ex) when (ex is IOException or JsonException) { }
        return Status;
    }

    public override void Unload()
    {
        Status = StartHint;
        _showCompilerStatus = false;
    }

    private sealed record Acknowledgement(int generation, bool ok, string message, int? probe);
}
#endif
