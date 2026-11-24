#if !LUXCINDER_PRODUCTION
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection.Metadata;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Boss = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;

namespace Luxcinder.DevelopmentBridge;

internal sealed class CodeReloadSystem : ModSystem
{
    private const string StartHint = "C#：请用 Tools/CodeReload/Start.ps1 启动开发会话";
    private int _tick, _rebuildTick, _generation;
    private Guid? _baseline;
    private Process _compiler;
    private Acknowledgement _pendingAck;
    private ReplayRequest _replay;
    private string _replayStatus = "";
    private string _session;
    private bool _failed;
    private string _status = StartHint;
    private string _compilerStatus = "";
    private bool _compilerOnline;
    private CodeReloadRebuild _rebuild;
    private bool _rebuildRequired;

    public override void Load()
    {
        _session = Environment.GetEnvironmentVariable("LUXCINDER_CODE_SESSION");
        if (!string.IsNullOrEmpty(_session) && !Main.dedServ)
        {
            _rebuild = new(_session, Mod);
            Main.OnTickForThirdPartySoftwareOnly += UpdateRebuild;
        }
    }

    private void UpdateRebuild()
    {
        // The main menu and paused worlds do not advance the world tick counter.
        if (++_rebuildTick % 12 == 0) _rebuild.Update();
    }

    public override void UpdateUI(Microsoft.Xna.Framework.GameTime time)
    {
        if (string.IsNullOrEmpty(_session) || ++_tick % 12 != 0) return;
        ProcessUpdate();
        ReadCompilerStatus();
        ProcessReplay();
    }

    private void ProcessUpdate()
    {
        if (!FlushAcknowledgement() || _failed) return;
        if (!MetadataUpdater.IsSupported)
        {
            Fail("此进程未启用 MetadataUpdater，请使用专用启动脚本");
            return;
        }
        if (Main.netMode != NetmodeID.SinglePlayer) { _status = "C#：仅支持单人开发会话"; return; }

        int generation = _generation + 1;
        bool applying = false;
        try
        {
            var assembly = typeof(Luxcinder).Assembly;
            if (!_baseline.HasValue)
            {
                using var info = ReadJson(Path.Combine(_session, "baseline.json"));
                if (info == null) { _status = "C#：等待编译器基线"; return; }
                Guid mvid = info.RootElement.GetProperty("mvid").GetGuid();
                if (assembly.ManifestModule.ModuleVersionId != mvid)
                {
                    Fail($"已加载包与编译器基线不匹配（loaded={assembly.ManifestModule.ModuleVersionId}, baseline={mvid}）");
                    return;
                }
                BindCompiler(info.RootElement);
                _baseline = mvid;
                Mod.Logger.Info($"[CodeReload] Ready: MVID={mvid}, probe={CodeReloadProbe.Value()}.");
            }

            _status = _generation == 0 ? "C#：方法体热更新就绪" : AppliedMessage(_generation);
            using var delta = ReadJson(Path.Combine(_session, "delta.json"));
            if (delta == null) return;
            generation = delta.RootElement.GetProperty("generation").GetInt32();
            if (generation <= _generation) return;
            if (generation != _generation + 1 || delta.RootElement.GetProperty("mvid").GetGuid() != _baseline.Value)
                throw new InvalidOperationException("C# delta sequence or module identity mismatch.");

            byte[] metadata = File.ReadAllBytes(Path.Combine(_session, $"{generation}.metadata"));
            byte[] il = File.ReadAllBytes(Path.Combine(_session, $"{generation}.il"));
            byte[] pdb = File.ReadAllBytes(Path.Combine(_session, $"{generation}.pdb"));
            DateTime? emittedUtc = ReadTimestamp(delta.RootElement, "emittedUtc");
            DateTime? savedUtc = ReadTimestamp(delta.RootElement, "savedUtc");
            applying = true;
            MetadataUpdater.ApplyUpdate(assembly, metadata, il, pdb);
            DateTime appliedUtc = DateTime.UtcNow;
            _generation = generation;
            _status = AppliedMessage(generation);
            int probe = CodeReloadProbe.Value();
            _pendingAck = new(generation, true, _status, probe, appliedUtc);
            Mod.Logger.Info($"[CodeReload] Applied generation {generation}, probe={probe}.");
            if (emittedUtc is DateTime emitted && savedUtc is DateTime saved)
                Mod.Logger.Info($"[CodeReload] Generation {generation}: emit-to-apply {(appliedUtc - emitted).TotalMilliseconds:F0} ms, save-to-apply ≈ {(appliedUtc - saved).TotalMilliseconds:F0} ms.");
        }
        catch (IOException ex) when (!applying)
        {
            _status = "C#：等待差量文件 · " + ex.Message;
        }
        catch (Exception ex)
        {
            Fail(ex.GetBaseException().Message);
            _pendingAck = new(generation, false, _status, null, null);
        }
        FlushAcknowledgement();
    }

    private bool FlushAcknowledgement()
    {
        if (_pendingAck == null) return true;
        try
        {
            WriteJson(Path.Combine(_session, "ack.json"), _pendingAck);
            _status = _pendingAck.message;
            _pendingAck = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status = _pendingAck.message + " · 等待写入回执";
            return false;
        }
    }

    private void Fail(string reason)
    {
        _failed = true;
        _status = "C#：会话已停止，请重新启动 · " + reason;
        Mod.Logger.Error("[CodeReload] " + _status);
    }

    private static string AppliedMessage(int generation) =>
        $"C#：差量 {generation} 已应用";

    private static DateTime? ReadTimestamp(JsonElement data, string name) =>
        data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.TryGetDateTime(out var time) ? time : null;

    internal static void WriteJson(string path, object value)
    {
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value));
        File.Move(path + ".tmp", path, true);
    }

    internal static JsonDocument ReadJson(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonDocument.Parse(stream);
        }
        catch (FileNotFoundException) { return null; }
    }

    private void BindCompiler(JsonElement baseline)
    {
        DateTime? started = ReadTimestamp(baseline, "startedUtc");
        if (started == null) return;
        try
        {
            var candidate = Process.GetProcessById(baseline.GetProperty("process").GetInt32());
            try
            {
                if (candidate.StartTime.ToUniversalTime() != started.Value) return;
                _compiler = candidate;
            }
            finally
            {
                if (_compiler != candidate) candidate.Dispose();
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    private void ReadCompilerStatus()
    {
        _compilerOnline = _compiler != null && !_compiler.HasExited;
        if (_failed || !_baseline.HasValue || !_compilerOnline)
        {
            _compilerStatus = _baseline.HasValue ? "后台编译器" + (_compilerOnline ? "在线" : "已离线") : "";
            return;
        }

        try
        {
            using var doc = ReadJson(Path.Combine(_session, "status.json"));
            if (doc == null) { _compilerStatus = "后台编译器在线"; return; }
            var status = doc.RootElement;
            _rebuildRequired = status.TryGetProperty("rebuildRequired", out var rebuild) && rebuild.ValueKind == JsonValueKind.True;
            _compilerStatus = !status.GetProperty("ok").GetBoolean()
                ? (_rebuildRequired ? "C# 需要重建 · " : "C# 编译拒绝 · ") + status.GetProperty("message").GetString()
                : status.GetProperty("generation").GetInt32() > _generation
                    ? status.GetProperty("message").GetString() : "后台编译器在线";
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
    }

    internal object WorkbenchStatus() => new
    {
        message = _status, compiler = _compilerStatus, compilerOnline = _compilerOnline, appliedGeneration = _generation,
        canQueue = _baseline.HasValue && !_failed && _compilerOnline && !_rebuildRequired && _rebuild?.Busy != true && _replay == null,
        replayPending = _replay != null, replay = _replayStatus,
        canRebuild = _rebuild?.CanRequest == true, rebuild = _rebuild?.Status ?? ""
    };

    internal string RequestRebuild()
    {
        string message = _rebuild?.Request() ?? throw new InvalidOperationException(StartHint);
        CancelReplay();
        return message;
    }

    internal string QueueReplay(Boss boss, string attack)
    {
        if (!_baseline.HasValue || _failed || !_compilerOnline || _rebuildRequired || _rebuild?.Busy == true)
            throw new InvalidOperationException("C# 热更新会话尚未就绪。");
        if (_replay != null) throw new InvalidOperationException("已有等待重演的攻击。");
        if (attack == "current") attack = boss.DevelopmentAttack;
        if (attack is not ("fence" or "lock" or "side" or "trident" or "ritual"))
            throw new ArgumentException("请选择要重演的攻击。");
        _replay = new(boss, attack, _generation + 1);
        return _replayStatus = $"等待差量 {_replay.Generation} · {AttackName(attack)}";
    }

    internal string CancelReplay()
    {
        if (_replay == null) return "没有等待重演的攻击";
        _replay = null;
        return _replayStatus = "已取消排队重演";
    }

    private void ProcessReplay()
    {
        var request = _replay;
        if (request == null) return;
        if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || !Main.LocalPlayer.active ||
            Main.LocalPlayer.dead || !request.Boss.NPC.active || !ReferenceEquals(request.Boss.NPC.ModNPC, request.Boss))
        {
            CancelReplay();
            return;
        }
        if (_failed || (_generation < request.Generation && !_compilerOnline))
        {
            _replay = null;
            _replayStatus = "已取消重演 · C# 会话已停止";
            return;
        }
        if (_generation < request.Generation || _pendingAck != null) return;

        _replay = null;
        try
        {
            request.Boss.DevelopmentReplay(request.Attack);
            _replayStatus = $"差量 {_generation} 已应用 · {AttackName(request.Attack)}已排入下一帧";
            Mod.Logger.Info($"[CodeReload] Queued {request.Attack} replay after generation {_generation}.");
        }
        catch (Exception ex)
        {
            _replayStatus = "重演未执行 · " + ex.GetBaseException().Message;
            Mod.Logger.Warn("[CodeReload] " + _replayStatus);
        }
    }

    private static string AttackName(string attack) => attack switch
    {
        "fence" => "激光围栏", "lock" => "锁定激光", "side" => "侧翼激光",
        "trident" => "三叉戟", "ritual" => "随机光路", _ => attack
    };

    public override void OnWorldUnload()
    {
        _replay = null;
        _replayStatus = "";
    }

    public override void Unload()
    {
        if (_rebuild != null) Main.OnTickForThirdPartySoftwareOnly -= UpdateRebuild;
        _compiler?.Dispose();
    }

    private sealed record Acknowledgement(int generation, bool ok, string message, int? probe, DateTime? appliedUtc);
    private sealed record ReplayRequest(Boss Boss, string Attack, int Generation);
}
#endif
