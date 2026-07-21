using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.Announcements;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.Net;

namespace Luxcinder.Functions.MissionSystem;
public class MissionPlayer : ModPlayer
{
    private static string GetLocalizedOrFallback(string key, string fallbackZh, string fallbackEn, params object[] args)
    {
        bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
        string fallback = isZh ? fallbackZh : fallbackEn;
        string value = Language.GetTextValue(key, args);
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
            return args != null && args.Length > 0 ? string.Format(fallback, args) : fallback;
        return value;
    }

    private const string SaveKey_WorldMissions = "missions_by_world";
    private const string SaveKey_LegacyMissions = "missions";

    private Dictionary<string, Mission> Missions = new Dictionary<string, Mission>();

    // 玩家存档按世界分片：同一玩家在不同世界的任务互不影响
    private readonly Dictionary<string, List<TagCompound>> _missionsByWorld = new();
    private List<TagCompound> _legacyMissions;
    private string _activeWorldKey;

    // 多人客户端：接收服务器全量 Mission_SyncAll 时，禁止弹“接取/完成”提示，避免进世界刷屏。
    private bool _suppressNetSyncAllPrompts;

    private static string GetCurrentWorldKey()
    {
        try
        {
            var id = Main.ActiveWorldFileData?.UniqueId;
            if (id == null || id == Guid.Empty)
                return "unknown";

            return id.Value.ToString();
        }
        catch
        {
            return "unknown";
        }
    }

    private static bool IsValidWorldKey(string worldKey)
    {
        if (string.IsNullOrWhiteSpace(worldKey) || worldKey == "unknown")
            return false;

        return !string.Equals(worldKey, Guid.Empty.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private void PersistActiveWorldMissions()
    {
        if (!IsValidWorldKey(_activeWorldKey))
            return;

        _missionsByWorld[_activeWorldKey] = SerializeMissions();
    }

    private void LoadWorldMissions(string worldKey)
    {
        Missions.Clear();

        if (!IsValidWorldKey(worldKey))
            return;

        if (!_missionsByWorld.TryGetValue(worldKey, out var missionsTag) || missionsTag == null)
        {
            // 兼容旧存档：曾经是“所有世界共用 missions”，升级后迁移到首次进入的世界
            if (_legacyMissions != null && _legacyMissions.Count > 0)
            {
                missionsTag = _legacyMissions;
                _missionsByWorld[worldKey] = missionsTag;
                _legacyMissions = null;
            }
            else
            {
                return;
            }
        }

        DeserializeMissions(missionsTag);
    }

    //public override ModPlayer NewInstance(Player entity)
    //{
    //	base.NewInstance(entity);
    //}

    //protected override bool CloneNewInstances => true;
    //public override ModPlayer Clone(Player newEntity)
    //{
    //	var missionplayer = (MissionPlayer)base.Clone(newEntity);
    //	missionplayer.Missions = new Dictionary<string, Mission>();
    //	return missionplayer;
    //}
    public override void OnEnterWorld()
    {
        // 多人客户端：任务为“世界共享”，本地玩家存档不再作为真相来源。
        // 进入世界后向服务器请求全量任务状态，然后只做 UI 镜像缓存。
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Missions.Clear();
            LuxNet.RequestMissionSyncAll(ModContent.GetInstance<Luxcinder>());
            return;
        }

        _activeWorldKey = GetCurrentWorldKey();
        MigrateLegacyPlayerMissionsToWorld();
        SyncFromWorldSystem();
    }

    internal void SyncFromWorldSystem(string? announceAcceptedMissionId = null)
    {
        var world = ModContent.GetInstance<MissionWorldSystem>();
        var entries = world.GetAllMissionSyncEntries();
        var previousStatuses = new Dictionary<string, MissionStatus>(Missions.Count, StringComparer.Ordinal);
        foreach (var kv in Missions)
            previousStatuses[kv.Key] = kv.Value.Status;

        bool suppress = _suppressNetSyncAllPrompts;
        _suppressNetSyncAllPrompts = true;
        Missions.Clear();
        foreach (var (id, status, completedByWho, completedByName, completedTick) in entries)
            ApplyNetStatus(id, status, completedByWho, completedByName, completedTick);
        _suppressNetSyncAllPrompts = suppress;

        if (string.IsNullOrWhiteSpace(announceAcceptedMissionId) ||
            !Missions.TryGetValue(announceAcceptedMissionId, out var acceptedMission))
        {
            return;
        }

        if (previousStatuses.TryGetValue(announceAcceptedMissionId, out var oldStatus) &&
            oldStatus != MissionStatus.NotAccepted)
        {
            return;
        }

        ShowMissionAcceptedUi(acceptedMission);
    }

    private void MigrateLegacyPlayerMissionsToWorld()
    {
        var world = ModContent.GetInstance<MissionWorldSystem>();
        if (world.GetAllMissionSyncEntries().Count > 0)
            return;

        if (!IsValidWorldKey(_activeWorldKey))
            return;

        LoadWorldMissions(_activeWorldKey);
        if (Missions.Count == 0)
            return;

        foreach (var mission in Missions.Values)
            world.ImportMission(mission);

        Missions.Clear();
    }

    private void ShowMissionAcceptedUi(Mission mission)
    {
        if (mission == null)
            return;

        MissionAnnouncementSystem.AnnounceAccepted(Player, mission);
        MissionPromptToastSystem.ShowAccepted(mission);

        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
        {
            try
            {
                var ui = LuxUISystem.GetUI<MissionAcceptanceLayer>();
                if (ui != null)
                {
                    ui.SetMission(mission);
                    LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
                }
            }
            catch (Exception e)
            {
                string msg = GetLocalizedOrFallback(
                    "Mods.Luxcinder.MissionSystem.Errors.OpenMissionUIFailed",
                    "打开任务界面失败：{0}",
                    "Failed to open mission UI: {0}",
                    e.Message);
                Main.NewText(msg, Color.Red);
            }
        }
    }

    public override void UpdateEquips()
    {
        //Missions.Clear();
    }

    public void AcceptMission(Mission mission)
    {
        if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
            return;

        if (Missions.ContainsKey(mission.Id))
            return;

        Missions[mission.Id] = mission;
        mission.Status = MissionStatus.InProgress; // 默认状态为进行中

        // 弹出任务接受界面
        ShowMissionAcceptedUi(mission);
    }
    public bool HasIncompletedMission()
    {
        foreach (var mission in Missions.Values)
        {
            if (mission.Status == MissionStatus.InProgress || mission.Status == MissionStatus.CanComplete)
            {
                return true; // 存在未完成的任务
            }
        }
        return false;
    }

    public bool CheckIfMissionCompleted(string missionName)
    {
        if (!Missions.ContainsKey(missionName))
        {
            return false;
        }

        if (Missions[missionName].Status == MissionStatus.Completed || Missions[missionName].CheckCanComplete(Player))
        {
            return true;
        }
        return false;
    }

    public void CompleteMission(string missionName)
    {
        if (string.IsNullOrWhiteSpace(missionName))
            return;

        if (!Missions.TryGetValue(missionName, out Mission mission) || mission == null)
            return;

        if (mission.Status == MissionStatus.Completed)
            return;

        // 只有满足条件才允许完成；这一步会把状态推进到 CanComplete。
        if (!mission.CheckCanComplete(Player))
            return;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            mission.GiveReward(Player);
            if (mission.Status == MissionStatus.Completed)
            {
                mission.LastCompletedByName = Player.name;
                mission.LastCompletedAtServerTick = Main.GameUpdateCount;
                mission.LastCompletedByWhoAmI = (byte)Player.whoAmI;
            }
        }

        string missionDisplayName = mission.Name?.Value ?? mission.Id ?? "Unknown";
        const string completedKey = "Mods.Luxcinder.MissionSystem.MissionCompletedToast";
        bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
        string completedText = Language.GetTextValue(completedKey, missionDisplayName);
        if (string.IsNullOrWhiteSpace(completedText) || string.Equals(completedText, completedKey, StringComparison.Ordinal))
            completedText = isZh ? $"任务「{missionDisplayName}」已完成！" : $"Mission [{missionDisplayName}] completed!";
        Main.NewText(completedText, Color.Lime);
        MissionPromptToastSystem.ShowCompleted(mission);
    }

    // --- 任务状态检查辅助方法 ---
    public bool IsMissionAccepted(string id)
    {
        return Missions.ContainsKey(id);
    }

    public bool IsMissionCompleted(string id)
    {
        return Missions.ContainsKey(id) && Missions[id].Status == MissionStatus.Completed;
    }

    public bool IsMissionCanComplete(string missionId)
    {
        if (!Missions.ContainsKey(missionId))
            return false;
        var mission = Missions[missionId];

        // 多人客户端：CanComplete 由服务器评估并同步，客户端不要用本地库存“猜”，否则剧情会分叉。
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return mission.Status == MissionStatus.CanComplete;

        return mission.CheckCanComplete(Player); // This updates status to CanComplete if true
    }

    /// <summary>
    /// 获取第一个未完成的任务（状态为 InProgress 或 CanComplete）
    /// </summary>
    /// <returns>返回第一个未完成的任务，如果没有未完成的任务则返回 null</returns>
    public Mission GetFirstIncompleteMission()
    {
        return Missions.Values.FirstOrDefault(m =>
            m.Status == MissionStatus.InProgress || m.Status == MissionStatus.CanComplete);
    }

    /// <summary>
    /// 获取指定 ID 的任务对象
    /// </summary>
    /// <param name="id">任务 ID</param>
    /// <returns>返回对应的任务对象，如果不存在则返回 null</returns>
    public Mission GetMission(string id)
    {
        return Missions.TryGetValue(id, out var mission) ? mission : null;
    }

    /// <summary>
    /// 获取所有任务的只读集合
    /// </summary>
    /// <returns>返回所有任务的可枚举集合</returns>
    public IEnumerable<Mission> GetAllMissions()
    {
        return Missions.Values;
    }

    /// <summary>
    /// 获取所有未完成的任务（状态为 InProgress 或 CanComplete）
    /// </summary>
    /// <returns>返回所有未完成任务的集合</returns>
    public IEnumerable<Mission> GetIncompleteMissions()
    {
        return Missions.Values.Where(m =>
            m.Status == MissionStatus.InProgress || m.Status == MissionStatus.CanComplete);
    }

    /// <summary>
    /// 获取任务总数
    /// </summary>
    /// <returns>返回任务总数</returns>
    public int GetMissionCount()
    {
        return Missions.Count;
    }

    public void ApplyNetStatus(string id, MissionStatus status, byte completedByWho = 255, string completedByName = "", ulong completedTick = 0)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        bool existed = Missions.TryGetValue(id, out Mission mission) && mission != null;
        MissionStatus oldStatus = existed ? mission.Status : MissionStatus.NotAccepted;

        if (!existed)
        {
            mission = MissionRegistry.CreateMission(id) ?? new Mission { Id = id };
            Missions[id] = mission;
        }

        mission.Status = status;
        if (status == MissionStatus.Completed || !string.IsNullOrWhiteSpace(completedByName) || completedTick != 0)
        {
            mission.LastCompletedByWhoAmI = completedByWho;
            mission.LastCompletedByName = completedByName ?? string.Empty;
            mission.LastCompletedAtServerTick = completedTick;
        }

        // 多人客户端：当任务在运行中被“接取/完成”时，弹屏幕左侧提示条。
        // 注意：SyncAll（进世界全量同步）不弹，避免刷屏。
        if (Main.netMode == NetmodeID.MultiplayerClient && !_suppressNetSyncAllPrompts)
        {
            if (!existed && (status == MissionStatus.InProgress || status == MissionStatus.CanComplete))
                MissionPromptToastSystem.ShowAccepted(mission);
            else if (oldStatus != MissionStatus.Completed && status == MissionStatus.Completed)
                MissionPromptToastSystem.ShowCompleted(mission);
        }
    }

    internal void BeginNetSyncAll()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            _suppressNetSyncAllPrompts = true;
    }

    internal void EndNetSyncAll()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            _suppressNetSyncAllPrompts = false;
    }

    /// <summary>
    /// 多人客户端：接收服务器的全量同步前，先清空本地镜像。
    /// </summary>
    public void ClearMissionsForNetSync()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        Missions.Clear();
    }

    /// <summary>
    /// 调试：清空当前世界的任务数据（仅单机：任务存档在玩家存档里）。
    /// </summary>
    public void DebugResetAllMissionsForCurrentWorld()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;

        Missions.Clear();

        // 让存档立刻反映清空结果，避免“退出重进又回来了”。
        PersistActiveWorldMissions();
    }

    /// <summary>
    /// 调试：强制设置当前世界某个任务状态（仅单机）。
    /// - Completed：不发奖励、不扣材料，仅用于跳阶段/测 UI
    /// - NotAccepted：从列表移除（等价于未接取）
    /// </summary>
    public void DebugSetMissionStatusForCurrentWorld(string missionId, MissionStatus status)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;

        if (string.IsNullOrWhiteSpace(missionId))
            return;

        if (status == MissionStatus.NotAccepted)
        {
            Missions.Remove(missionId);
            PersistActiveWorldMissions();
            return;
        }

        if (!Missions.TryGetValue(missionId, out var mission) || mission == null)
        {
            mission = MissionRegistry.CreateMission(missionId) ?? new Mission { Id = missionId };
            Missions[missionId] = mission;
        }

        mission.Status = status;
        if (status == MissionStatus.Completed)
        {
            mission.LastCompletedByWhoAmI = (byte)Player.whoAmI;
            mission.LastCompletedByName = Player.name ?? string.Empty;
            mission.LastCompletedAtServerTick = Main.GameUpdateCount;
        }

        PersistActiveWorldMissions();
    }

    // --- 存档与读取 ---
    public override void SaveData(TagCompound tag)
    {
        // 任务进度由 MissionWorldSystem 写入世界存档。玩家存档在退出到主菜单时可能带着
        // 空的 Missions 再次触发 SaveData，会把旧版玩家分片覆盖成空列表。
        return;
    }

    public override void LoadData(TagCompound tag)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Missions.Clear();
            _missionsByWorld.Clear();
            _legacyMissions = null;
            _activeWorldKey = null;
            return;
        }

        Missions.Clear();
        _missionsByWorld.Clear();
        _legacyMissions = null;
        _activeWorldKey = null;

        if (tag.ContainsKey(SaveKey_WorldMissions))
        {
            var worldsTag = tag.GetList<TagCompound>(SaveKey_WorldMissions);
            foreach (var worldTag in worldsTag)
            {
                if (!worldTag.ContainsKey("world") || !worldTag.ContainsKey("missions"))
                    continue;

                var world = worldTag.GetString("world");
                var missions = worldTag.GetList<TagCompound>("missions")?.ToList() ?? new List<TagCompound>();

                if (!IsValidWorldKey(world))
                    continue;

                _missionsByWorld[world] = missions;
            }
        }

        if (tag.ContainsKey(SaveKey_LegacyMissions))
        {
            _legacyMissions = tag.GetList<TagCompound>(SaveKey_LegacyMissions)?.ToList();
        }

        if (false && tag.ContainsKey("missions"))
        {
            var missionsTag = tag.GetList<TagCompound>("missions");
            var invalidIds = new List<string>();
            foreach (var missionTag in missionsTag)
            {
                string id = missionTag.GetString("id");

                // 检查任务是否已注册（防止僵尸任务）
                // 注意：这里我们只在任务是新任务（通过Registry创建）时才进行校验
                // 对于存档中已有的任务，如果Registry中不存在，说明该任务已被删除
                if (!MissionRegistry.IsMissionRegistered(id))
                {
                    string msg = GetLocalizedOrFallback(
                        "Mods.Luxcinder.MissionSystem.Errors.ClearedInvalidMission",
                        "[任务系统] 已清理无效任务：{0}",
                        "[MissionSystem] Cleared invalid mission: {0}",
                        id);
                    Main.NewText(msg, Color.Gray);
                    invalidIds.Add(id);
                    continue;
                }

                Mission mission = new Mission();
                mission.Id = id;
                mission.Name = Language.GetText(missionTag.GetString("name"));
                mission.Description = Language.GetText(missionTag.GetString("description"));
                mission.Status = (MissionStatus)missionTag.Get<int>("status");
                mission.LastCompletedByName = missionTag.ContainsKey("completedBy") ? missionTag.GetString("completedBy") : string.Empty;
                if (missionTag.ContainsKey("completedTick"))
                    mission.LastCompletedAtServerTick = (ulong)missionTag.Get<long>("completedTick");
                mission.LastCompletedByWhoAmI = 255;
                var condProgress = missionTag.GetList<TagCompound>("condProgress");

                for (int i = 0; i < condProgress.Count; i++)
                {
                    string type = condProgress[i].GetString("type");
                    Type condType = Type.GetType(type);
                    if (condType != null)
                    {
                        MissionCondition condition = (MissionCondition)Activator.CreateInstance(condType);
                        condition.Load(condProgress[i].Get<TagCompound>("content"));
                        mission.Conditions.Add(condition);
                    }
                    else
                    {
                        string msg = GetLocalizedOrFallback(
                            "Mods.Luxcinder.MissionSystem.Errors.FailedToLoadConditionType",
                            "[任务系统] 无法加载条件类型：{0}（任务 {1}）",
                            "[MissionSystem] Failed to load condition type: {0} for mission {1}",
                            type,
                            id);
                        Main.NewText(msg, Color.Red);
                    }
                }
                Missions.Add(mission.Id, mission);
            }

            // (清理逻辑已经在循环中通过 continue 处理了，不需要额外操作，但如果需要统计可以保留 list)
        }
    }

    private List<TagCompound> SerializeMissions()
    {
        var missionsTag = new List<TagCompound>();
        foreach (var mission in Missions.Values)
        {
            var missionTag = new TagCompound
            {
                ["id"] = mission.Id,
                ["status"] = (int)mission.Status,
                ["name"] = mission.Name.Key,
                ["description"] = mission.Description.Key,
                ["completedBy"] = mission.LastCompletedByName ?? string.Empty,
                ["completedTick"] = (long)mission.LastCompletedAtServerTick
            };

            var condProgress = new List<TagCompound>();
            foreach (var cond in mission.Conditions)
            {
                TagCompound tagCond = new TagCompound();
                tagCond["type"] = cond.GetType().FullName;
                TagCompound conditionContent = new TagCompound();
                cond.Save(conditionContent);
                tagCond["content"] = conditionContent;
                condProgress.Add(tagCond);
            }
            missionTag["condProgress"] = condProgress;

            missionsTag.Add(missionTag);
        }

        return missionsTag;
    }

    private void DeserializeMissions(List<TagCompound> missionsTag)
    {
        Missions.Clear();
        if (missionsTag == null)
            return;

        foreach (var missionTag in missionsTag)
        {
            string id = missionTag.GetString("id");
            if (!MissionRegistry.IsMissionRegistered(id))
            {
                string msg = GetLocalizedOrFallback(
                    "Mods.Luxcinder.MissionSystem.Errors.ClearedInvalidMission",
                    "[任务系统] 已清理无效任务：{0}",
                    "[MissionSystem] Cleared invalid mission: {0}",
                    id);
                Main.NewText(msg, Color.Gray);
                continue;
            }

            Mission mission = new Mission();
            mission.Id = id;
            mission.Name = Language.GetText(missionTag.GetString("name"));
            mission.Description = Language.GetText(missionTag.GetString("description"));
            mission.Status = (MissionStatus)missionTag.Get<int>("status");
            mission.LastCompletedByName = missionTag.ContainsKey("completedBy") ? missionTag.GetString("completedBy") : string.Empty;
            if (missionTag.ContainsKey("completedTick"))
                mission.LastCompletedAtServerTick = (ulong)missionTag.Get<long>("completedTick");
            mission.LastCompletedByWhoAmI = 255;
            var condProgress = missionTag.GetList<TagCompound>("condProgress");

            for (int i = 0; i < condProgress.Count; i++)
            {
                string type = condProgress[i].GetString("type");
                Type condType = Type.GetType(type);
                if (condType != null)
                {
                    MissionCondition condition = (MissionCondition)Activator.CreateInstance(condType);
                    condition.Load(condProgress[i].Get<TagCompound>("content"));
                    mission.Conditions.Add(condition);
                }
                else
                {
                    string msg = GetLocalizedOrFallback(
                        "Mods.Luxcinder.MissionSystem.Errors.FailedToLoadConditionType",
                        "[任务系统] 无法加载条件类型：{0}（任务 {1}）",
                        "[MissionSystem] Failed to load condition type: {0} for mission {1}",
                        type,
                        id);
                    Main.NewText(msg, Color.Red);
                }
            }

            Missions.Add(mission.Id, mission);
        }
    }
}
