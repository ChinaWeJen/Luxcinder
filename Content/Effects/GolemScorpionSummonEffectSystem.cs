using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion;

namespace Luxcinder.Content.Effects
{
    /// <summary>
    /// 石蝎子被召唤/出生时的氛围效果：轻微压暗屏幕 + 雾蒙蒙噪声层。
    /// 仅客户端绘制。
    /// </summary>
    public sealed class GolemScorpionSummonEffectSystem : ModSystem
    {
        // 烟雾/压暗：渐入 + 伴随 Boss 生命周期 + 死亡后渐出
        private const float FadeOutTicks = 90f;

        // 用户反馈：颜色太深、烟雾太厚 => 降低基准强度，并让噪声层更“细腻”。
        private const float SustainIntensity = 0.28f; // 屏幕压暗/烟雾的基准强度（0~1）

        private static float _currentIntensity;
        private static Vector2 _lastEpicenter;
        private static Asset<Texture2D> _noiseAsset;

        public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            _noiseAsset = ModContent.Request<Texture2D>("Terraria/Images/Misc/noise");
        }

        public override void Unload()
        {
            _noiseAsset = null;
            _currentIntensity = 0f;
            _lastEpicenter = default;
        }

        public override void OnWorldUnload()
        {
            _currentIntensity = 0f;
            _lastEpicenter = default;
        }

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            if (Main.dedServ)
                return;

            float maxTarget = 0f;
            Vector2 epicenter = _lastEpicenter;

            // 找到任意“存活中的”石蝎子：烟雾效果伴随生命周期；死亡后再渐出。
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active)
                    continue;

                if (npc.ModNPC is not GolemScorpion golem)
                    continue;

                float intensity = SustainIntensity;

                // 出生阶段做“渐入”（进度由 Boss 提供，避免跨文件魔法同步）。
                intensity *= golem.GetSummonEffectFade01();

                if (intensity > maxTarget)
                {
                    maxTarget = intensity;
                    epicenter = npc.Center;
                }
            }

            // 更新缓存（用于 Boss 已死亡但还在渐出的阶段）
            if (maxTarget > 0.001f)
                _lastEpicenter = epicenter;

            // 以“固定速率”逼近目标，保证渐入/渐出可控
            float stepIn = 1f / GolemScorpion.SummonEffectFadeInTicks;
            float stepOut = 1f / FadeOutTicks;
            if (maxTarget > _currentIntensity)
                _currentIntensity = System.Math.Min(maxTarget, _currentIntensity + stepIn);
            else
                _currentIntensity = System.Math.Max(maxTarget, _currentIntensity - stepOut);

            if (_currentIntensity <= 0.001f)
                return;

            // 1) 全屏环境压暗（更接近“氛围雾”而不是纯黑屏）
            // 用户反馈：整体太黑 => 压暗强度减半。
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle screen = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
            spriteBatch.Draw(pixel, screen, Color.Black * (_currentIntensity * 0.40f));

            // 2) 全屏烟雾：用噪声贴图做 2 层缓慢滚动，并略加“呼吸感”
            Texture2D noise = (_noiseAsset ?? ModContent.Request<Texture2D>("Terraria/Images/Misc/noise")).Value;

            float time = (float)Main.GlobalTimeWrappedHourly;
            int w = noise.Width;
            int h = noise.Height;

            // 重要：C# 的 % 对负数会得到负余数，导致 fogRect 出现正偏移，从而“漏出屏幕边缘”。
            // 用户反馈的“跑着跑着不遮全屏”就是这个。
            static int PosMod(int v, int m) => (v % m + m) % m;

            int ox1 = PosMod((int)(time * 35f), w);
            int oy1 = PosMod((int)(time * 22f), h);
            int ox2 = PosMod((int)(time * 58f), w);
            int oy2 = PosMod((int)(time * -29f), h);

            // 把噪声层做成略大于屏幕的矩形并偏移，形成“移动雾”效果
            Rectangle fogRect1 = new Rectangle(-ox1, -oy1, Main.screenWidth + w, Main.screenHeight + h);
            Rectangle fogRect2 = new Rectangle(-ox2, -oy2, Main.screenWidth + w, Main.screenHeight + h);

            // 轻微“呼吸感”：只影响烟雾，不影响整体压暗（幅度更小，更细腻）
            float breathe = 0.96f + 0.04f * (float)System.Math.Sin(time * 1.35f);

            // 用户反馈：烟雾透明度减半
            float fogA = _currentIntensity * 0.32f * breathe;
            float fogB = _currentIntensity * 0.22f * breathe;

            // 让 epicenter 附近略浓一点（但依然是全屏效果）
            // 该加成不要太大，避免玩家移动时“忽浓忽淡”出戏。
            float dist = Vector2.Distance(Main.LocalPlayer.Center, _lastEpicenter);
            float centerBoost = MathHelper.Clamp(1f - dist / 1400f, 0f, 1f);
            fogA *= MathHelper.Lerp(0.98f, 1.08f, centerBoost);
            fogB *= MathHelper.Lerp(0.98f, 1.06f, centerBoost);

            // 更细腻：噪声层用偏亮的灰色叠加在“压暗底色”上，形成柔和雾感
            Color fogColor1 = new Color(210, 210, 210);
            Color fogColor2 = new Color(170, 170, 170);

            spriteBatch.Draw(noise, fogRect1, fogColor1 * fogA);
            spriteBatch.Draw(noise, fogRect2, fogColor2 * fogB);
        }
    }
}
