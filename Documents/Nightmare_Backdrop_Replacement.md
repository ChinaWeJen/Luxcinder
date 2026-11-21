# 腐化场地背景：自己更换贴图

背景已经改成独立 PNG 图层，由 `Composition.json` 指定素材、绘制顺序和位置。当前程序绘制的图只作为可替换占位素材；修改 PNG 或 JSON 后重新构建、重载模组即可，不需要修改 C# 或重建 V3 世界。

## 文件位置

模组目录：

`C:\Users\Erina\Documents\My Games\Terraria\tModLoader\ModSources\Luxcinder`

在这个目录下打开：

`Assets/Textures/NightmareArena/Backdrop/`

- `Composition.json`：启用开关、图层顺序、路径、位置、显示尺寸、透明度、是否脉动。
- `BaseWall.png`：底色与大块组织。
- `CoreMembrane.png`：Boss 后方巢膜。
- `Tentacles.png`：粗触手。
- `Veins.png`：血管和分叉纹路。
- `FleshMasses.png`：腐肉结节。
- `TornMembranes.png`：外围破损薄膜。
- `Remains.png`：遗骸。
- `FineDetails.png`：细小裂纹和附着物。
- `VeinPulse.png`：可选的血管发光/脉动遮罩。

旧版 `Assets/Textures/NightmareArena/LivingWall.png` 和 `LivingWallPulse.png` 留存，但新版已经不再读取。以后应修改 `Backdrop/` 内的文件。

## 最简单：同名替换一个图层

例如，只想更换血管：

1. 打开 `Backdrop/Veins.png`。
2. 保持 **1600×832、RGBA PNG、透明背景**。在原画布上重画，保留未绘制部分的透明度；不要填白底或黑底。
3. 保存回同名文件。其他图层保持原样。
4. 在 tModLoader 中构建并重新加载模组；进入已有 V3 场地查看。

只替换静态血管时，旧的脉动图不一定还对齐。可以同步重画 `VeinPulse.png`，或者把 `Composition.json` 中 `VeinPulse` 的 `enabled` 改为 `false`。

默认九张 PNG 都是整座场地的画布，左上角对齐。这使你能把它们作为图层叠到同一个绘画工程里，保留透视和构图关系。当前贴图是占位稿，你可以完全清除、重画，不必描着现有图案修改。

## 坐标、显示尺寸和透明度

JSON 中的单位是**游戏方格**，不是 PNG 像素。场地范围是 `200×104` 格，原点是场地左上角。

- `x`、`y`：这张图的左上角锚点。
- `width`、`height`：在游戏中的显示宽高。
- `opacity`：`0` 到 `1`；`1` 按原图颜色和透明度显示，`0` 隐藏。
- `enabled`：`false` 时不加载、不绘制这一层。
- `pulse`：普通贴图设 `false`；专门的透明高光层可以设 `true`，沿用弱脉动和减少闪烁设置。
- `asset`：相对模组目录的 PNG 路径，推荐省略 `.png` 后缀。只能使用 `Assets/Textures/NightmareArena/` 下的素材。
- `id`：每个配置项的唯一名称，不能重复。

`layers` 从前到后绘制，后面的覆盖前面的。所有这些层都在迷雾、角色、平台和实体物块后方，属于背景，不产生碰撞。

默认整场画布使用 `x=0, y=0, width=200, height=104`。1600×832 的默认素材中：**8 个 PNG 像素对应 1 格，1 个 PNG 像素对应 2 个游戏世界像素**。也可使用 3200×1664 或 800×416 的整场画布，显示尺寸仍保持 200×104；程序按显示尺寸缩放，不会因图片分辨率改变而移动锚点。

镜像场地会自动翻转图案和锚点。只需要按标准方向画一次，无需额外保存一份镜像 PNG。

## 单独的小贴图也可以

如果你画了一根 128×64 的触手，想让它显示为 16×8 格，放在场地局部 `(20,30)`，把图片保存为 `Backdrop/MyTentacle.png`，再增加以下配置项：

```json
{
  "id": "MyTentacleLeft",
  "asset": "Assets/Textures/NightmareArena/Backdrop/MyTentacle",
  "enabled": true,
  "x": 20,
  "y": 30,
  "width": 16,
  "height": 8,
  "opacity": 1,
  "pulse": false
}
```

可以多次引用同一张 PNG，每次使用不同 `id` 和位置；也可以禁用原来的 `Tentacles` 层，只放自己画的小素材。配置最多 64 项，显示范围需在场地内。透明 PNG 四周的空白也算显示尺寸的一部分。

## 想整张重画

把整幅背景保存为 `Backdrop/MyBackground.png`，用下面的配置完整替换 `Composition.json`：

```json
{
  "version": 1,
  "layers": [
    {
      "id": "MyBackground",
      "asset": "Assets/Textures/NightmareArena/Backdrop/MyBackground",
      "enabled": true,
      "x": 0,
      "y": 0,
      "width": 200,
      "height": 104,
      "opacity": 1,
      "pulse": false
    }
  ]
}
```

也可以直接把 `layers` 设为 `[]` 关闭整套背景壁画；原版墙面、平台和迷雾仍然存在。

## 保存与重新加载

源目录中的 PNG/JSON 修改不会自动进入已安装的 `.tmod`。可在 tModLoader 的模组源码界面构建并重载；或先运行项目已有的 `Dev.ps1 -StageOnly`，然后按项目原有安装流程安装生成的包，再重载模组。无需重新生成世界。

文件名和 `asset` 的大小写建议一致。某个 PNG 加载失败时只跳过该层，日志会记录图层 ID 和路径；其他背景继续显示。JSON 格式、重复 ID 或越界会导致整套自定义背景不加载，日志会指出配置错误。

当前生成脚本不参与运行和构建。`Tools/NightmareArenaTests/GenerateLivingBackdrop.py` 默认只写入 `Documents/GeneratedNightmareBackdrop/`，不会覆盖你在 `Assets/` 里的手绘稿；目标目录已有 PNG 时也会拒绝覆盖，除非明确传入 `--force`。

素材包附带透明空白画布和场地定位参考图。定位图只供绘画时参考，不要当成游戏素材覆盖进去。


## 光照与边缘（运行时统一处理）

所有替换 PNG 都会统一受到原版光照影响，包含可选脉动层。没有光源时会接近黑暗，不需要把整张图片手工涂黑；火把只照亮附近区域。贴图还会按实际洞壁空腔裁剪并向内羽化，透明画布的矩形边缘不会直接盖到岩石或场外。平台绘制在背景与雾之后，避免被整张背景覆盖。布局文件和 PNG 的替换方式不变。
