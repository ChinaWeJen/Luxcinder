#if !LUXCINDER_PRODUCTION
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using TmlWorldGen = Terraria.WorldGen;

namespace Luxcinder.DevelopmentBridge;

internal sealed class CodeReloadRebuild(string session, Mod mod)
{
    private readonly string _launcherPath = Path.Combine(session, "launcher.json");
    private readonly string _resumePath = Path.Combine(session, "resume.json");
    private SaveTarget _request;
    private bool _saving;
    internal string Status { get; private set; } = "";
    internal bool Busy => _request != null;
    internal bool CanRequest => !Busy && File.Exists(_launcherPath) && CanSave();

    internal string Request()
    {
        if (!CanRequest)
            throw new InvalidOperationException("请在专用启动器开启的本地单人主世界中重建。");
        var target = new SaveTarget(Guid.NewGuid(), Main.ActivePlayerFileData.Path, Main.ActiveWorldFileData.Path);
        CodeReloadSystem.WriteJson(Path.Combine(session, "rebuild-request.json"), new { id = target.Id, process = Environment.ProcessId });
        _request = target;
        return Status = "正在构建新模组包 · 可以继续测试";
    }

    internal void Update()
    {
        try
        {
            ResumeWorld();
            if (!Busy || _saving) return;
            using var result = CodeReloadSystem.ReadJson(Path.Combine(session, $"rebuild-result-{_request.Id}.json"));
            if (result == null) return;
            if (!result.RootElement.GetProperty("ok").GetBoolean())
            {
                var message = result.RootElement.GetProperty("message").GetString();
                Fail("重建失败 · " + message);
                return;
            }
            if (!CanSave() || Main.ActivePlayerFileData.Path != _request.Player || Main.ActiveWorldFileData.Path != _request.World)
            {
                Fail("当前世界已切换，已取消重建切换");
                return;
            }

            _saving = true;
            Status = "新包已构建 · 正在保存并重启";
            SaveTarget target = _request;
            DateTime worldStamp = File.GetLastWriteTimeUtc(target.World);
            DateTime playerStamp = File.GetLastWriteTimeUtc(target.Player);
            TmlWorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() =>
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(target.World) <= worldStamp || File.GetLastWriteTimeUtc(target.Player) <= playerStamp)
                        throw new IOException("无法确认角色和世界均已保存。");
                    CodeReloadSystem.WriteJson(Path.Combine(session, "rebuild-saved.json"), target);
                    mod.Logger.Info("[CodeReload] World and player saved for the rebuilt session.");
                    Main.instance.Exit();
                }
                catch (Exception ex) { Fail("重启已取消 · " + ex.Message); }
            }));
        }
        catch (IOException) when (!_saving) { }
        catch (Exception ex) { Fail("重建切换失败 · " + ex.GetBaseException().Message); }
    }

    private void ResumeWorld()
    {
        if (!Main.gameMenu || Main.menuMode != 0 || !File.Exists(_resumePath)) return;
        using var info = CodeReloadSystem.ReadJson(_resumePath);
        var target = info.RootElement.Deserialize<SaveTarget>();
        File.Delete(_resumePath);
        Main.LoadPlayers();
        Main.LoadWorlds();
        var player = Main.PlayerList.FirstOrDefault(file => !file.IsCloudSave && SamePath(file.Path, target.Player));
        var world = Main.WorldList.FirstOrDefault(file => !file.IsCloudSave && SamePath(file.Path, target.World));
        if (player?.Player == null || world == null || (player.Player.difficulty == 3) != (world.GameMode == 3) ||
            !SystemLoader.CanWorldBePlayed(player, world, out _))
        {
            Fail("新模组已加载，原存档无法自动进入，请在菜单中选择。");
            return;
        }

        player.SetAsActive();
        world.SetAsActive();
        Main.menuMode = 10;
        TmlWorldGen.playWorld();
        mod.Logger.Info("[CodeReload] Reopening the saved local world with the new mod baseline.");
    }

    private void Fail(string message)
    {
        _request = null;
        _saving = false;
        Status = message;
        mod.Logger.Warn("[CodeReload] " + message);
    }

    private static bool CanSave() => !Main.gameMenu && Main.netMode == NetmodeID.SinglePlayer &&
        Main.ActivePlayerFileData?.IsCloudSave == false && Main.ActiveWorldFileData?.IsCloudSave == false &&
        SubworldSystem.Current == null && !TmlWorldGen.IsGeneratingHardMode;

    private static bool SamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first), Path.GetFullPath(second),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private sealed record SaveTarget(Guid Id, string Player, string World);
}
#endif
