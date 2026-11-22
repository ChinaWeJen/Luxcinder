using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics.Vfx;

/// <summary>
/// 给 shader 用的噪声贴图。
/// 注意：`ProceduralNoises.TurbulentNoise` 的 **RGB 恒为 255**，噪声数值存在 alpha 通道里，
/// shader 里读 `.r` 会拿到常量 1（没有流动/花纹）。这里统一换成 **RGB 灰度噪声** 的 SoftNoise，
/// 读 `.r` 才有变化。
/// </summary>
internal static class LuxNoiseTextures
{
    private const string SoftNoisePath = "Luxcinder/Assets/Textures/SoftNoise";

    private static Texture2D _soft;

    internal static Texture2D Soft
    {
        get
        {
            if (_soft is null || _soft.IsDisposed)
                _soft = ModContent.Request<Texture2D>(SoftNoisePath, AssetRequestMode.ImmediateLoad).Value;

            return _soft;
        }
    }
}
