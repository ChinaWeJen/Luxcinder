using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.Localization;
using Terraria.UI;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed partial class AuthoritySkillSystem
{
    private const string RefractionKey = "Luxcinder:AquariusRefraction";
    private static bool _refractionRegistered;

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        Filters.Scene[RefractionKey] = new Filter(new RitualRefractionData(), EffectPriority.VeryHigh);
        _refractionRegistered = true;
    }

    private sealed class RitualRefractionData : ScreenShaderData
    {
        internal RitualRefractionData() : base(Terraria.ModLoader.ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AquariusRefraction"), "RefractionPass") { }
        public override void Apply()
        {
            Shader.Parameters["uRitualCenter"].SetValue(GetGem() == Vector2.Zero
                ? new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f : ToScreen(GetGem()));
            Shader.Parameters["uRitualSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            Shader.Parameters["uRitualRadius"].SetValue(GetArenaWaveRadius());
            Shader.Parameters["uRitualScale"].SetValue(Main.GameViewMatrix.Zoom.X);
            base.Apply();
        }
    }

    private static void UpdateRefraction()
    {
        if (Main.dedServ || !_refractionRegistered) return;
        bool active = IsLocalParticipant && _session.Phase == RitualPhase.Failure
            && _session.PhaseTick >= RitualSession.FailureChargeTicks;
        if (active)
        {
            if (!Filters.Scene[RefractionKey].IsActive()) Filters.Scene.Activate(RefractionKey, GetGem());
            float progress = MathHelper.Clamp((_session.PhaseTick - 27) / 36f, 0, 1);
            float fade = 1 - MathHelper.Clamp((_session.PhaseTick - 63) / 39f, 0, 1);
            Filters.Scene[RefractionKey].GetShader().UseProgress(progress).UseIntensity(fade);
        }
        else if (Filters.Scene[RefractionKey].IsActive())
        {
            Filters.Scene[RefractionKey].GetShader().UseIntensity(0f);
            Filters.Scene.Deactivate(RefractionKey);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        layers.Insert(0, new LegacyGameInterfaceLayer("Luxcinder: Aquarius World Ritual", () =>
        { DrawRitual(); return true; }, InterfaceScaleType.None));
        int cursor = layers.FindIndex(x => x.Name == "Vanilla: Mouse Text");
        layers.Insert(cursor < 0 ? layers.Count : cursor,
            new LegacyGameInterfaceLayer("Luxcinder: Aquarius Ritual Instructions", () =>
            { DrawRitualHud(); return true; }, InterfaceScaleType.None));
    }

    private static void GetLightPath(out Vector2 from, out Vector2 to, out float beam, out float orb)
    {
        from = to = GetGem(); beam = 0f; orb = 1f;
        int tick = _session.PhaseTick;
        if (_session.Phase == RitualPhase.Demonstrating)
        {
            int time = tick - RitualSession.IntroTicks;
            if (time < 0) { orb = MathHelper.Clamp(tick / 36f, 0f, 1f); return; }
            int index = time / RitualSession.StepTicks;
            if (index < _session.Sequence.Length)
            {
                int local = time % RitualSession.StepTicks;
                from = GetAnchor(index == 0 ? -1 : _session.Sequence[index - 1]);
                to = GetAnchor(_session.Sequence[index]);
                ApplyStroke(local, ref from, ref to, out beam);
            }
            else
            {
                from = GetAnchor(_session.Sequence[^1]);
                to = Vector2.Lerp(from, GetGem(), MathHelper.Clamp((time - _session.Sequence.Length * RitualSession.StepTicks) / 24f, 0f, 1f));
                beam = 0.3f;
            }
        }
        else if (_session.Phase == RitualPhase.AwaitingInput)
        {
            from = to = GetCurrentOrb(Main.myPlayer);
            int elapsed = _session.Tick - _feedbackTick;
            if (elapsed < RitualSession.FeedbackTicks)
            {
                from = GetAnchor(_feedbackFrom); to = GetAnchor(_feedbackTo);
                ApplyStroke(elapsed, ref from, ref to, out beam);
                beam *= 0.85f;
            }
            else if (_dragging)
            {
                Matrix inverse = Matrix.Invert(Main.GameViewMatrix.TransformationMatrix);
                to = Vector2.Transform(_mouseScreen, inverse) + Main.screenPosition;
                beam = 0.25f;
            }
        }
        else if (_session.Phase == RitualPhase.Success)
        {
            from = GetAnchor(_session.Sequence[^1]);
            to = Vector2.Lerp(from, GetGem(), MathHelper.Clamp(tick / 30f, 0, 1)); beam = tick < 30 ? 0.6f : 0;
        }
        else orb = beam = 0f;
    }

    private static void ApplyStroke(float tick, ref Vector2 from, ref Vector2 to, out float beam)
    {
        LightConnectionInteraction.Stroke pose = LightConnectionInteraction.SampleStroke(tick);
        Vector2 start = from, end = to;
        from = Vector2.Lerp(start, end, pose.Tail);
        to = Vector2.Lerp(start, end, pose.Head);
        beam = pose.Beam;
    }

    private static void DrawRitual()
    {
        if (!IsLocalParticipant || Main.gameMenu || !TryGetBoss(out _) || Main.instance?.GraphicsDevice == null) return;
        // Hit testing uses the exact positions drawn in the last visible frame.
        for (int i = 0; i < 5; i++)
        {
            AnchorVisible[i] = i == 4 || TryGetPillar(i, out _);
            AnchorScreens[i] = ToScreen(GetAnchor(i == 4 ? -1 : i));
        }
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        GetLightPath(out Vector2 from, out Vector2 to, out float beam, out float orb);
        from = ToScreen(from); to = ToScreen(to);
        Effect prism = LuxShader.AquariusPrismBeam;
        if (prism == null || prism.IsDisposed) return;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
        float time = _session.Tick / 60f;
        float zoom = Main.GameViewMatrix.Zoom.X;
        sb.End();
        try
        {
            DrawLightWalls(sb, projection);
            prism.Parameters["MatrixTransform"].SetValue(projection);
            prism.Parameters["uTime"].SetValue(time);
            prism.Parameters["uScale"].SetValue(zoom);
            sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, prism, Matrix.Identity);
            int hover = _dragging ? HitTest(_mouseScreen) : -1;
            for (int i = 0; i < 4; i++)
            {
                Vector2 anchor = ToScreen(GetAnchor(i));
                ConfigurePrism(prism, anchor, anchor, 0f, 0f, i == hover ? 1f : 0.24f, 1f);
                sb.Draw(pixel, new Rectangle((int)anchor.X - 40, (int)anchor.Y - 40, 80, 80), Color.White);
            }
            ConfigurePrism(prism, from, to, beam, orb, 1f, 0f);
            int left = (int)Math.Min(from.X, to.X) - 60, top = (int)Math.Min(from.Y, to.Y) - 60;
            sb.Draw(pixel, new Rectangle(left, top, (int)Math.Abs(from.X - to.X) + 120, (int)Math.Abs(from.Y - to.Y) + 120), Color.White);
            sb.End();
            if (_session.Phase == RitualPhase.Failure) DrawFailureWave(sb, projection);
        }
        finally
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Matrix.Identity);
        }
    }

    private static void ConfigurePrism(Effect effect, Vector2 from, Vector2 to, float beam, float orb, float opacity, float mode)
    {
        effect.CurrentTechnique = effect.Techniques[mode > 0.5f ? "AquariusPrismAnchors" : "AquariusPrismBeam"];
        effect.Parameters["uFrom"].SetValue(from); effect.Parameters["uTo"].SetValue(to);
        effect.Parameters["uBeam"].SetValue(beam); effect.Parameters["uOrb"].SetValue(orb);
        effect.Parameters["uOpacity"].SetValue(opacity * AquariusTuning.Current.BeamBrightness); effect.Parameters["uMode"].SetValue(mode);
    }

    private static void DrawFailureWave(SpriteBatch sb, Matrix projection)
    {
        Effect effect = LuxShader.AquariusAbyssShockwave;
        if (effect == null || effect.IsDisposed) return;
        int tick = _session.PhaseTick;
        float wave = MathHelper.Clamp((tick - RitualSession.FailureChargeTicks) / 36f, 0f, 1f);
        float fade = 1f - MathHelper.Clamp((tick - RitualSession.PenaltyTick) / 39f, 0f, 1f);
        effect.Parameters["MatrixTransform"].SetValue(projection);
        effect.Parameters["uCenter"].SetValue(ToScreen(GetGem()));
        effect.Parameters["uRadius"].SetValue(GetArenaWaveRadius());
        effect.Parameters["uSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
        effect.Parameters["uScale"].SetValue(Main.GameViewMatrix.Zoom.X);
        effect.Parameters["uTime"].SetValue(_session.Tick / 60f);
        effect.Parameters["uProgress"].SetValue(wave);
        effect.Parameters["uOpacity"].SetValue(tick >= RitualSession.FailureChargeTicks ? fade * AquariusTuning.Current.WaveBrightness : 0f);
        effect.Parameters["uCharge"].SetValue(tick < RitualSession.FailureChargeTicks ? tick / 27f : 0f);
        sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.White);
        sb.End();
    }

    private static void DrawRitualHud()
    {
        DrawBossDialogue();
        if (!IsLocalParticipant || Main.gameMenu) return;
        string key = _session.Phase switch
        {
            RitualPhase.Demonstrating => "Watch",
            RitualPhase.Success => "Success",
            RitualPhase.Failure => "Failure",
            _ => _session.Progress[Main.myPlayer] == _session.Sequence.Length ? "Waiting" : "Drag"
        };
        string name = Language.GetTextValue("Mods.Luxcinder.AuthorityRitual.Name");
        string text = name + " · " + Language.GetTextValue("Mods.Luxcinder.AuthorityRitual." + key);
        Vector2 size = FontAssets.MouseText.Value.MeasureString(text);
        Utils.DrawBorderString(Main.spriteBatch, text, new Vector2((Main.screenWidth - size.X) * 0.5f, Main.screenHeight * 0.82f), Color.White);
        if (_session.Phase != RitualPhase.AwaitingInput) return;
        int width = Math.Min(360, Main.screenWidth - 60), y = (int)(Main.screenHeight * 0.82f) + 35;
        float remaining = 1f - MathHelper.Clamp(_session.PhaseTick / (float)RitualSession.InputTicks, 0f, 1f);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Main.spriteBatch.Draw(pixel, new Rectangle((Main.screenWidth - width) / 2, y, width, 4), new Color(25, 40, 65));
        Main.spriteBatch.Draw(pixel, new Rectangle((Main.screenWidth - width) / 2, y, (int)(width * remaining), 4), new Color(155, 196, 255));
        string count = $"{_session.Progress[Main.myPlayer]} / {_session.Sequence.Length}";
        Utils.DrawBorderString(Main.spriteBatch, count, new Vector2(Main.screenWidth * 0.5f, y + 10), Color.LightSteelBlue, 0.8f, 0.5f);
    }
}
