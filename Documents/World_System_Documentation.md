# 世界系统文档 (World System Documentation)

本文档介绍了 `Luxcinder` 模组中的世界系统 (`LuxcinderWorld`)。该系统主要用于存储和管理与存档绑定的全局进度数据，例如 Boss 的击杀状态。

> **相关文档**:
> - [Arch.md](Arch.md) - 返回完整项目架构
> - [Mission_System_Documentation.md](Mission_System_Documentation.md) - 任务系统会使用世界标记作为条件

## 1. 系统概览 (System Overview)

`LuxcinderWorld` 类继承自 `ModSystem`，是 tModLoader 用于处理世界数据的标准方式。它负责在世界加载、保存以及网络同步时维护特定的状态标志。

*   **文件位置**: `Content/World/LuxcinderWorld.cs`
*   **命名空间**: `Luxcinder`

## 2. 核心功能 (Core Features)

### 2.1 Boss 击杀状态 (Boss Downed Flags)

目前系统维护了以下 Boss 的击杀状态 (均为 `public static bool`)：

*   `downedFrostBitingWorm`: 霜噬蠕虫 (Frost Biting Worm)
*   `downedEndDemon`: 终焉恶魔 (End Demon)
*   `downedFleshSacrificedFang`: 血肉祭牙 (Flesh Sacrificed Fang)
*   `downedGoddessDimLight`: 黯光女神 (Goddess Dim Light)
*   `downedLightEclipseEye`: 光蚀之眼 (Light Eclipse Eye)
*   `downedNightmareCorruption`: 梦魇腐化 (Nightmare Corruption)
*   `downedSolarChariot`: 太阳战车 (Solar Chariot)

这些变量是静态的，因此可以在模组的任何地方直接访问。

### 2.2 数据持久化 (Data Persistence)

系统通过以下方法实现数据的保存与读取：

*   **`OnWorldLoad()`**: 在世界加载时将所有标志重置为 `false`，防止状态污染。
*   **`SaveWorldData(TagCompound tag)`**: 将为 `true` 的标志写入存档文件。
*   **`LoadWorldData(TagCompound tag)`**: 从存档文件中读取标志状态。

### 2.3 网络同步 (Netcode)

为了确保多人模式下客户端与服务器的数据一致，系统实现了以下方法：

*   **`NetSend(BinaryWriter writer)`**: 使用 `BitsByte` 高效地将布尔值打包并发送给客户端。
*   **`NetReceive(BinaryReader reader)`**: 接收并解包数据，更新客户端的本地状态。

## 3. 使用示例 (Usage Examples)

### 3.1 检查 Boss 是否已被击败

在编写 NPC 生成条件、掉落规则或对话逻辑时，可以直接读取这些静态变量：

```csharp
using Luxcinder;

// ...

if (LuxcinderWorld.downedEndDemon)
{
    // 如果终焉恶魔已被击败，执行相关逻辑
    shop.Add(new Item(ModContent.ItemType<SomePowerfulItem>()));
}
```

### 3.2 标记 Boss 为已击败

通常在 Boss 的 `OnKill` 方法中设置这些标志。**注意**：修改标志后，tModLoader 会自动处理存档保存，但如果在多人模式下改变状态，通常还需要手动发送网络包来通知其他玩家（虽然 `ModSystem.NetSend` 主要用于刚进服时的同步，实时状态变更通常由 NPC 的 `OnKill` 自动广播或通过单独的数据包处理，但对于简单的 Boss 击杀标记，修改这个静态变量是第一步）。

```csharp
public override void OnKill()
{
    // 标记 Boss 已被击败
    if (!LuxcinderWorld.downedEndDemon)
    {
        LuxcinderWorld.downedEndDemon = true;
        // 如果需要立即同步给其他人（通常 tModLoader 的 BossDowned 机制会自动处理，
        // 但自定义的世界字段可能需要显式同步，视具体实现而定）
    }
}
```
