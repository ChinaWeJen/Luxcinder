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
        public static Effect IceRiftPortal { get; private set; }
        public static Effect FrozenRarity { get; private set; }
        public static Effect VowroseName { get; private set; }
        public static Effect PortalOrbit { get; private set; }
        public static Effect ManaAftermathBurst { get; private set; }
        public static Effect AquariusPrismBeam { get; private set; }
        public static Effect AquariusAbyssShockwave { get; private set; }
        public static Effect AquariusRefraction { get; private set; }
        public static Effect AquariusLightWalls { get; private set; }

        public static Effect FilthArrow {get; private set;}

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
            AquariusPrismBeam = LoadShader(nameof(AquariusPrismBeam));
            AquariusAbyssShockwave = LoadShader(nameof(AquariusAbyssShockwave));
            AquariusRefraction = LoadShader(nameof(AquariusRefraction));
            AquariusLightWalls = LoadShader(nameof(AquariusLightWalls));
            FilthArrow = LoadShader(nameof(FilthArrow));
            try { IceRiftPortal = LoadShader(nameof(IceRiftPortal)); }
            catch (System.Exception ex)
            {
                Mod.Logger.Warn($"[LuxShader] IceRiftPortal asset missing, portal core passes disabled: {ex.Message}");
                IceRiftPortal = null;
            }
            try { FrozenRarity = LoadShader(nameof(FrozenRarity)); }
            catch (System.Exception frozenEx)
            {
                Mod.Logger.Warn($"[LuxShader] FrozenRarity asset missing, frozen name fx disabled: {frozenEx.Message}");
                FrozenRarity = null;
            }
            try { VowroseName = LoadShader(nameof(VowroseName)); }
            catch (System.Exception vowroseEx)
            {
                Mod.Logger.Warn($"[LuxShader] VowroseName asset missing, vowrose name fx disabled: {vowroseEx.Message}");
                VowroseName = null;
            }
            try { PortalOrbit = LoadShader(nameof(PortalOrbit)); }
            catch (System.Exception orbitEx)
            {
                Mod.Logger.Warn($"[LuxShader] PortalOrbit asset missing, orbit ring fx disabled: {orbitEx.Message}");
                PortalOrbit = null;
            }
            try { ManaAftermathBurst = LoadShader(nameof(ManaAftermathBurst)); }
            catch (System.Exception aftermathEx)
            {
                Mod.Logger.Warn($"[LuxShader] ManaAftermathBurst asset missing, vowrose mana burst fx disabled: {aftermathEx.Message}");
                ManaAftermathBurst = null;
            }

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
            IceRiftPortal = null;
            FrozenRarity = null;
            VowroseName = null;
            PortalOrbit = null;
            ManaAftermathBurst = null;
            AquariusPrismBeam = null;
            AquariusAbyssShockwave = null;
            AquariusRefraction = null;
            AquariusLightWalls = null;
            _pixelationAsset = null;
            _standardFlowShaderAsset = null;
            FilthArrow = null;
        }

        public static string ToPassName(string oriShadername) => oriShadername switch
        {
            nameof(Pixelation) => "Pass0",
            nameof(StandardFlowShader) => global::Luxcinder.Common.Graphics.StandardFlowEffect.PassName,
            _ => ShaderPrefix + oriShadername + "Pass",
        };

        private static string ToRegistrationKey(string registrationName) => $"{ShaderPrefix}:{registrationName}";

        public static void RegisterMiscShader(Asset<Effect> shader, string passName, string registrationName)
        {
            if (shader.Value.CurrentTechnique.Passes[passName] == null)
                throw new System.InvalidOperationException($"Shader '{registrationName}' is missing pass '{passName}'. Rebuild its XNB from the matching FX source.");
            MiscShaderData passParamRegistration = new(shader, passName);
            GameShaders.Misc[ToRegistrationKey(registrationName)] = passParamRegistration;
        }

        private static Effect LoadShader(string name)
            => Request<Effect>($"{ShaderPath}{name}", AssetRequestMode.ImmediateLoad).Value;

#if !LUXCINDER_PRODUCTION
        internal static void RefreshDevelopmentReferences()
        {
            // Asset<T> holders update automatically; these legacy raw Effect properties need rebinding.
            foreach (var property in typeof(LuxShader).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                if (property.PropertyType == typeof(Effect) && property.GetValue(null) != null && property.SetMethod != null)
                    property.SetValue(null, LoadShader(property.Name));
        }
#endif
    }
}
