using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ReLogic.Content;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Assets.Register
{
    public class LuxShader : ModSystem
    {
        // 当未提供特定着色器时，用作基本绘图的默认值。此着色器仅渲染顶点颜色数据，无需修改。
        private const string ShaderPath = "Luxcinder/Assets/Shaders/";
        internal const string ShaderPrefix = "Luxcinder";
        private const string PixelationRegistrationName = nameof(Pixelation);
        private const string StandardFlowRegistrationName = nameof(StandardFlowShader);

        private static Asset<Effect> _pixelationAsset;
        private static Asset<Effect> _standardFlowShaderAsset;
        private static Asset<Effect> _dazedGraspPortalAsset;
        private static Asset<Effect> _maliceTrailAsset;

        public static Effect Pixelation;
        public static Effect StandardFlowShader;
        public static Effect DazedGraspPortal;
        public static Effect MaliceTrail;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            _pixelationAsset = Request<Effect>($"{ShaderPath}{nameof(Pixelation)}", AssetRequestMode.ImmediateLoad);
            _standardFlowShaderAsset = Request<Effect>($"{ShaderPath}{nameof(StandardFlowShader)}", AssetRequestMode.ImmediateLoad);
            _dazedGraspPortalAsset = Request<Effect>($"{ShaderPath}{nameof(DazedGraspPortal)}", AssetRequestMode.ImmediateLoad);
            _maliceTrailAsset = Request<Effect>($"{ShaderPath}{nameof(MaliceTrail)}", AssetRequestMode.ImmediateLoad);

            Pixelation = _pixelationAsset.Value;
            StandardFlowShader = _standardFlowShaderAsset.Value;
            DazedGraspPortal = _dazedGraspPortalAsset.Value;
            MaliceTrail = _maliceTrailAsset.Value;

            RegisterMiscShader(_pixelationAsset, ToPassName(PixelationRegistrationName), PixelationRegistrationName);
            RegisterMiscShader(_standardFlowShaderAsset, ToPassName(StandardFlowRegistrationName), StandardFlowRegistrationName);
        }

        public override void Unload()
        {
            GameShaders.Misc.Remove(ToRegistrationKey(PixelationRegistrationName));
            GameShaders.Misc.Remove(ToRegistrationKey(StandardFlowRegistrationName));

            Pixelation = null;
            StandardFlowShader = null;
            DazedGraspPortal = null;
            MaliceTrail = null;
            _pixelationAsset = null;
            _standardFlowShaderAsset = null;
            _dazedGraspPortalAsset = null;
            _maliceTrailAsset = null;
        }

        public static string ToPassName(string oriShadername) => ShaderPrefix + oriShadername + "Pass";

        private static string ToRegistrationKey(string registrationName) => $"{ShaderPrefix}:{registrationName}";

        public static void RegisterMiscShader(Asset<Effect> shader, string passName, string registrationName)
        {
            MiscShaderData passParamRegistration = new(shader, passName);
            GameShaders.Misc[ToRegistrationKey(registrationName)] = passParamRegistration;
        }
    }
}
