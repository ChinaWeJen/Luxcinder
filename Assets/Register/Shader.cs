using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Assets.Register
{
    public class LuxShader : ModSystem
    {
        private const string ShaderPath = "Luxcinder/Assets/Shaders/";

        public static Effect Pixelation { get; private set; }
        public static Effect StandardFlowShader { get; private set; }
        public static Effect BrightnessShader { get; private set; }

        public override void Load()
        {
            if (Main.dedServ)
                return;

            Pixelation = LoadShader(nameof(Pixelation));
            StandardFlowShader = LoadShader(nameof(StandardFlowShader));
            BrightnessShader = LoadShader(nameof(BrightnessShader));
        }

        public override void Unload()
        {
            Pixelation = null;
            StandardFlowShader = null;
            BrightnessShader = null;
        }

        private static Effect LoadShader(string name)
            => Request<Effect>($"{ShaderPath}{name}", AssetRequestMode.ImmediateLoad).Value;
    }
}
