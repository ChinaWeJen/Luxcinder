using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Assets.Register
{
    public class LuxShader : ModSystem
    {
        private const string ShaderPath = "Luxcinder/Assets/Shaders/";
        internal const string ShaderPrefix = "Luxcinder";
        private const string PixelationRegistrationName = nameof(Pixelation);
        private const string StandardFlowRegistrationName = nameof(StandardFlowShader);

        private static Asset<Effect> _pixelationAsset;
        private static Asset<Effect> _standardFlowShaderAsset;

        public static Effect Pixelation { get; private set; }
        public static Effect StandardFlowShader { get; private set; }
        public static Effect BrightnessShader { get; private set; }
        public static Effect DazedGraspPortal { get; private set; }
        public static Effect MaliceTrail { get; private set; }
        public static Effect RingTrail { get; private set; }
        public static Effect NightmarePoisonGas { get; private set; }
        public static Effect StrangeConstruction { get; private set; }
        public static Effect IceCrackTrail { get; private set; }
        public static Effect MuzzleSpark { get; private set; }

        public override void Load()
        {
            if (Main.dedServ)
                return;

            _pixelationAsset = Request<Effect>($"{ShaderPath}{nameof(Pixelation)}", AssetRequestMode.ImmediateLoad);
            _standardFlowShaderAsset = Request<Effect>($"{ShaderPath}{nameof(StandardFlowShader)}", AssetRequestMode.ImmediateLoad);

            Pixelation = _pixelationAsset.Value;
            StandardFlowShader = _standardFlowShaderAsset.Value;
            BrightnessShader = LoadShader(nameof(BrightnessShader));
            DazedGraspPortal = LoadShader(nameof(DazedGraspPortal));
            MaliceTrail = LoadShader(nameof(MaliceTrail));
            RingTrail = LoadShader(nameof(RingTrail));
            NightmarePoisonGas = LoadShader(nameof(NightmarePoisonGas));
            StrangeConstruction = LoadShader(nameof(StrangeConstruction));
            IceCrackTrail = LoadShader(nameof(IceCrackTrail));
            MuzzleSpark = LoadShader(nameof(MuzzleSpark));

            RegisterMiscShader(_pixelationAsset, ToPassName(PixelationRegistrationName), PixelationRegistrationName);
            RegisterMiscShader(_standardFlowShaderAsset, ToPassName(StandardFlowRegistrationName), StandardFlowRegistrationName);
        }

        public override void Unload()
        {
            GameShaders.Misc.Remove(ToRegistrationKey(PixelationRegistrationName));
            GameShaders.Misc.Remove(ToRegistrationKey(StandardFlowRegistrationName));

            Pixelation = null;
            StandardFlowShader = null;
            BrightnessShader = null;
            DazedGraspPortal = null;
            MaliceTrail = null;
            RingTrail = null;
            NightmarePoisonGas = null;
            StrangeConstruction = null;
            IceCrackTrail = null;
            MuzzleSpark = null;
            _pixelationAsset = null;
            _standardFlowShaderAsset = null;
        }

        public static string ToPassName(string oriShadername) => ShaderPrefix + oriShadername + "Pass";

        private static string ToRegistrationKey(string registrationName) => $"{ShaderPrefix}:{registrationName}";

        public static void RegisterMiscShader(Asset<Effect> shader, string passName, string registrationName)
        {
            MiscShaderData passParamRegistration = new(shader, passName);
            GameShaders.Misc[ToRegistrationKey(registrationName)] = passParamRegistration;
        }

        private static Effect LoadShader(string name)
            => Request<Effect>($"{ShaderPath}{name}", AssetRequestMode.ImmediateLoad).Value;
    }
}
