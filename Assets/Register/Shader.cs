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
        public static Effect Pixelation;
        public static Effect StandardFlowShader;
        public override void Load()
        {
            if (Main.dedServ)
                return;

            static Effect LoadShader(string path)
            {
                return Request<Effect>($"{ShaderPath}{path}", AssetRequestMode.ImmediateLoad).Value;
            }
            Pixelation = LoadShader(nameof(Pixelation));
            StandardFlowShader = LoadShader(nameof(StandardFlowShader));

            RegisterMiscShader(Pixelation, ToPassName(nameof(Pixelation)), nameof(Pixelation));
            RegisterMiscShader(StandardFlowShader, ToPassName(nameof(StandardFlowShader)), nameof(StandardFlowShader));
        }
        public override void Unload()
        {
            Pixelation = null;
            StandardFlowShader = null;
        }
        public static string ToPassName(string oriShadername) => ShaderPrefix + oriShadername + "Pass";
        public static void RegisterMiscShader(Effect shader, string passName, string registrationName)
        {
            Ref<Effect> shaderPointer = new(shader);
            MiscShaderData passParamRegistration = new(shaderPointer, passName);
            GameShaders.Misc[$"{ShaderPrefix}:{registrationName}"] = passParamRegistration;
        }
    }
}
