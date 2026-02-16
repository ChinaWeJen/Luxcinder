using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using System.Collections.Generic;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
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

        // 屏幕烟雾强度由 Boss 驱动；这里只负责平滑与绘制。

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

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (Main.dedServ)
                return;

            int index = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars"));
            if (index < 0)
                index = 0;

            // 放在 Resource Bars 之前：烟雾盖世界，不盖 UI。
            layers.Insert(index, new LegacyGameInterfaceLayer("Luxcinder: GolemScorpion Smoke", DrawSmokeLayer, InterfaceScaleType.UI));
        }

        private static bool DrawSmokeLayer()
        {
            if (Main.dedServ)
                return true;

            SpriteBatch spriteBatch = Main.spriteBatch;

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

                float intensity = golem.GetAmbientSmokeTargetIntensity01();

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
                return true;

            // 1) 全屏环境压暗（灰蒙蒙偏暗，但不要把画面压死）
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle screen = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
            spriteBatch.Draw(pixel, screen, Color.Black * (_currentIntensity * 0.28f));

            // 2) 全屏烟雾：多层噪声缓慢漂浮，尽量细腻柔和
            Texture2D noise = (_noiseAsset ?? ModContent.Request<Texture2D>("Terraria/Images/Misc/noise")).Value;

            float time = (float)Main.GlobalTimeWrappedHourly;
            int w = noise.Width;
            int h = noise.Height;

            // 重要：C# 的 % 对负数会得到负余数，导致矩形偏移“漏边”。
            static int PosMod(int v, int m) => (v % m + m) % m;

            float floatX = 8f * (float)System.Math.Sin(time * 0.55f);
            float floatY = 6f * (float)System.Math.Cos(time * 0.42f);

            int ox1 = PosMod((int)(time * 22f + floatX), w);
            int oy1 = PosMod((int)(time * 16f + floatY), h);
            int ox2 = PosMod((int)(time * 38f - floatX * 0.65f), w);
            int oy2 = PosMod((int)(time * -24f + floatY * 0.80f), h);
            int ox3 = PosMod((int)(time * -64f + floatX * 1.15f), w);
            int oy3 = PosMod((int)(time * 51f - floatY * 1.05f), h);

            // 把噪声层做成略大于屏幕的矩形并偏移，形成“移动雾”效果
            Rectangle fogRect1 = new Rectangle(-ox1, -oy1, Main.screenWidth + w, Main.screenHeight + h);
            Rectangle fogRect2 = new Rectangle(-ox2, -oy2, Main.screenWidth + w, Main.screenHeight + h);
            Rectangle fogRect3 = new Rectangle(-ox3, -oy3, Main.screenWidth + w, Main.screenHeight + h);

            // 轻微“呼吸感”：只影响烟雾，不影响整体压暗（幅度更小，更细腻）
            float breathe = 0.95f + 0.05f * (float)System.Math.Sin(time * 1.10f);

            float fogA = _currentIntensity * 0.26f * breathe;
            float fogB = _currentIntensity * 0.19f * breathe;
            float fogC = _currentIntensity * 0.13f * breathe;

            // 让 epicenter 附近略浓一点（但依然是全屏效果）
            // 该加成不要太大，避免玩家移动时“忽浓忽淡”出戏。
            float dist = Vector2.Distance(Main.LocalPlayer.Center, _lastEpicenter);
            float centerBoost = MathHelper.Clamp(1f - dist / 1400f, 0f, 1f);
            fogA *= MathHelper.Lerp(0.96f, 1.10f, centerBoost);
            fogB *= MathHelper.Lerp(0.96f, 1.08f, centerBoost);
            fogC *= MathHelper.Lerp(0.96f, 1.06f, centerBoost);

            // 灰蒙蒙（偏暗）：用偏暗灰，避免“发白蒙版”
            Color fogColor1 = new Color(170, 170, 170);
            Color fogColor2 = new Color(140, 140, 140);
            Color fogColor3 = new Color(120, 120, 120);

            spriteBatch.Draw(noise, fogRect1, fogColor1 * fogA);
            spriteBatch.Draw(noise, fogRect2, fogColor2 * fogB);
            spriteBatch.Draw(noise, fogRect3, fogColor3 * fogC);

            return true;
        }
    }
}
