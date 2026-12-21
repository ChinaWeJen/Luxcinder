#if !LUXCINDER_PRODUCTION
using System.IO;
using System.Text.Json;
using Luxcinder.Assets.Register;
using Luxcinder.Functions.AuthoritySkill;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Boss = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;

namespace Luxcinder.DevelopmentBridge;

internal static class DevEndpoint
{
    internal const string Protocol = "Luxcinder.Dev.v1";
    internal static string SourceRoot { get; private set; }
    private static string _liveSourceRoot;

    internal static object Handle(Mod mod, object[] args)
    {
        if (args.Length < 2 || args[0] as string != Protocol || args[1] is not string command)
            return Reply(false, "Unsupported development protocol.");
        try
        {
            if (command == "hello")
            {
                SourceRoot = mod.SourceFolder;
                if (string.IsNullOrWhiteSpace(SourceRoot) || !File.Exists(Path.Combine(SourceRoot, "Luxcinder.csproj")))
                    SourceRoot = Path.Combine(Main.SavePath, "ModSources", mod.Name);
                return Reply(true, "Development bridge ready.", new
                {
                    version = 1, sourceRoot = SourceRoot,
                    capabilities = new[] { "resources", "tuning", "aquarius", "source-overrides", "crossing" }
                });
            }
            if (!Terraria.Program.IsMainThread) return Reply(false, "Development commands require the game thread.");
            if (command == "snapshot") return Reply(true, "", new
            {
                boss = BossSnapshot(), ritual = AuthoritySkillSystem.DevelopmentSnapshot(),
                tuning = AquariusTuning.Current, singlePlayer = Main.netMode == NetmodeID.SinglePlayer,
                inWorld = !Main.gameMenu
            });
            if (command == "tuning.fields")
            {
                var defaults = new AquariusTuning();
                return Reply(true, "", AquariusTuning.Fields.Select(f => new { f.Key, f.Label, f.Min, f.Max, f.Step, f.Cosmetic,
                    Default = (float)typeof(AquariusTuning).GetProperty(f.Key).GetValue(defaults) }));
            }
            if (command == "resources.before") { AuthoritySkillSystem.PrepareAudioReload(); return Reply(true, ""); }
            if (command == "resources.after") { LuxShader.RefreshDevelopmentReferences(); DevelopmentPreviewSystem.Restart(); return Reply(true, ""); }
            if (command == "source.enable") { _liveSourceRoot = SourceRoot; return Reply(true, "Source overrides enabled."); }
            if (command == "dialogue.reload")
            {
                if (Main.netMode != NetmodeID.SinglePlayer || args.Length != 3 || args[2] is not string path
                    || !path.StartsWith("Content/", StringComparison.Ordinal) || !path.EndsWith(".luxscript2", StringComparison.OrdinalIgnoreCase)
                    || LiveSourcePath(path) == null)
                    return Reply(false, "Dialogue reload requires an existing local script in single player.");
                Content.MainDialogueSystem.Scripting.DialogueScriptLoader.ReloadDevelopment(path, mod);
                return Reply(true, "脚本已更新，下次播放生效：" + Path.GetFileName(path));
            }
            if (command == "detach")
            {
                Content.MainDialogueSystem.Scripting.DialogueScriptLoader.ClearCache();
                DevelopmentPreviewSystem.Stop();
                DarkSeaWorkbench.Current?.Stop();
                MountainWorkbench.Current?.Stop();
                _liveSourceRoot = null; AquariusTuning.Current = new();
                AuthoritySkillSystem.PrepareAudioReload();
                return Reply(true, "Development overrides cleared.");
            }
            if (command == "tuning.apply")
            {
                if (args.Length != 3 || args[2] is not string json || json.Length > 16384)
                    return Reply(false, "Invalid tuning payload.");
                var candidate = AquariusTuning.Parse(json);
                if (Main.netMode != NetmodeID.SinglePlayer)
                {
                    candidate.PreserveGameplayFrom(AquariusTuning.Current);
                }
                AquariusTuning.Current = candidate;
                DevelopmentPreviewSystem.Restart();
                return Reply(true, "Tuning applied.");
            }
            if (command.StartsWith("workbench.", StringComparison.Ordinal))
            {
                if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.dedServ
                    || !Main.LocalPlayer.active || Main.LocalPlayer.dead)
                    return Reply(false, "请在单人测试世界中使用工作台。");
                using var payload = JsonDocument.Parse(args.Length == 3 && args[2] is string json && json.Length <= 16384 ? json : "{}");
                if (payload.RootElement.ValueKind != JsonValueKind.Object) return Reply(false, "无效操作参数。");
                return Reply(true, "", Workbench.Execute(mod, command, payload.RootElement));
            }
            if (command is "crossing.catalog" or "crossing.run")
            {
                if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.dedServ
                    || !Main.LocalPlayer.active || Main.LocalPlayer.dead)
                    return Reply(false, "请在单人测试世界中使用暗色之海区域调试，并确保角色存活。");
                var crossing = DarkSeaWorkbench.Current;
                if (command == "crossing.catalog") return Reply(true, "", crossing.Catalog());
                if (args.Length != 3 || args[2] is not string id || id.Length > 48)
                    return Reply(false, "无效的暗色之海区域调试项目。");
                return Reply(true, crossing.Run(id, Main.LocalPlayer));
            }
            if (command.StartsWith("toolbox.", StringComparison.Ordinal))
            {
                if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.dedServ
                    || !Main.LocalPlayer.active || Main.LocalPlayer.dead)
                    return Reply(false, "请在单人测试世界中使用工具箱，并确保角色存活。");
                return Reply(true, ToolboxActions.Execute(mod, command, Main.LocalPlayer));
            }
            if (command is not ("boss.spawn" or "boss.ritual" or "boss.cancel" or "boss.reset" or "player.restore"))
                return Reply(false, "Unknown development command.");
            if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.dedServ)
                return Reply(false, "This action requires a single-player test world.");
            Player player = Main.LocalPlayer;
            if (!player.active || player.dead) return Reply(false, "A living local player is required.");
            int bossId = FindBoss();
            switch (command)
            {
                case "boss.spawn":
                    if (bossId >= 0) return Reply(false, "Aquarius Mirus is already present.");
                    int type = ModContent.NPCType<Boss>();
                    if (type <= 0) return Reply(false, "Aquarius Mirus is disabled in this content profile.");
                    int index = NPC.NewNPC(new EntitySource_Misc("LuxcinderDevTools"), (int)player.Center.X,
                        (int)player.Center.Y - 220, type);
                    return Reply(index < Main.maxNPCs, index < Main.maxNPCs ? "Boss spawned; wait for its entrance." : "No free NPC slots.");
                case "boss.ritual":
                    if (bossId < 0) return Reply(false, "Spawn Aquarius Mirus first.");
                    bool started = AuthoritySkillSystem.StartForBoss(mod, bossId, 4);
                    return Reply(started, started ? "Random light-path ritual started." : "Boss is entering, too far away, missing pillars, or a ritual is already active.");
                case "boss.cancel":
                    AuthoritySkillSystem.CancelDevelopmentEncounter();
                    return Reply(true, "Ritual cancelled; arena and drag state cleared.");
                case "boss.reset":
                    if (bossId < 0) return Reply(false, "No Aquarius Mirus found.");
                    AuthoritySkillSystem.CancelDevelopmentEncounter();
                    Main.npc[bossId].life = Main.npc[bossId].lifeMax;
                    Main.npc[bossId].ai[0] = 0;
                    return Reply(true, "Boss health and health-triggered ritual flags reset.");
                default:
                    player.statLife = player.statLifeMax2; player.statMana = player.statManaMax2;
                    return Reply(true, "Player health and mana restored.");
            }
        }
        catch (Exception ex)
        {
            mod.Logger.Warn("[DevBridge] " + ex.GetBaseException().Message);
            return Reply(false, ex.GetBaseException().Message);
        }
    }

    private static int FindBoss()
    {
        if (Main.gameMenu) return -1;
        for (int i = 0; i < Main.maxNPCs; i++)
            if (Main.npc[i].active && Main.npc[i].ModNPC is Boss) return i;
        return -1;
    }

    private static object BossSnapshot()
    {
        int id = FindBoss();
        return new { id, life = id >= 0 ? Main.npc[id].life : 0, lifeMax = id >= 0 ? Main.npc[id].lifeMax : 0,
            attack = id >= 0 ? ((Boss)Main.npc[id].ModNPC).DevelopmentAttack : "未召唤" };
    }

    internal static string LiveSourcePath(string embedded)
    {
        if (_liveSourceRoot == null || Main.netMode != NetmodeID.SinglePlayer) return null;
        string full = Path.GetFullPath(Path.Combine(_liveSourceRoot, embedded));
        string root = Path.GetFullPath(_liveSourceRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
    }

    private static string Reply(bool ok, string message, object data = null)
        => JsonSerializer.Serialize(new { ok, message, data });
}

public sealed class DevelopmentBridgeLifetime : ModSystem
{
    public override void OnWorldUnload()
    {
        AquariusTuning.Current = new();
    }
    public override void Unload()
    {
        AquariusTuning.Current = new();
    }
}
#endif
