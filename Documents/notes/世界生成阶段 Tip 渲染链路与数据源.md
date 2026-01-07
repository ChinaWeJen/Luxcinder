# 世界生成阶段 Tip 渲染链路与数据源

## 观察

- 世界生成/加载类“加载界面”的 tip 并非通过 `Terraria.Utils.DrawBorderStringFourWay(...)` 绘制。
- tip 的实际绘制逻辑位于 `Terraria.GameContent.UI.GameTipsDisplay.Draw()`，内部使用 `Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(...)` 绘制文本（会做换行与缩放以适配屏幕宽度/高度）。
- `Terraria.Main` 在菜单绘制流程中会调用 `Main.gameTips.Update()` 与 `Main.gameTips.Draw()`（在至少部分 `menuMode` 分支中可见，例如状态提示界面与联网状态界面分支）。
- tip 的候选池来自 `GameTipsDisplay.allTips`（`List<GameTipData>`）。`GameTipsDisplay.Update()` 会在旧 tip 过期后调用 `AddNewTip(...)` 从 `allTips` 里随机挑选一个加入 `_currentTips`，随后由 `Draw()` 渲染。
- `AddNewTip(...)` 会按输入设备过滤候选（键鼠/手柄 tip 分组），并排除上一条已显示的 tip。
- `AddNewTip(...)` 对 key 做 `Language.Exists(key)` 校验；key 不存在时会回退到 `"UI.Back"`（因此“想显示自定义 tip”至少需要对应 key 存在于语言表）。

## 结论

- tip 内容由 `Main.gameTips`（`GameTipsDisplay`）维护并从 `allTips` 候选池选取；通用绘字函数（例如 `Utils.DrawBorderStringFourWay`）不在该 tip 的调用链上。

## 证据位置（反编译可核验）

- `Terraria.GameContent.UI.GameTipsDisplay`：`Update()` / `Draw()` / `AddNewTip(...)`
- `Terraria.Main`：对 `gameTips.Update()` 与 `gameTips.Draw()` 的调用点
