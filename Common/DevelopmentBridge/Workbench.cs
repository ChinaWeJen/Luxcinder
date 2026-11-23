#if !LUXCINDER_PRODUCTION
using System;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Content.MainDialogueSystem.Scripting;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Generator = StructureHelper.API.Generator;

namespace Luxcinder.DevelopmentBridge;

internal static class Workbench
{
    private record Building(string id, string name, int width, int height, int tile, StructureHelper.Models.StructureData data = null);
    private static StructureHelper.Models.StructureData ReadStructure(Mod mod, string path)
    {
        string local = DevEndpoint.LiveSourcePath(path);
        using var stream = local != null ? System.IO.File.OpenRead(local) : mod.GetFileStream(path, false);
        using var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress);
        using var reader = new System.IO.BinaryReader(gzip);
        return StructureHelper.Models.StructureData.FromStream(reader);
    }
    private static IEnumerable<Building> Buildings(Mod mod)
    {
        foreach (var tile in mod.GetContent<ModTile>())
        {
            if (!(tile.GetType().Namespace ?? "").Contains(".Tiles.Building")) continue;
            var data = TileObjectData.GetTileData(tile.Type, 0);
            if (data != null) yield return new(tile.Name, Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Tiles." + tile.Name + ".MapEntry"), data.Width, data.Height, tile.Type);
        }
        foreach (string path in mod.GetFileNames().Where(p => p.EndsWith(".shstruct", StringComparison.OrdinalIgnoreCase)))
        {
            var data = ReadStructure(mod, path);
            yield return new(path, System.IO.Path.GetFileNameWithoutExtension(path), data.width, data.height, -1, data);
        }
    }
    private static string[] Scripts(Mod mod) => mod.GetFileNames().Where(p => p.StartsWith(RaniaStoryFlow.DialoguePath, StringComparison.OrdinalIgnoreCase)
        && p.EndsWith(".luxscript2", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToArray();

    internal static object Catalog(Mod mod) => new
    {
        buildings = Buildings(mod).Select(b => new { b.id, name = b.name.StartsWith("Mods.") ? b.id : b.name, b.width, b.height }),
        scripts = Scripts(mod),
        missions = MissionRegistry.AllMissionIds.Select(id => MissionRegistry.CreateMission(id)).Where(m => m != null)
            .OrderBy(m => m.OrderInChapter).Select(m => new { id = m.Id, name = m.Name?.Value ?? m.Id }),
        stages = RaniaStoryFlow.Definition.Stages.Select(s => new { id = s.Id, s.Script }),
    };

    internal static object Status() => new
    {
        script = DialogueAPI.State?.Script?.SourcePath ?? "—",
        paragraph = DialogueAPI.CurrentParagraph?.Name ?? "—",
        stage = RaniaStoryFlow.SelectStage(Main.LocalPlayer)?.Id ?? "进行中",
        buildingTest = BuildingTestArea.Status,
        codeReload = ModContent.GetInstance<CodeReloadSystem>().WorkbenchStatus(),
        preview = DevelopmentPreviewSystem.Kind,
        missions = MissionRegistry.AllMissionIds.Select(id => new { id, status = (MissionAPI.Get(id)?.Status ?? MissionStatus.NotAccepted).ToString() }),
    };

    internal static object Execute(Mod mod, string command, JsonElement p)
    {
        string Text(string key) => p.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "";
        bool Flag(string key) => p.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;
        var player = Main.LocalPlayer;
        var world = ModContent.GetInstance<MissionWorldSystem>();
        string id = Text("id");
        if (command == "workbench.status") return Status();
        if (command == "workbench.catalog") return Catalog(mod);
        if (command == "workbench.code-rebuild")
            return new { message = ModContent.GetInstance<CodeReloadSystem>().RequestRebuild() };
        if (command == "workbench.code-replay-cancel")
            return new { message = ModContent.GetInstance<CodeReloadSystem>().CancelReplay() };
        if (command is "workbench.boss-replay" or "workbench.code-replay")
        {
            var boss = Main.npc.FirstOrDefault(n => n != null && n.active && n.ModNPC is Content.NPCs.Bosses.AquariusMirus.AquariusMirus);
            if (boss?.ModNPC is not Content.NPCs.Bosses.AquariusMirus.AquariusMirus aquarius)
                throw new InvalidOperationException("请先召唤幽海神像。");
            var reload = ModContent.GetInstance<CodeReloadSystem>();
            if (command == "workbench.code-replay") return new { message = reload.QueueReplay(aquarius, id) };
            reload.CancelReplay();
            return new { message = aquarius.DevelopmentReplay(id) };
        }
        if (command == "workbench.preview")
            return new { message = DevelopmentPreviewSystem.Start(id, player.Center + new Vector2(0, -150)) };
        if (command == "workbench.preview-stop") { DevelopmentPreviewSystem.Stop(); return new { message = "特效预览已停止" }; }
        if (command == "workbench.paragraphs")
        {
            if (!Scripts(mod).Contains(id)) throw new ArgumentException("请选择有效女主脚本。");
            return DialogueScriptLoader.Load(id).ParagraphList.Select(x => new { id = x.Name ?? "", index = x.Index, text = x.SayText?.Get(DialogueAPI.CurrentLanguage) ?? "" });
        }
        if (command == "workbench.test-restore") { BuildingTestArea.Restore(); return new { message = "测试区已恢复原始方块；测试区内箱子、实体和物品数据已清除" }; }
        if (command == "workbench.place" || command == "workbench.test-place" || command == "workbench.test-replay")
        {
            var building = Buildings(mod).FirstOrDefault(b => b.id == id) ?? throw new ArgumentException("建筑未注册。");
            Point? origin = null;
            if (command == "workbench.test-replay")
            { origin = BuildingTestArea.Origin; BuildingTestArea.Restore(); }
            return new { message = Place(mod, building, player, Text("side") == "left" ? -1 : 1, Flag("foundation"), command != "workbench.place", origin) };
        }
        if (command == "workbench.dialogue-stop") { DialogueAPI.Close(); return new { message = "已停止对话" }; }
        if (command == "workbench.dialogue-reset")
        {
            DialogueAPI.Close();
            int type = ModContent.NPCType<Rania>();
            DialogueProgressSystem.ResetClientStateForNpc(type);
            int removed = ModContent.GetInstance<DialogueProgressWorldSystem>().ClearAllForNpc(type);
            // Script selection is driven by mission progress, independently of paragraph checkpoints.
            foreach (string missionId in RaniaStoryFlow.Definition.Stages
                .SelectMany(stage => new[] { stage.AcceptMission, stage.CompleteMission })
                .Where(missionId => !string.IsNullOrEmpty(missionId)).Distinct())
                world.DebugSetMissionStatus(missionId, MissionStatus.NotAccepted);
            LuxcinderWorld.raniaPhase1FollowupSeen = false;
            LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn = false;
            LuxcinderWorld.raniaHelpBookScienceTechTurnedIn = false;
            LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn = false;
            LuxcinderWorld.raniyaGuideHandbookIssued = false;
            return new { message = $"女主剧情已回到初次见面；已清除 {removed} 条断点及关联任务进度" };
        }
        if (command == "workbench.dialogue-reload")
        {
            string activePath = DialogueAPI.State?.Script?.SourcePath;
            if (string.IsNullOrEmpty(activePath)) activePath = id;
            if (!Scripts(mod).Contains(activePath)) throw new ArgumentException("请先播放或选择女主脚本。");
            string name = DialogueAPI.CurrentParagraph?.Name ?? "";
            int currentIndex = DialogueAPI.CurrentParagraph?.Index ?? 0;
            // Validate before closing: rejected edits leave both the active dialogue and cache intact.
            var updated = DialogueScriptLoader.ReloadDevelopment(activePath, mod);
            if ((!string.IsNullOrEmpty(name) && updated.GetParagraph(name) == null)
                || (string.IsNullOrEmpty(name) && currentIndex >= updated.ParagraphList.Count))
                throw new ArgumentException("当前段落已删除；请选择新段落后播放。");
            using var replay = JsonDocument.Parse(JsonSerializer.Serialize(new { id = activePath, paragraph = name, index = currentIndex }));
            return Execute(mod, "workbench.dialogue-start", replay.RootElement);
        }
        if (command == "workbench.dialogue-start" || command == "workbench.dialogue-jump")
        {
            if (!Scripts(mod).Contains(id)) throw new ArgumentException("请选择有效女主脚本。");
            var script = DialogueScriptLoader.Load(id);
            string paragraph = Text("paragraph");
            int paragraphIndex = p.TryGetProperty("index", out var number) && number.TryGetInt32(out int selectedIndex) ? selectedIndex : -1;
            if (paragraph.Length > 0 && script.GetParagraph(paragraph) == null) throw new ArgumentException("段落不存在。");
            if (paragraphIndex < -1 || paragraphIndex >= script.ParagraphList.Count) throw new ArgumentException("段落序号无效。");
            if (command == "workbench.dialogue-start" || DialogueAPI.State?.Script?.SourcePath != script.SourcePath)
            {
                int type = ModContent.NPCType<Rania>();
                var npc = Main.npc.FirstOrDefault(n => n != null && n.active && n.type == type);
                if (npc == null)
                {
                    int index = NPC.NewNPC(player.GetSource_Misc("DevelopmentWorkbench"), (int)player.Center.X + 96, (int)player.Bottom.Y, type);
                    if (index >= Main.maxNPCs) throw new InvalidOperationException("没有空闲 NPC 槽位。");
                    npc = Main.npc[index];
                }
                DialogueAPI.Close();
                if (!DialogueAPI.StartAt(script, npc, paragraph, paragraphIndex >= 0 ? paragraphIndex : script.GetBeginParagraph()?.Index ?? 0))
                    throw new InvalidOperationException("对话启动失败。");
            }
            else DialogueAPI.JumpTo(paragraph, paragraphIndex >= 0 ? paragraphIndex : script.GetBeginParagraph()?.Index ?? 0);
            Main.npcChatText = DialogueAPI.GetCurrentText();
            return new { message = "对话已定位：" + (DialogueAPI.CurrentParagraph?.Name ?? "起始段落") };
        }
        if (command == "workbench.mission-status")
        {
            if (!MissionRegistry.IsMissionRegistered(id) || !Enum.TryParse<MissionStatus>(Text("status"), out var status) || !Enum.IsDefined(status))
                throw new ArgumentException("任务或状态无效。");
            DialogueAPI.Close();
            world.DebugSetMissionStatus(id, status, -1);
            return new { message = "任务状态已更新（不发奖励）" };
        }
        if (command == "workbench.story-jump")
        {
            var stages = RaniaStoryFlow.Definition.Stages;
            int index = stages.ToList().FindIndex(s => s.Id == id);
            if (index < 0) throw new ArgumentException("剧情节点不存在。");
            DialogueAPI.Close();
            DialogueProgressSystem.ResetClientStateForNpc(ModContent.NPCType<Rania>());
            ModContent.GetInstance<DialogueProgressWorldSystem>().ClearAllForNpc(ModContent.NPCType<Rania>());
            foreach (var s in stages.Where(s => !string.IsNullOrEmpty(s.AcceptMission)))
                world.DebugSetMissionStatus(s.AcceptMission, MissionStatus.NotAccepted);
            for (int i = 0; i < index; i++)
                if (!string.IsNullOrEmpty(stages[i].AcceptMission)) world.DebugSetMissionStatus(stages[i].AcceptMission, MissionStatus.Completed);
            // The selected transition must be ready, not completed, so normal dialogue can consume it.
            if (!string.IsNullOrEmpty(stages[index].CompleteMission)) world.DebugSetMissionStatus(stages[index].CompleteMission, MissionStatus.CanComplete);
            LuxcinderWorld.raniaPhase1FollowupSeen = index > 0;
            return new { message = "已同步剧情任务至 " + id + "；所需携带物仍按正常剧情检查" };
        }
        if (command == "workbench.reset-all")
        {
            DialogueAPI.Close();
            world.DebugResetAllMissions();
            TaskDebugActions.ResetRaniaWorldFlags();
            DialogueProgressSystem.ResetClientStateForNpc(ModContent.NPCType<Rania>());
            ModContent.GetInstance<DialogueProgressWorldSystem>().ClearAllForNpc(ModContent.NPCType<Rania>());
            return new { message = "任务、女主剧情标记和对话断点已重置" };
        }
        throw new ArgumentException("未知工作台命令。");
    }

    private static string Place(Mod mod, Building b, Player player, int side, bool foundation, bool test = false, Point? origin = null)
    {
        if (b.width <= 0 || b.height <= 0) throw new ArgumentException("建筑尺寸无效。");
        if (test && BuildingTestArea.Active) throw new InvalidOperationException("已有测试区，请选择重放或恢复测试区。");
        int px = (int)(player.Center.X / 16), py = (int)(player.Bottom.Y / 16);
        // Search a bounded region on the requested side; never clear occupied tiles or containers.
        for (int distance = 5; distance <= 180; distance += 3)
        for (int offset = 0; offset <= 70; offset++)
        foreach (int sign in new[] { 1, -1 })
        {
            if (origin.HasValue && (distance != 5 || offset != 0 || sign != 1)) continue;
            int x = origin?.X ?? (side < 0 ? px - distance - b.width : px + distance);
            int bottom = origin.HasValue ? origin.Value.Y + b.height : py + offset * sign;
            int y = bottom - b.height;
            if (x < 10 || y < 10 || x + b.width >= Main.maxTilesX - 10 || bottom + 1 >= Main.maxTilesY - 10) continue;
            bool fits = true;
            for (int i = x; i < x + b.width && fits; i++)
            {
                if (!foundation && !WorldGen.SolidTile(i, bottom)) fits = false;
                if (foundation && Main.tile[i, bottom].HasTile && !WorldGen.SolidTile(i, bottom)) fits = false;
                if (!fits) break;
                for (int j = y; j < bottom; j++) if (Main.tile[i, j].HasTile || Main.tile[i, j].LiquidAmount > 0) { fits = false; break; }
            }
            if (!fits) continue;
            if (test) BuildingTestArea.Capture(x, y, b.width, b.height);
            try
            {
            if (foundation) for (int i = x; i < x + b.width; i++)
            {
                var tile = Main.tile[i, bottom];
                if (!tile.HasTile) { tile.ClearTile(); tile.HasTile = true; tile.TileType = TileID.Stone; WorldGen.SquareTileFrame(i, bottom); }
            }
            if (b.tile < 0) Generator.GenerateFromData(b.data, new Terraria.DataStructures.Point16(x, y), false, StructureHelper.GenFlags.None);
            else
            {
                var data = TileObjectData.GetTileData(b.tile, 0);
                for (int i = 0; i < b.width; i++)
                for (int j = 0, frameY = 0; j < b.height; frameY += data.CoordinateHeights[j] + data.CoordinatePadding, j++)
                {
                    var tile = Main.tile[x + i, y + j];
                    tile.ClearTile();
                    tile.HasTile = true; tile.TileType = (ushort)b.tile;
                    tile.TileFrameX = (short)(i * (data.CoordinateWidth + data.CoordinatePadding)); tile.TileFrameY = (short)frameY;
                }
                TileLoader.PlaceInWorld(x + data.Origin.X, y + data.Origin.Y, new Item { createTile = b.tile });
            }
            return $"已{(test ? "在测试区" : "")}放置 {b.name}：({x}, {y})";
            }
            catch { if (test && BuildingTestArea.Active) BuildingTestArea.Restore(); throw; }
        }
        throw new InvalidOperationException("该侧附近没有足够连续空地和地基；可开启补地基或换一侧。");
    }
}
#endif
