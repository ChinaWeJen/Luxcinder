# 恶言轻弓（MaliceWhisperBow）实现计划

## 概述

添加一把新武器 **恶言轻弓**，属于 `Content/Items/BOSS_Booty/NightmareCore` 系列。该武器具有独特的"溃烂"debuff 系统和蓄力机制。

---

## 需求分析

### 基础属性
- **伤害**: 18
- **射速**: useTime = 9
- **弹速**: 9 方块/秒 = 9 * 16 = 144 像素/秒 ≈ 2.4 像素/帧（60fps），实际设置 `shootSpeed = 9f`
- **特殊功能**: 将任意箭矢转化为污魇箭发射

### 污魇箭系统
- **贴图**: 使用 `4.png` 作为射弹贴图
- **需要制作**: 创建对应的箭矢物品
- **溃烂 debuff 机制**:
  - 命中敌人造成 5 秒溃烂（计数器系统）
  - 多次命中提升层数并重置计时，最高 5 层
  - 持续过程中每 `25 / 层数` 帧造成 1 点伤害
  - 5 层时直接结算产生 `5 × 武器伤害` 点伤害

### 右键蓄力机制
- 右键长按蓄力
- 消耗玩家少量生命值
- 发射**强化污魇箭**:
  - 受重力影响较小
  - 弹速更快
  - 轻微追踪能力
  - 命中带有溃烂的敌人时：造成 10 倍结算伤害并清除溃烂

---

## 文件结构

```
Content/
├── Items/
│   └── BOSS_Booty/
│       └── NightmareCore/
│           ├── MaliceWhisperBow.cs          # 弓武器
│           ├── MaliceWhisperBow.png         # 弓贴图（从 3 (1).png 移动）
│           ├── CorruptedFilthArrow.cs       # 污魇箭物品（弹药）
│           └── CorruptedFilthArrow.png      # 箭矢物品贴图
├── Projectiles/
│   └── NightmareCore/
│       ├── CorruptedFilthArrowProjectile.cs     # 污魇箭射弹
│       ├── CorruptedFilthArrowProjectile.png    # 射弹贴图（从 4.png 移动）
│       ├── EnhancedCorruptedFilthArrow.cs       # 强化污魇箭射弹
│       └── EnhancedCorruptedFilthArrow.png      # 复用或修改贴图
└── Buffs/
    └── DecayDebuff.cs                       # 溃烂 debuff（可选，主要用计数器实现）
```

---

## 详细实现步骤

### 步骤 1: 移动贴图文件

| 源文件 | 目标位置 |
|--------|----------|
| `3 (1).png` | `Content/Items/BOSS_Booty/NightmareCore/MaliceWhisperBow.png` |
| `4.png` | `Content/Projectiles/NightmareCore/CorruptedFilthArrowProjectile.png` |

### 步骤 2: 创建溃烂系统（DecaySystem）

使用 `GlobalNPC` 实现溃烂计数器系统：

```csharp
// 溃烂数据结构
public class DecayData
{
    public int Stacks;           // 当前层数 (1-5)
    public int Timer;            // 剩余时间（帧）
    public int DamageTimer;      // 伤害计时器
    public int WeaponDamage;     // 武器基础伤害（用于结算）
}
```

**核心逻辑**:
- `OnHitByProjectile`: 检测污魇箭命中，增加/刷新溃烂层数
- `PostAI`: 每帧更新溃烂计时器，处理持续伤害和 5 层结算

### 步骤 3: 创建污魇箭物品（CorruptedFilthArrow）

```csharp
public class CorruptedFilthArrow : ModItem
{
    // 作为弹药使用
    // 可堆叠 999
    // 添加合成配方
}
```

### 步骤 4: 创建污魇箭射弹（CorruptedFilthArrowProjectile）

```csharp
public class CorruptedFilthArrowProjectile : ModProjectile
{
    // aiStyle = 1（箭矢 AI）
    // 命中时触发溃烂系统
    // 紫色粒子效果
}
```

### 步骤 5: 创建强化污魇箭射弹（EnhancedCorruptedFilthArrow）

```csharp
public class EnhancedCorruptedFilthArrow : ModProjectile
{
    // 降低重力影响：Projectile.ai[0] 控制
    // 更快弹速
    // 轻微追踪：使用 Lerp 转向
    // 命中时检查溃烂层数，触发 10 倍结算
}
```

### 步骤 6: 创建恶言轻弓（MaliceWhisperBow）

```csharp
public class MaliceWhisperBow : ModItem
{
    // 基础属性设置
    // ModifyShootStats: 将所有箭矢转化为污魇箭
    // AltFunctionUse: 启用右键功能
    // CanUseItem: 区分左键/右键行为
    // Shoot: 处理蓄力和发射逻辑
}
```

**蓄力机制实现**:
- 使用 `player.channel` 检测持续按住
- 使用 `Item.useTime` 控制蓄力时间
- 蓄力完成后消耗生命值（建议 5-10 点）
- 发射强化污魇箭

---

## 数值平衡

| 参数 | 数值 | 说明 |
|------|------|------|
| 弓伤害 | 18 | 基础伤害 |
| 射速 | 9 | useTime/useAnimation |
| 弹速 | 9f | shootSpeed |
| 溃烂持续时间 | 300 帧（5秒） | |
| 溃烂最大层数 | 5 | |
| 溃烂 DoT | 1 点/`25/层数`帧 | 1层=0.4dps, 5层=12dps |
| 5层结算伤害 | 5 × 18 = 90 | |
| 强化箭 10 倍结算 | 最高 900 | |
| 蓄力消耗生命 | 5-10 点 | 可调整 |

---

## 合成配方

### 污魇箭
```
腐化碎片(DecayedFragments) x1
木箭 x50
→ 污魇箭 x50
工作台: 工作台
```

### 恶言轻弓
```
腐化碎片(DecayedFragments) x8
噩梦精华(NightmareEssence) x3
暗影鳞片(ShadowScale) 或 组织样本(TissueSample) x10
→ 恶言轻弓
工作台: 秘银/山铜砧
```

---

## 流程图

```mermaid
flowchart TD
    A[玩家使用恶言轻弓] --> B{左键或右键?}
    
    B -->|左键| C[发射污魇箭]
    C --> D[命中敌人]
    D --> E{敌人有溃烂?}
    E -->|否| F[添加1层溃烂 5秒]
    E -->|是| G{层数小于5?}
    G -->|是| H[增加1层 重置计时]
    G -->|否| I[触发5层结算 90伤害 清除溃烂]
    
    B -->|右键长按| J[开始蓄力]
    J --> K[蓄力完成]
    K --> L[消耗5点生命]
    L --> M[发射强化污魇箭]
    M --> N[命中敌人]
    N --> O{敌人有溃烂?}
    O -->|否| P[添加1层溃烂]
    O -->|是| Q[10倍结算伤害 清除溃烂]
    
    F --> R[溃烂持续期间]
    H --> R
    R --> S[每25/层数帧造成1点伤害]
    S --> T{5秒结束?}
    T -->|是| U[溃烂消失]
    T -->|否| S
```

---

## 注意事项

1. **贴图命名**: tModLoader 要求贴图文件名与类名匹配
2. **命名空间**: 保持与目录结构一致
3. **using 语句**: 参考现有代码导入必要的命名空间
4. **多人游戏同步**: 溃烂系统需要考虑网络同步（使用 `npc.netUpdate`）
5. **性能优化**: 溃烂计时器避免每帧遍历所有 NPC

---

## 参考代码

- 弓类武器: [`BloodiedBoneBow.cs`](../Content/Items/BOSS_Booty/FleshSacrificeFang/BloodiedBoneBow.cs)
- 带追踪的射弹: [`CorruptedOrb.cs`](../Content/Projectiles/CorruptedOrb.cs)
- debuff 系统: [`NightmareContract.cs`](../Content/Items/BOSS_Booty/NightmareCore/NightmareContract.cs) 中的暗刻系统

// ok, 之后处理 -DxP
