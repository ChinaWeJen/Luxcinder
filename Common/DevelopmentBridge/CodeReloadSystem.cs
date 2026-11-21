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
    private int _tick, _generation;
    private bool _failed;
    internal static string Status { get; private set; } = "C#：请用 Tools/CodeReload/Start.ps1 启动开发会话";
    public override void UpdateUI(Microsoft.Xna.Framework.GameTime time)
    {
        if (++_tick % 30 != 0 || _failed) return;
        string session = Environment.GetEnvironmentVariable("LUXCINDER_CODE_SESSION");
        if (string.IsNullOrEmpty(session)) return;
        if (!MetadataUpdater.IsSupported) { Status = "C#：此进程未启用 MetadataUpdater，请使用专用启动脚本"; return; }
        if (Main.netMode != NetmodeID.SinglePlayer) { Status = "C#：仅支持单人开发会话"; return; }
        try
        {
            string baseline = Path.Combine(session, "baseline.json");
            if (!File.Exists(baseline)) { Status = "C#：等待编译器基线"; return; }
            using var info = JsonDocument.Parse(File.ReadAllText(baseline));
            var assembly = typeof(Luxcinder).Assembly;
            Guid mvid = info.RootElement.GetProperty("mvid").GetGuid();
            if (assembly.ManifestModule.ModuleVersionId != mvid)
            { Status = "C#：已加载包与编译器基线不匹配，拒绝注入；请重新启动完整会话"; return; }
            string path = Path.Combine(session, "delta.json");
            if (!File.Exists(path)) { Status = "C#：方法体热更新就绪，等待保存源码"; return; }
            using var delta = JsonDocument.Parse(File.ReadAllText(path));
            int generation = delta.RootElement.GetProperty("generation").GetInt32();
            if (generation <= _generation) return;
            if (generation != _generation + 1 || delta.RootElement.GetProperty("mvid").GetGuid() != mvid)
                throw new InvalidOperationException("C# delta sequence or module identity mismatch.");
            MetadataUpdater.ApplyUpdate(assembly, File.ReadAllBytes(Path.Combine(session, $"{generation}.metadata")),
                File.ReadAllBytes(Path.Combine(session, $"{generation}.il")), File.ReadAllBytes(Path.Combine(session, $"{generation}.pdb")));
            _generation = generation;
            Status = $"C#：差量 {generation} 已应用，下次方法调用生效；可点击重演";
            Acknowledge(session, generation, true, Status);
            Mod.Logger.Info(Status);
        }
        catch (IOException ex) { Status = "C#：等待文件写入完成 · " + ex.Message; }
        catch (Exception ex)
        {
            _failed = true; Status = "C#：应用失败，请重新启动会话 · " + ex.GetBaseException().Message;
            Acknowledge(session, _generation + 1, false, Status); Mod.Logger.Error(Status);
        }
    }
    private static void Acknowledge(string session, int generation, bool ok, string message)
    {
        string path = Path.Combine(session, "ack.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new { generation, ok, message }));
        File.Move(path + ".tmp", path, true);
    }
    internal static string ReadStatus()
    {
        string session = Environment.GetEnvironmentVariable("LUXCINDER_CODE_SESSION");
        if (session == null) return Status;
        try
        {
            string path = Path.Combine(session, "status.json");
            if (File.Exists(path))
            { using var doc = JsonDocument.Parse(File.ReadAllText(path)); if (!doc.RootElement.GetProperty("ok").GetBoolean()) return "C# 编译拒绝：" + doc.RootElement.GetProperty("message").GetString(); }
        }
        catch (IOException) { }
        return Status;
    }
    public override void Unload() { _failed = false; _generation = _tick = 0; }
}
#endif
