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
    private record Building(string id, string name, int width, int height, int tile);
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
            var size = Generator.GetStructureDimensions(path, mod, false);
            yield return new(path, System.IO.Path.GetFileNameWithoutExtension(path), size.X, size.Y, -1);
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
        if (command == "workbench.paragraphs")
        {
            if (!Scripts(mod).Contains(id)) throw new ArgumentException("请选择有效女主脚本。");
            DialogueScriptLoader.ClearCache();
            return DialogueScriptLoader.Load(id).ParagraphList.Select(x => new { id = x.Name ?? "", index = x.Index, text = x.SayText?.Get(DialogueAPI.CurrentLanguage) ?? "" });
        }
        if (command == "workbench.place")
        {
            var building = Buildings(mod).FirstOrDefault(b => b.id == id) ?? throw new ArgumentException("建筑未注册。");
            return new { message = Place(mod, building, player, Text("side") == "left" ? -1 : 1, Flag("foundation")) };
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
                if (!DialogueAPI.Start(script, npc)) throw new InvalidOperationException("对话启动失败。");
            }
            DialogueAPI.State.TryRestoreParagraph(paragraph, paragraphIndex >= 0 ? paragraphIndex : script.GetBeginParagraph()?.Index ?? 0);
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

    private static string Place(Mod mod, Building b, Player player, int side, bool foundation)
    {
        if (b.width <= 0 || b.height <= 0) throw new ArgumentException("建筑尺寸无效。");
        int px = (int)(player.Center.X / 16), py = (int)(player.Bottom.Y / 16);
        // Search a bounded region on the requested side; never clear occupied tiles or containers.
        for (int distance = 5; distance <= 180; distance += 3)
        for (int offset = 0; offset <= 70; offset++)
        foreach (int sign in new[] { 1, -1 })
        {
            int x = side < 0 ? px - distance - b.width : px + distance;
            int bottom = py + offset * sign;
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
            if (foundation) for (int i = x; i < x + b.width; i++)
            {
                var tile = Main.tile[i, bottom];
                if (!tile.HasTile) { tile.ClearTile(); tile.HasTile = true; tile.TileType = TileID.Stone; WorldGen.SquareTileFrame(i, bottom); }
            }
            if (b.tile < 0) Generator.GenerateStructure(b.id, new Terraria.DataStructures.Point16(x, y), mod, false, false, StructureHelper.GenFlags.None);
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
            return $"已放置 {b.name}：({x}, {y})";
        }
        throw new InvalidOperationException("该侧附近没有足够连续空地和地基；可开启补地基或换一侧。");
    }
}
#endif
