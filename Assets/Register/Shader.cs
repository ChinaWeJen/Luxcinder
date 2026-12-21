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
        private static Asset<Effect> _uiFogPanelAsset;
        private static Asset<Effect> _uiFogAsset;

        public static Effect Pixelation { get; private set; }
        public static Effect StandardFlowShader { get; private set; }
        public static Effect UIFogPanel => _uiFogPanelAsset?.Value;
        public static Effect UIFog => _uiFogAsset?.Value;
        public static Effect BrightnessShader { get; private set; }
        public static Effect MaliceTrail { get; private set; }
        public static Effect RingTrail { get; private set; }
        public static Effect BloodSlashTrail { get; private set; }
        /// <summary>合金撕裂者重剑挥砍拖尾：银蓝冷边 + 熔金热芯 + 金属高光带 + 星火（AlloySlashTrail.fx）。</summary>
        public static Effect AlloySlashTrail { get; private set; }
        /// <summary>噩梦契约挥砍拖尾：冷紫双亮边 + 虚空雷纹裂隙 + 雾流潮汐 + 星屑（NightmareContractSlashTrail.fx）。</summary>
        public static Effect NightmareContractSlashTrail { get; private set; }
        /// <summary>嗜血之刃挥砍拖尾：猩红双血边 + 灼热血芯 + 流动血纹 + 湿亮反光 + 血珠（BloodthirstySlashTrail.fx）。</summary>
        public static Effect BloodthirstySlashTrail { get; private set; }
        /// <summary>
        /// 血匕首起飞 / 落地冲击（BloodImpact.fx）：一个 effect 两个 pass ——
        /// pass0 蹬地起飞（压地暗盘 + 向下半圈），pass1 落地血泊（不规则血泊 + 冠状溅射）。
        /// </summary>
        public static Effect BloodImpact { get; private set; }
        internal static Effect BoatWaterWake { get; private set; }
        public static Effect BloodWave { get; private set; }
        public static Effect StrangeConstruction { get; private set; }
        public static Effect IceCrackTrail { get; private set; }
        public static Effect MuzzleSpark { get; private set; }
        public static Effect IceRiftPortal { get; private set; }
        public static Effect FrostThunderPillar { get; private set; }
        public static Effect FrozenRarity { get; private set; }
        public static Effect VowroseName { get; private set; }
        public static Effect PortalOrbit { get; private set; }
        public static Effect ManaAftermathBurst { get; private set; }
        public static Effect AquariusPrismBeam { get; private set; }
        public static Effect AquariusAbyssShockwave { get; private set; }
        public static Effect AquariusRefraction { get; private set; }
        public static Effect AquariusLightWalls { get; private set; }
        public static Effect LaserBeam { get; private set; }
        public static Effect LaserOriginVeil { get; private set; }
        public static Effect WarningSector { get; private set; }
        public static Effect SweepCharge { get; private set; }
        public static Effect RadialPulse { get; private set; }
        /// <summary>腐影轰击爆点：白热核 + 双圈串珠 + 火星（BombardBurst.fx）。</summary>
        public static Effect BombardBurst { get; private set; }
        /// <summary>纵火者火场爆燃：橙红火团 + 像素等宽火环 + 火舌 + 火星，不混白的火焰爆点（FireBurst.fx）。</summary>
        public static Effect FireBurst { get; private set; }
        public static Effect RotfangCharge { get; private set; }
        public static Effect RotfangBlink { get; private set; }
        public static Effect DreamcoreHalo { get; private set; }
        public static Effect ScreenShatterShard { get; private set; }
        public static Effect NightmareDreamFog { get; private set; }
        public static Effect WhipSlamFog { get; private set; }
        public static Effect NightmareVine { get; private set; }
        public static Effect LaserScorch { get; private set; }
        /// <summary>Lux 主题首页左下角 “LuxSR已启用” 标识的高维体图标（AE 分层烘焙素材 + 动态着色器，MainMenuLuxSRHypercube.fx）。</summary>
        public static Effect MainMenuLuxSRHypercube { get; private set; }
        internal static Effect OlympusFloatingBuildingMist { get; private set; }

        public static Effect FilthArrow {get; private set;}

        public override void Load()
        {
            if (Main.dedServ)
                return;

            _pixelationAsset = Request<Effect>($"{ShaderPath}{nameof(Pixelation)}", AssetRequestMode.ImmediateLoad);
            _standardFlowShaderAsset = Request<Effect>($"{ShaderPath}{nameof(StandardFlowShader)}", AssetRequestMode.ImmediateLoad);
            _uiFogPanelAsset = Request<Effect>($"{ShaderPath}{nameof(UIFogPanel)}", AssetRequestMode.ImmediateLoad);
            _uiFogAsset = Request<Effect>($"{ShaderPath}{nameof(UIFog)}", AssetRequestMode.ImmediateLoad);

            Pixelation = _pixelationAsset.Value;
            StandardFlowShader = _standardFlowShaderAsset.Value;
            BrightnessShader = LoadShader(nameof(BrightnessShader));
            MaliceTrail = LoadShader(nameof(MaliceTrail));
            RingTrail = LoadShader(nameof(RingTrail));
            try { BoatWaterWake = LoadShader(nameof(BoatWaterWake)); }
            catch (System.Exception ex)
            {
                Mod.Logger.Warn($"[LuxShader] BoatWaterWake unavailable, boat surface effects disabled: {ex.Message}");
            }
            try { OlympusFloatingBuildingMist = LoadShader(nameof(OlympusFloatingBuildingMist)); }
            catch (System.Exception ex)
            {
                Mod.Logger.Warn($"[LuxShader] OlympusFloatingBuildingMist unavailable: {ex.Message}");
            }
            try { BloodSlashTrail = LoadShader(nameof(BloodSlashTrail)); }
            catch (System.Exception slashEx)
            {
                Mod.Logger.Warn($"[LuxShader] BloodSlashTrail asset missing, bloodthirsty slash falls back to RingTrail: {slashEx.Message}");
                BloodSlashTrail = null;
            }
            Mod.Logger.Info($"[LuxShader] BloodSlashTrail: {(BloodSlashTrail is null ? "missing (RingTrail fallback)" : "loaded")}");
            try { AlloySlashTrail = LoadShader(nameof(AlloySlashTrail)); }
            catch (System.Exception alloySlashEx)
            {
                Mod.Logger.Warn($"[LuxShader] AlloySlashTrail asset missing, alloy ripper swing falls back to BloodSlashTrail: {alloySlashEx.Message}");
                AlloySlashTrail = null;
            }
            Mod.Logger.Info($"[LuxShader] AlloySlashTrail: {(AlloySlashTrail is null ? "missing (BloodSlashTrail fallback)" : "loaded")}");
            try { NightmareContractSlashTrail = LoadShader(nameof(NightmareContractSlashTrail)); }
            catch (System.Exception nightmareSlashEx)
            {
                Mod.Logger.Warn($"[LuxShader] NightmareContractSlashTrail asset missing, nightmare contract swing falls back to BloodSlashTrail: {nightmareSlashEx.Message}");
                NightmareContractSlashTrail = null;
            }
            Mod.Logger.Info($"[LuxShader] NightmareContractSlashTrail: {(NightmareContractSlashTrail is null ? "missing (BloodSlashTrail fallback)" : "loaded")}");
            try { BloodthirstySlashTrail = LoadShader(nameof(BloodthirstySlashTrail)); }
            catch (System.Exception bloodthirstySlashEx)
            {
                Mod.Logger.Warn($"[LuxShader] BloodthirstySlashTrail asset missing, bloodthirsty blade swing falls back to BloodSlashTrail: {bloodthirstySlashEx.Message}");
                BloodthirstySlashTrail = null;
            }
            Mod.Logger.Info($"[LuxShader] BloodthirstySlashTrail: {(BloodthirstySlashTrail is null ? "missing (BloodSlashTrail fallback)" : "loaded")}");
            try { BloodImpact = LoadShader(nameof(BloodImpact)); }
            catch (System.Exception impactEx)
            {
                Mod.Logger.Warn($"[LuxShader] BloodImpact asset missing, pounce launch/landing falls back to RingTrail: {impactEx.Message}");
                BloodImpact = null;
            }
            Mod.Logger.Info($"[LuxShader] BloodImpact: {(BloodImpact is null ? "missing (RingTrail fallback)" : "loaded")}");
            try { BloodWave = LoadShader(nameof(BloodWave)); }
            catch (System.Exception waveEx)
            {
                Mod.Logger.Warn($"[LuxShader] BloodWave asset missing, blood wave falls back to sprite layers: {waveEx.Message}");
                BloodWave = null;
            }
            Mod.Logger.Info($"[LuxShader] BloodWave: {(BloodWave is null ? "missing (sprite fallback)" : "loaded")}");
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
            try { FrostThunderPillar = LoadShader(nameof(FrostThunderPillar)); }
            catch (System.Exception thunderEx)
            {
                Mod.Logger.Warn($"[LuxShader] FrostThunderPillar asset missing, sky lightning falls back to pixel bolts: {thunderEx.Message}");
                FrostThunderPillar = null;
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
            try { LaserBeam = LoadShader(nameof(LaserBeam)); }
            catch (System.Exception laserEx)
            {
                Mod.Logger.Warn($"[LuxShader] LaserBeam asset missing, nightmare laser falls back to sprites: {laserEx.Message}");
                LaserBeam = null;
            }
            try { SweepCharge = LoadShader(nameof(SweepCharge)); }
            catch (System.Exception sweepEx)
            {
                Mod.Logger.Warn($"[LuxShader] SweepCharge asset missing, 120° sweep charge telegraph falls back to dust: {sweepEx.Message}");
                SweepCharge = null;
            }
            try { LaserOriginVeil = LoadShader(nameof(LaserOriginVeil)); }
            catch (System.Exception veilEx)
            {
                Mod.Logger.Warn($"[LuxShader] LaserOriginVeil asset missing, laser origin veil disabled: {veilEx.Message}");
                LaserOriginVeil = null;
            }
            try { WarningSector = LoadShader(nameof(WarningSector)); }
            catch (System.Exception sectorEx)
            {
                Mod.Logger.Warn($"[LuxShader] WarningSector asset missing, 360° warning sector disabled: {sectorEx.Message}");
                WarningSector = null;
            }
            try { RadialPulse = LoadShader(nameof(RadialPulse)); }
            catch (System.Exception pulseEx)
            {
                Mod.Logger.Warn($"[LuxShader] RadialPulse asset missing, bombard telegraph falls back to rings: {pulseEx.Message}");
                RadialPulse = null;
            }
            try { BombardBurst = LoadShader(nameof(BombardBurst)); }
            catch (System.Exception burstEx)
            {
                Mod.Logger.Warn($"[LuxShader] BombardBurst asset missing, bombard explosion falls back to sprites: {burstEx.Message}");
                BombardBurst = null;
            }
            try { FireBurst = LoadShader(nameof(FireBurst)); }
            catch (System.Exception fireBurstEx)
            {
                Mod.Logger.Warn($"[LuxShader] FireBurst asset missing, arsonist fire patch burst falls back to dust: {fireBurstEx.Message}");
                FireBurst = null;
            }
            Mod.Logger.Info($"[LuxShader] FireBurst: {(FireBurst is null ? "missing (dust fallback)" : "loaded")}");
            try { RotfangCharge = LoadShader(nameof(RotfangCharge)); }
            catch (System.Exception rotfangEx)
            {
                Mod.Logger.Warn($"[LuxShader] RotfangCharge asset missing, dagger charge falls back to rings: {rotfangEx.Message}");
                RotfangCharge = null;
            }
            try { RotfangBlink = LoadShader(nameof(RotfangBlink)); }
            catch (System.Exception blinkEx)
            {
                Mod.Logger.Warn($"[LuxShader] RotfangBlink asset missing, execution blink falls back to dust: {blinkEx.Message}");
                RotfangBlink = null;
            }
            try { DreamcoreHalo = LoadShader(nameof(DreamcoreHalo)); }
            catch (System.Exception haloEx)
            {
                Mod.Logger.Warn($"[LuxShader] DreamcoreHalo asset missing, inventory glow disabled: {haloEx.Message}");
                DreamcoreHalo = null;
            }
            try { ScreenShatterShard = LoadShader(nameof(ScreenShatterShard)); }
            catch (System.Exception shatterEx)
            {
                Mod.Logger.Warn($"[LuxShader] ScreenShatterShard asset missing, screen shatter disabled: {shatterEx.Message}");
                ScreenShatterShard = null;
            }
            try { NightmareDreamFog = LoadShader(nameof(NightmareDreamFog)); }
            catch (System.Exception fogEx)
            {
                Mod.Logger.Warn($"[LuxShader] NightmareDreamFog asset missing, InfiniteNightmare falls back to sprite fog: {fogEx.Message}");
                NightmareDreamFog = null;
            }
            try { WhipSlamFog = LoadShader(nameof(WhipSlamFog)); }
            catch (System.Exception whipFogEx)
            {
                Mod.Logger.Warn($"[LuxShader] WhipSlamFog asset missing, bitter whip slam falls back to plain dust: {whipFogEx.Message}");
                WhipSlamFog = null;
            }
            try { NightmareVine = LoadShader(nameof(NightmareVine)); }
            catch (System.Exception vineEx)
            {
                Mod.Logger.Warn($"[LuxShader] NightmareVine asset missing, flower vine falls back to bloom beads: {vineEx.Message}");
                NightmareVine = null;
            }
            try { LaserScorch = LoadShader(nameof(LaserScorch)); }
            catch (System.Exception scorchEx)
            {
                Mod.Logger.Warn($"[LuxShader] LaserScorch asset missing, laser scorch trail disabled: {scorchEx.Message}");
                LaserScorch = null;
            }
            try { MainMenuLuxSRHypercube = LoadShader(nameof(MainMenuLuxSRHypercube)); }
            catch (System.Exception hypercubeEx)
            {
                Mod.Logger.Warn($"[LuxShader] MainMenuLuxSRHypercube asset missing, LuxSR badge falls back to CPU tesseract: {hypercubeEx.Message}");
                MainMenuLuxSRHypercube = null;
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
            MaliceTrail = null;
            RingTrail = null;
            BloodSlashTrail = null;
            AlloySlashTrail = null;
            NightmareContractSlashTrail = null;
            BloodthirstySlashTrail = null;
            BloodImpact = null;
            BoatWaterWake = null;
            BloodWave = null;
            StrangeConstruction = null;
            IceCrackTrail = null;
            MuzzleSpark = null;
            IceRiftPortal = null;
            FrostThunderPillar = null;
            FrozenRarity = null;
            VowroseName = null;
            PortalOrbit = null;
            ManaAftermathBurst = null;
            AquariusPrismBeam = null;
            AquariusAbyssShockwave = null;
            AquariusRefraction = null;
            AquariusLightWalls = null;
            LaserBeam = null;
            LaserOriginVeil = null;
            WarningSector = null;
            SweepCharge = null;
            RadialPulse = null;
            BombardBurst = null;
            FireBurst = null;
            RotfangCharge = null;
            RotfangBlink = null;
            DreamcoreHalo = null;
            ScreenShatterShard = null;
            NightmareDreamFog = null;
            WhipSlamFog = null;
            NightmareVine = null;
            LaserScorch = null;
            MainMenuLuxSRHypercube = null;
            OlympusFloatingBuildingMist = null;
            _pixelationAsset = null;
            _standardFlowShaderAsset = null;
            _uiFogPanelAsset = null;
            _uiFogAsset = null;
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
            => Request<Effect>(ResolveShaderPath(name), AssetRequestMode.ImmediateLoad).Value;

        /// <summary>
        /// 少数移植/特殊位置的 shader 不在 <c>Assets/Shaders</c> 下（例如 <c>phantom/</c> 里从 Phantom 搬来的）。
        /// 这里统一做路径覆盖，Load 和开发期热重载（<see cref="RefreshDevelopmentReferences"/>）都会走同一份表。
        /// </summary>
        internal static readonly System.Collections.Generic.Dictionary<string, string> ShaderPathOverrides = new()
        {
            [nameof(ScreenShatterShard)] = "Luxcinder/phantom/ScreenShatterShard",
        };

        private static string ResolveShaderPath(string name)
            => ShaderPathOverrides.TryGetValue(name, out string custom) ? custom : $"{ShaderPath}{name}";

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
