using System;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

/// <summary>
/// 源灵之弓左键三连发的"同目标连击衰减"：
/// 连续命中同一个敌人时，每多命中一次伤害倍率 -6%，最低 40%（即最多衰减 60%）。
/// 换目标、或超过 2 秒没继续命中该目标，就重新从满伤害算起。
/// </summary>
public sealed class SourceSpiritFocusPlayer : ModPlayer
{
    /// <summary>每连续命中一次扣掉的比例。</summary>
    public const float DecayPerHit = 0.06f;

    /// <summary>伤害倍率下限：0.4 = 最多衰减 60%。</summary>
    public const float MinMultiplier = 0.4f;

    /// <summary>断连窗口（帧）：120 帧 = 2 秒。</summary>
    public const uint ResetFrames = 120;

    private int _lastTarget = -1;
    private uint _lastHitTick;
    private int _streak;

    /// <summary>本次命中该吃的伤害倍率（第一次命中 = 1）。</summary>
    public float GetDamageMultiplier(int npcIndex)
    {
        int streak = IsChained(npcIndex) ? _streak : 0;
        return Math.Max(MinMultiplier, 1f - DecayPerHit * streak);
    }

    /// <summary>
    /// 记录一次命中。必须在取完倍率之后再调用，否则第一发也会被扣。
    /// </summary>
    public void RegisterHit(int npcIndex)
    {
        _streak = IsChained(npcIndex) ? _streak + 1 : 1;
        _lastTarget = npcIndex;
        _lastHitTick = Main.GameUpdateCount;
    }

    private bool IsChained(int npcIndex)
    {
        return npcIndex == _lastTarget && Main.GameUpdateCount - _lastHitTick <= ResetFrames;
    }
}
