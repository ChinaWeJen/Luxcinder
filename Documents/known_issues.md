# Known Issues

## bug1: Missing legacy mission help asset (fixed)

`Content/Menu/ModListIconGlowSystem.cs` now requests the real asset path
`Luxcinder/Content/Menu/ModManagementTextures/Help`, and
`Content/Menu/ModManagementTextures/Help.png` exists. The old
`Functions/MissionSystem/Assets/UI/Help` path remains only as a guarded fallback
for older resource layouts.

Verified by source inspection and a successful full mod build/package.

## bug2: Flow parser test references a missing script (fixed)

The test used to expect `Content/NPCs/Rania/Rania.luxscript`, which does not exist and
belongs to neither the current `.luxscript2` dialogue format nor the Flow test
fixtures. It now validates the dedicated
`Tools/FlowTests/Luxcinder.FlowScript.Tests/Fixtures/Rania.luxscript` fixture.

## bug4: 噩梦契约 / 嗜血之刃 伪 3D 放大时刀柄盖住手（遮罩已回退 2026-12-13）

**现象**：两把刀的「伪 3D」挥砍在靠近镜头（`Projectile.scale > 1`）时，刀柄/护手像素压在手和手臂上，
手像被吞掉。

**根因**：`DrawBlade` 以 `HiltX/HiltY`（刀柄握点）为 origin 把**整张 item 贴图（含刀柄）**按
`Projectile.scale` 放大；底辉还额外画到 `1.12~1.20` 倍。因为 `ModProjectile.PreDraw` 在玩家绘制之后，
放大后的刀柄必然盖住手。没有分层、也没有遮罩。

```
NightmareContractSwing.DrawBlade   Content/Projectiles/MeleeSwing/NightmareContract_Weapon/NightmareContractSwing.cs:402
BloodthirstySwing.DrawBlade        Content/Projectiles/FleshSacrificeFang/BloodthirstySwing.cs:521
```

**修复方案**（按推荐度）：

1. **分层 + 遮罩（北巷子做法）**：把贴图拆成 `刀身 / 刀柄` 两张烘焙图（或加一张 `mask`），
   刀柄用 `1 - mask` 与手合成，放大时手自然透出来。参考 `Documents/SHADER_CONVENTIONS.md`。
2. **深度裁切**：`scale` 超过阈值时只画刀身（源矩形避开刀柄），刀柄交给玩家握持姿态。
3. **绘制顺序**：`Projectile.hide = true` + `PlayerDrawLayer` 插在手臂之前画刀，让手真正压住刀柄。

**试过并回退（2026-12-13）**：`Common/Graphics/BladeLayers.cs` 做过「刀身/刀柄切两片 + 刀柄按 `near` 渐隐」，
遮罩让刀柄变透后观感不佳（柄部像被挖空），DxP 决定回退；两处 `DrawBlade` 已恢复整图绘制，辅助类已删除。

如果以后还要处理遮挡，优先考虑 **方案 3（绘制顺序：`Projectile.hide` + `PlayerDrawLayer` 在手臂之前画刀）**，
它不改变刀柄像素；遮罩方案需要先有美术认可的分层贴图（见 `Documents/SHADER_CONVENTIONS.md` 第 1 条）。

## bug3: LuxScriptLint cannot build its main-project reference (fixed)

`Tools/LuxScriptLint/LuxScriptLint.csproj` now references the standalone
`Shared/LuxScriptCore/Luxcinder.LuxScript.Core.csproj` project. The lint tool no
longer traverses the tModLoader project, so it builds as a normal .NET 8 tool.
