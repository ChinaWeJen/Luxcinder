using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 本体常驻照明：紫色 + 蓝色两组微光，沿身体纵向分布几个点，
/// 让平台在黑暗里勉强看得见（强度刻意很低，靠多光源贴近地面避免硬衰减边）。
/// </summary>
public partial class NightmaresNucleus
{
    /// <summary>每帧调用：给平台铺一层很淡的紫/蓝环境光。</summary>
    private void UpdateBossLighting()
    {
        if (Main.dedServ)
            return;

        // 死亡演出期间不再添光
        if (_deathSequenceStarted)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        // 呼吸：整体在 0.75~1.0 之间缓慢起伏，避免死板
        float breath = 0.88f + 0.12f * MathF.Sin(time * 1.4f);
        float fade = MathHelper.Clamp(NPC.Opacity, 0f, 1f);

        Vector2 center = NPC.Center;
        float halfHeight = NPC.height * 0.5f * NPC.scale;

        // 主光源：眼睛/核心附近的紫光
        Vector3 purple = new Vector3(0.30f, 0.10f, 0.46f) * (breath * fade);
        Lighting.AddLight(center + new Vector2(0f, -halfHeight * 0.35f), purple);

        // 蓝色副光：往身体下侧偏一点，落在平台上
        Vector3 blue = new Vector3(0.09f, 0.20f, 0.40f) * (breath * fade);
        Lighting.AddLight(center + new Vector2(0f, halfHeight * 0.45f), blue);

        // 底线补光：贴近平台高度再补两颗更弱的，抵消距离衰减（范围不至于断崖）
        Vector3 floorGlow = new Vector3(0.10f, 0.13f, 0.26f) * (breath * fade);
        Lighting.AddLight(center + new Vector2(-halfHeight * 0.5f, halfHeight * 0.95f), floorGlow);
        Lighting.AddLight(center + new Vector2(halfHeight * 0.5f, halfHeight * 0.95f), floorGlow);
    }
}
