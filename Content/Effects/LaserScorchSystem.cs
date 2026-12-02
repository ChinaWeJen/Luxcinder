using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 激光「灼烧」：不走物块反馈，直接在**光束扫过的世界区域**上留一条随时间淡出的焦痕带。
/// <para>
/// 做法：激光每 3t 追加一段（起点→末端）到扫掠列表；末段在场时沿线段画三层软带
/// （暗焦痕 AlphaBlend + 暖橙余烬 Additive + 白热细芯 Additive），约 2.5 秒淡出。
/// 有 <c>LaserScorch.fx</c> 时再叠一层 shader 版焦痕；贴图版始终会画，保证一定看得见。
/// 命中点另外保留白热岩浆/火星（<see cref="MeltImpact"/>）。
/// </para>
/// </summary>
public sealed class LaserScorchSystem : ModSystem
{
    private const bool Enabled = true;

    private const int SweepLifetimeTicks = 110;
    private const int MaxSweeps = 96;
    private const int SweepAddIntervalTicks = 2;

    private const int MeltLifetimeTicks = 240;
    private const int MaxMelts = 320;

    private readonly struct SweepSegment
    {
        public readonly Vector2 Start;
        public readonly Vector2 End;
        public readonly float Width;
        public readonly uint Expiry;

        public SweepSegment(Vector2 start, Vector2 end, float width, uint expiry)
        {
            Start = start;
            End = end;
            Width = width;
            Expiry = expiry;
        }
    }

    private sealed class MeltParticle
    {
        public Vector2 Center;
        public Vector2 Direction;
        public float Size;
        public int Age;
        public float Seed;
    }

    private static readonly List<SweepSegment> Sweeps = new();
    private static readonly List<MeltParticle> Melts = new();
    private static uint _lastSweepTick = uint.MaxValue;
    private static SpriteBatch _batch;
    private static bool _loggedSweep;
    private static bool _loggedShaderFail;

    /// <summary>焦痕专用的 SpriteBatch：不碰 Main.spriteBatch，避免 Begin/End 配对炸掉。</summary>
    private static SpriteBatch WorldBatch(GraphicsDevice device)
    {
        if (_batch is null || _batch.IsDisposed || _batch.GraphicsDevice != device)
            _batch = new SpriteBatch(device);
        return _batch;
    }

    private static void BeginBatch(SpriteBatch batch, BlendState blend)
    {
        batch.Begin(SpriteSortMode.Deferred, blend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }

    private static void EndBatch(SpriteBatch batch)
    {
        try { batch.End(); } catch { }
    }

    public override bool IsLoadingEnabled(Mod mod) => Enabled && !Main.dedServ;

    public override void OnWorldUnload()
    {
        Sweeps.Clear();
        Melts.Clear();
        _lastSweepTick = uint.MaxValue;
    }

    public override void Unload()
    {
        Sweeps.Clear();
        Melts.Clear();
    }

    /// <summary>登记一段光束扫过的区域（激光每帧调用，内部按 3t 节流）。</summary>
    public static void AddSweep(Vector2 start, Vector2 end, float width)
    {
        if (!Enabled || Main.dedServ || width <= 1f)
            return;

        uint now = Main.GameUpdateCount;
        if (now == _lastSweepTick || now % SweepAddIntervalTicks != 0)
            return;

        _lastSweepTick = now;
        Sweeps.Add(new SweepSegment(start, end, width, now + SweepLifetimeTicks));

        if (!_loggedSweep)
        {
            _loggedSweep = true;
            ModLoader.GetMod("Luxcinder")?.Logger.Info(
                $"[LaserScorch] first sweep registered width={width:0} len={(end - start).Length():0}");
        }

        if (Sweeps.Count > MaxSweeps)
            Sweeps.RemoveAt(0);
    }

    /// <summary>
    /// Infernum SCal 那套做法：不给"扫过的扇形"画带子（速度快了必出缝），
    /// 而是**沿光束不断丢大岩浆团**，靠团与团重叠+加法发光连成一片。
    /// <para>
    /// 与 SCal 的唯一区别：SCal 只丢在末端（所以只在最远处留一条），
    /// 这里沿光束**随机半径**丢，整个扇面才会被填满 —— 否则靠近本体的那一段永远是空的，
    /// 看起来就像"扫过的地方没烧到"。
    /// </para>
    /// </summary>
    public static void TraceSweepPoint(Vector2 origin, Vector2 unit, float length)
    {
        if (!Enabled || Main.dedServ || length <= 8f)
            return;

        float along = Main.rand.NextFloat(0.30f, 1.0f);
        Vector2 pos = origin + unit * (length * along)
            + Main.rand.NextVector2Circular(18f, 18f);

        Melts.Add(new MeltParticle
        {
            Center = pos,
            Direction = -unit,
            Size = 260f,
            Age = 0,
            Seed = Main.rand.NextFloat(MathHelper.TwoPi),
        });

        if (Melts.Count > MaxMelts)
            Melts.RemoveAt(0);
    }

    /// <summary>
    /// 命中点的岩浆溅射（参考 Infernum SCal：命中面糊一大团熔岩 + 反向飞散余烬）。
    /// </summary>
    public static void MeltImpact(Vector2 hitWorld, Vector2 direction)
    {
        if (!Enabled || Main.dedServ)
            return;

        Vector2 pos = hitWorld
            + direction * Main.rand.NextFloat(4f, 26f)
            + Main.rand.NextVector2Circular(10f, 10f);

        if (Main.rand.NextBool(1))
        {
            Melts.Add(new MeltParticle
            {
                Center = pos,
                Direction = -direction,
                Size = 260f,
                Age = 0,
                Seed = Main.rand.NextFloat(MathHelper.TwoPi),
            });

            if (Melts.Count > MaxMelts)
                Melts.RemoveAt(0);
        }

        if (Main.rand.NextBool(3))
        {
            Dust smoke = Dust.NewDustPerfect(
                pos + Main.rand.NextVector2Circular(18f, 18f),
                DustID.Smoke,
                new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), -Main.rand.NextFloat(0.4f, 1.4f)),
                120,
                new Color(96, 82, 104),
                Main.rand.NextFloat(1.4f, 2.2f));
            smoke.noGravity = true;
        }

        if (Main.rand.NextBool(2))
        {
            Dust cinder = Dust.NewDustPerfect(
                pos + Main.rand.NextVector2Circular(12f, 12f),
                Main.rand.NextBool(4) ? DustID.PurpleTorch : DustID.Shadowflame,
                (-direction).RotatedByRandom(0.85f) * Main.rand.NextFloat(1.8f, 5.5f),
                80,
                default,
                Main.rand.NextFloat(0.9f, 1.5f));
            cinder.noGravity = true;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        uint now = Main.GameUpdateCount;
        for (int i = Sweeps.Count - 1; i >= 0; i--)
        {
            if (Sweeps[i].Expiry <= now)
                Sweeps.RemoveAt(i);
        }

        for (int i = Melts.Count - 1; i >= 0; i--)
        {
            MeltParticle melt = Melts[i];
            melt.Age++;
            // 抄 Calamity RancorLavaMetaball 的衰减：一开始就钳到 200，之后极慢收缩 ⇒ 团能活很久、互相重叠连成一片
            melt.Size = MathHelper.Clamp(melt.Size - 0.35f, 0f, 200f) * 0.9956f;
            if (melt.Size <= 8f || melt.Age >= MeltLifetimeTicks)
                Melts.RemoveAt(i);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu || (Sweeps.Count == 0 && Melts.Count == 0))
            return;

        if (Sweeps.Count > 0)
        {
            DrawSpriteScorch();
            DrawShaderScorch();
        }

        if (Melts.Count > 0)
            DrawMelts();
    }

    /// <summary>贴图版焦痕：暗色焦痕（AlphaBlend）+ 紫罗兰余烬 + 白紫热芯（都为 Additive）。</summary>
    private static void DrawSpriteScorch()
    {
        // 必须用 premultiplied 的贴图：SoftGasStrip 是 (255,255,255,alpha) 的 straight alpha，
        // 拿去 AlphaBlend/Additive 会把整块 quad 当纯色铺出来 —— 就是"方方的硬边"的来源。
        Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
        if (strip is null || strip.IsDisposed)
            strip = ProceduralNoises.SoftBloomCircleAdditive;   // 热重载时新贴图可能还没生成，退回 premultiplied 圆形贴图
        if (strip is null || strip.IsDisposed)
            return;

        uint now = Main.GameUpdateCount;
        GraphicsDevice device = Main.instance.GraphicsDevice;
        SpriteBatch batch = WorldBatch(device);

        using var state = new VfxDeviceState(device, false);

        // 暗色焦痕（我们的紫黑，不是黄褐）
        BeginBatch(batch, BlendState.AlphaBlend);
        try { DrawBands(batch, strip, now, new Color(12, 0, 24), 0.18f, 1.0f); }
        finally { EndBatch(batch); }

        // 紫罗兰余烬 + 白紫热芯（热芯加宽：亮芯够粗就能把段与段的空隙盖住）
        BeginBatch(batch, BlendState.Additive);
        try
        {
            DrawBands(batch, strip, now, new Color(148, 58, 240), 0.16f, 0.85f);
            DrawBands(batch, strip, now, new Color(236, 192, 255), 0.14f, 0.50f);
        }
        finally { EndBatch(batch); }
    }

    private static void DrawBands(SpriteBatch batch, Texture2D strip, uint now, Color color, float strength, float widthScale)
    {
        foreach (SweepSegment sweep in Sweeps)
        {
            float fade = MathHelper.Clamp((sweep.Expiry - now) / (float)SweepLifetimeTicks, 0f, 1f);
            if (fade <= 0.01f)
                continue;

            Vector2 delta = sweep.End - sweep.Start;
            float length = delta.Length();
            if (length < 1f)
                continue;

            Vector2 mid = (sweep.Start + sweep.End) * 0.5f - Main.screenPosition;
            float rotation = delta.ToRotation();
            float scaleX = length / strip.Width;
            float scaleY = sweep.Width * widthScale / strip.Height;

            batch.Draw(strip, mid, null, color * (strength * fade),
                rotation, strip.Size() * 0.5f, new Vector2(scaleX, scaleY), SpriteEffects.None, 0f);
        }
    }

    /// <summary>shader 版焦痕（<c>LaserScorch.fx</c>）：贴在贴图版之上叠细节，失败就静默跳过。</summary>
    private static LuxPrimitiveTrail.VertexPosition2DColorTexture[] _shaderVertices = new LuxPrimitiveTrail.VertexPosition2DColorTexture[128];
    private static short[] _shaderIndices = new short[192];

    private static void EnsureScorchCapacity(int vertices, int indices)
    {
        if (_shaderVertices.Length < vertices)
        {
            int size = _shaderVertices.Length;
            while (size < vertices)
                size *= 2;
            Array.Resize(ref _shaderVertices, size);
        }

        if (_shaderIndices.Length < indices)
        {
            int size = _shaderIndices.Length;
            while (size < indices)
                size *= 2;
            Array.Resize(ref _shaderIndices, size);
        }
    }
    private static void DrawShaderScorch()
    {
        Effect effect = LuxShader.LaserScorch;
        Texture2D noise = LuxNoiseTextures.Soft;
        if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed)
            return;

        uint now = Main.GameUpdateCount;
        var vertices = _shaderVertices;
        var indices = _shaderIndices;
        int vertexCount = 0;
        int indexCount = 0;

        foreach (SweepSegment sweep in Sweeps)
        {
            float fade = MathHelper.Clamp((sweep.Expiry - now) / (float)SweepLifetimeTicks, 0f, 1f);
            if (fade <= 0.01f)
                continue;

            Vector2 delta = sweep.End - sweep.Start;
            float length = delta.Length();
            if (length < 1f)
                continue;

            Vector2 normal = new Vector2(-delta.Y, delta.X) / length;
            float half = sweep.Width * 0.5f;
            Color color = Color.White * fade;
            EnsureScorchCapacity(vertexCount + 4, indexCount + 6);
            vertices = _shaderVertices;
            indices = _shaderIndices;
            short baseIndex = (short)vertexCount;

            vertices[vertexCount++] = new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                sweep.Start - normal * half, color, new Vector2(0f, 0.5f - half * 0.5f), half);
            vertices[vertexCount++] = new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                sweep.Start + normal * half, color, new Vector2(0f, 0.5f + half * 0.5f), half);
            vertices[vertexCount++] = new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                sweep.End - normal * half, color, new Vector2(1f, 0.5f - half * 0.5f), half);
            vertices[vertexCount++] = new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                sweep.End + normal * half, color, new Vector2(1f, 0.5f + half * 0.5f), half);

            indices[indexCount++] = baseIndex;
            indices[indexCount++] = (short)(baseIndex + 1);
            indices[indexCount++] = (short)(baseIndex + 2);
            indices[indexCount++] = (short)(baseIndex + 2);
            indices[indexCount++] = (short)(baseIndex + 1);
            indices[indexCount++] = (short)(baseIndex + 3);
        }

        if (indexCount < 3)
            return;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        int height = device.Viewport.Height;
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        Matrix zoomScale = Matrix.CreateScale(zoom.X, zoom.Y, 1f);
        Matrix view = Matrix.CreateLookAt(Vector3.Zero, Vector3.UnitZ, Vector3.Up);
        view *= Matrix.CreateTranslation(0f, -height, 0f);
        view *= Matrix.CreateRotationZ(MathHelper.Pi);
        if (Main.LocalPlayer.gravDir == -1f)
            view *= Matrix.CreateScale(1f, -1f, 1f) * Matrix.CreateTranslation(0f, height, 0f);
        view *= zoomScale;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth * zoom.X, 0f, Main.screenHeight * zoom.Y, 0f, 1f) * zoomScale;

        if (!VfxMaterials.TryConfigurePrimitive(effect, view * projection, Main.GlobalTimeWrappedHourly))
        {
            if (!_loggedShaderFail)
            {
                _loggedShaderFail = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Warn(
                    "[LaserScorch] shader configure failed (uWorldViewProjection/uTime binding), sprite scorch only");
            }
            return;
        }

        using (var state = new VfxDeviceState(device, false))
        {
            device.RasterizerState = RasterizerState.CullNone;
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            device.Textures[1] = noise;
            device.SamplerStates[1] = SamplerState.LinearWrap;
            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, vertices, 0, vertexCount,
                indices, 0, indexCount / 3);
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
        }
    }

    /// <summary>命中点岩浆团：外焰 / 中层 / 白紫核三段（最亮在前几帧，配色走本 Boss 的紫罗兰）。</summary>
    private static void DrawMelts()
    {
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        if (bloom is null || bloom.IsDisposed)
            return;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        SpriteBatch batch = WorldBatch(device);

        using var state = new VfxDeviceState(device, false);
        BeginBatch(batch, BlendState.Additive);
        try
        {
            Vector2 origin = bloom.Size() * 0.5f;
            foreach (MeltParticle melt in Melts)
            {
                float life = 1f - melt.Age / (float)MeltLifetimeTicks;
                if (life <= 0.02f)
                    continue;

                float hot = MathHelper.Clamp(1f - melt.Age / 14f, 0f, 1f);
                Vector2 pos = melt.Center - Main.screenPosition;
                float baseScale = melt.Size / bloom.Width;
                float wobble = MathF.Sin(melt.Seed + Main.GlobalTimeWrappedHourly * 7f) * 0.08f;
                float rotation = melt.Direction.ToRotation();

                Color outer = Color.Lerp(new Color(96, 32, 190), new Color(190, 120, 255), hot) * (0.26f * life);
                Color mid = Color.Lerp(new Color(168, 70, 248), new Color(226, 180, 255), hot) * (0.18f * life);
                Color core = new Color(252, 232, 255) * (0.30f * life * (0.35f + 0.65f * hot));

                batch.Draw(bloom, pos, null, outer, rotation, origin,
                    new Vector2(baseScale * (1.05f + wobble), baseScale * 1.05f), SpriteEffects.None, 0f);
                batch.Draw(bloom, pos, null, mid, rotation, origin,
                    new Vector2(baseScale * 0.62f, baseScale * 0.62f), SpriteEffects.None, 0f);
                batch.Draw(bloom, pos, null, core, rotation, origin,
                    new Vector2(baseScale * 0.34f, baseScale * 0.34f), SpriteEffects.None, 0f);
            }
        }
        finally { EndBatch(batch); }
    }
}
