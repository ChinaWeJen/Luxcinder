# LuxLifecycle（Hook/静态状态）规范

这份规范的目标是：把“散落在各处的全局副作用”（Hook、静态缓存、单例、全局资源）集中登记，确保**热重载不叠加、卸载必回收、排查可审计**。

## 1. 总规则（硬要求）

1) 任何 Hook（`On_` / `IL_` / `RuntimeDetour Hook`）都禁止“野生”安装。  
必须通过 `LuxLifecycle`（或 `LuxHooks`）注册，并且提供可回收的 `Dispose`/反注册逻辑。

2) 任何持久静态状态（`static Dictionary/List/Instance/ActiveInstance/Asset/...`）必须有回收策略。  
优先使用 `LuxLifecycle.RegisterCleanup("key", ...)` 登记清理动作。

3) Key 必须稳定且唯一（强制约定）：  
`{Area}.{Subsystem}.{Thing}`，例如：
- `Menu.WorldGenWallpaperLayer.IL_Main.DrawMenu`
- `UI.NPCChat.On_Main.GUIChatDraw`
- `UISystem.UIAssetLocator.Unload`

## 2. 推荐用法

### 2.1 事件/IL Hook（+= / -=）

用 `LuxHooks.TryInstall` 把 add/remove 绑定成一个可回收的句柄：

```csharp
LuxHooks.TryInstall(
    "UI.NPCChat.On_Main.GUIChatDraw",
    () => On_Main.GUIChatDraw += On_Main_GUIChatDraw,
    () => On_Main.GUIChatDraw -= On_Main_GUIChatDraw,
    out _);
```

同理 `IL_`：

```csharp
LuxHooks.TryInstall(
    "Menu.WorldGenWallpaperLayer.IL_Main.DrawMenu",
    () => IL_Main.DrawMenu += IL_DrawMenu,
    () => IL_Main.DrawMenu -= IL_DrawMenu,
    out _);
```

### 2.2 RuntimeDetour Hook（`new Hook(...)`）

用 `LuxLifecycle.TryInstallHook` 注册 `IDisposable`：

```csharp
LuxLifecycle.TryInstallHook(
    "Menu.WorldGenGameTipsOverride.GameTipsDisplay.Update",
    () => new Hook(update, (Action<Action<GameTipsDisplay>, GameTipsDisplay>)Hook_GameTipsUpdate),
    out _);
```

## 3. 静态状态清理

典型例子：
- UI 全局资源：`UIAssetLocator` 静态 `Asset<T>` 在卸载时置空
- UI 当前实例：`LuxUI.ActiveInstance` 在卸载时置空
- 菜单粒子池：`LuxcinderModMenu.Cinders/SmokeParticles` 在卸载时清空
- 可调参系统：`LuxTuning` 静态字典在卸载时清空

做法：在合适的 Load/初始化位置登记一次清理动作：

```csharp
LuxLifecycle.RegisterCleanup("UISystem.UIAssetLocator.Unload", UIAssetLocator.Unload);
LuxLifecycle.RegisterCleanup("UISystem.ResetLuxUIActiveInstance", () => LuxUI.ActiveInstance = null);
```

## 4. 自动检查（强烈建议作为日常流程）

运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/check-lifecycle.ps1
```

检查规则（简化版）：
- 禁止 `MonoModHooks.Add/Remove`
- 发现 `On_ +=` / `IL_ +=` / `new Hook(...)` 时，文件必须包含 `LuxHooks.TryInstall(` 或 `LuxLifecycle.TryInstallHook(`

这不是形式主义：它是防止未来再次引入“卸载不对称”的最低成本保险。

