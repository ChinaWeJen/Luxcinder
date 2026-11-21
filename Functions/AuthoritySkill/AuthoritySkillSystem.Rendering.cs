using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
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
        VfxSettings settings = VfxSystem.Settings;
        bool active = settings.Refraction && settings.Distortion > 0f && settings.Intensity > 0f
            && IsLocalParticipant && _session.Phase == RitualPhase.Failure
            && _session.PhaseTick >= RitualSession.FailureChargeTicks;
        if (active)
        {
            if (!Filters.Scene[RefractionKey].IsActive()) Filters.Scene.Activate(RefractionKey, GetGem());
            var pose = RitualVisualTimeline.SampleFailure(_session.PhaseTick);
            Filters.Scene[RefractionKey].GetShader().UseProgress(pose.Progress)
                .UseIntensity(pose.Wave * settings.Distortion * settings.FlashGain);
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
            if (time < 0) { orb = RitualVisualTimeline.Smooth(tick / (float)RitualSession.IntroTicks); return; }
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
                int returning = time - _session.Sequence.Length * RitualSession.StepTicks;
                to = Vector2.Lerp(from, GetGem(), RitualVisualTimeline.Smooth(returning / (float)RitualSession.ReturnTicks));
                beam = 0.3f * RitualVisualTimeline.ReturnBeam(returning, RitualSession.ReturnTicks);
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
            to = Vector2.Lerp(from, GetGem(), RitualVisualTimeline.Smooth(tick / 30f));
            beam = 0.6f * RitualVisualTimeline.ReturnBeam(tick, 30f);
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
            sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, prism, Matrix.Identity);
            try
            {
                int hover = _dragging ? HitTest(_mouseScreen) : -1;
                int anchorPadding = (int)MathF.Ceiling(40f * Math.Max(0.5f, zoom));
                for (int i = 0; i < 4; i++)
                {
                    Vector2 anchor = ToScreen(GetAnchor(i));
                    if (!ConfigurePrism(prism, anchor, anchor, 0f, 0f, i == hover ? 1f : 0.24f, 1f, projection, time, zoom)) continue;
                    sb.Draw(pixel, new Rectangle((int)anchor.X - anchorPadding, (int)anchor.Y - anchorPadding,
                        anchorPadding * 2, anchorPadding * 2), Color.White);
                }
                if (!ConfigurePrism(prism, from, to, beam, orb, 1f, 0f, projection, time, zoom)) return;
                int padding = (int)MathF.Ceiling(60f * Math.Max(0.5f, zoom));
                int left = (int)MathF.Floor(Math.Min(from.X, to.X)) - padding;
                int top = (int)MathF.Floor(Math.Min(from.Y, to.Y)) - padding;
                int right = (int)MathF.Ceiling(Math.Max(from.X, to.X)) + padding;
                int bottom = (int)MathF.Ceiling(Math.Max(from.Y, to.Y)) + padding;
                sb.Draw(pixel, new Rectangle(left, top, right - left, bottom - top), Color.White);
            }
            finally { sb.End(); }
            if (_session.Phase == RitualPhase.Failure) DrawFailureWave(sb, projection);
        }
        finally
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Matrix.Identity);
        }
    }

    private static bool ConfigurePrism(Effect effect, Vector2 from, Vector2 to, float beam, float orb,
        float opacity, float mode, Matrix projection, float time, float zoom)
        => VfxMaterials.TryConfigureBeam(effect, new BeamMaterial(from, to, beam, orb,
            opacity * AquariusTuning.Current.BeamBrightness, mode > 0.5f), projection, time, zoom);

    private static void DrawFailureWave(SpriteBatch sb, Matrix projection)
    {
        Effect effect = LuxShader.AquariusAbyssShockwave;
        if (effect == null || effect.IsDisposed) return;
        var pose = RitualVisualTimeline.SampleFailure(_session.PhaseTick);
        if (!VfxMaterials.TryConfigureShockwave(effect,
            new ShockwaveMaterial(ToScreen(GetGem()), GetArenaWaveRadius(), pose.Progress,
                pose.Wave, pose.Charge, AquariusTuning.Current.WaveBrightness),
            projection, new Vector2(Main.screenWidth, Main.screenHeight),
            _session.Tick / 60f, Main.GameViewMatrix.Zoom.X)) return;
        sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try { sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.White); }
        finally { sb.End(); }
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
        if (_session.Phase == RitualPhase.AwaitingInput && _session.Mistakes[Main.myPlayer] > 0)
            text += " · " + Language.GetTextValue("Mods.Luxcinder.AuthorityRitual.TryAgain");
        var font = FontAssets.MouseText.Value;
        float scale = .85f * Main.UIScale;
        string[] lines = global::Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusPuzzleHud.WrapHint(text,
            Math.Min(960, Math.Max(80, Main.screenWidth - 48)) / scale, value => font.MeasureString(value).X);
        float lineHeight = font.LineSpacing * scale;
        float top = Math.Max(24, Math.Min(Main.screenHeight * .79f, Main.screenHeight - 80 * Main.UIScale - lines.Length * lineHeight));
        for (int line = 0; line < lines.Length; line++)
            Utils.DrawBorderString(Main.spriteBatch, lines[line], new Vector2(Main.screenWidth * .5f, top + line * lineHeight),
                Color.White, scale, .5f);
        if (_session.Phase != RitualPhase.AwaitingInput) return;
        int width = Math.Min((int)(360 * Main.UIScale), Main.screenWidth - 60), y = (int)(top + lines.Length * lineHeight + 8 * scale);
        float remaining = 1f - MathHelper.Clamp(_session.PhaseTick / (float)RitualSession.InputTicks, 0f, 1f);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Main.spriteBatch.Draw(pixel, new Rectangle((Main.screenWidth - width) / 2, y, width, 4), new Color(25, 40, 65));
        Main.spriteBatch.Draw(pixel, new Rectangle((Main.screenWidth - width) / 2, y, (int)(width * remaining), 4), new Color(155, 196, 255));
        string count = $"{_session.Progress[Main.myPlayer]} / {_session.Sequence.Length}";
        Utils.DrawBorderString(Main.spriteBatch, count, new Vector2(Main.screenWidth * 0.5f, y + 10), Color.LightSteelBlue, scale * .9f, .5f);
    }
}
