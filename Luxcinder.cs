global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Microsoft.Xna.Framework;
global using Microsoft.Xna.Framework.Graphics;
global using Terraria;
global using Terraria.ID;
using Terraria.Audio;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Luxcinder.Common;
using Luxcinder.Common.Lifecycle;
using Luxcinder.Content.Menu;
using ReLogic.Content;



namespace Luxcinder
{
    // Please read https://github.com/tModLoader/tModLoader/wiki/Basic-tModLoader-Modding-Guide#mod-skeleton-contents for more information about the various files in a mod.
    public class Luxcinder : Mod
    {
        public static int m54Music;
        public static int beachMusic;

        public static Effect BrightnessShader;

        public override void PostSetupContent()
        {
            if (!Main.dedServ)
            {
                BrightnessShader = Assets.Request<Effect>("Assets/Shaders/BrightnessShader", AssetRequestMode.ImmediateLoad).Value;
            }
        }

        public override void Load()
        {
            // 注册Golden Guards死亡碎块Gore

            // 安全加载音乐资源
            MusicLoader.GetMusicSlot("Luxcinder/Assets/MenuSounds/MenuMusic/TheDeepSea");

        }

        public override void Unload()
        {
            try
            {
                // 防御性释放资源
                // tModLoader会自动处理大部分资源释放
                // 这里主要确保自定义资源的清理

                BrightnessShader = null;
                LuxLifecycle.Unload();

                // 示例：清理静态字段或单例
                // if (MyStaticResource != null)
                // {
                //     MyStaticResource.Dispose();
                //     MyStaticResource = null;
                // }

                base.Unload();
            }
            catch (Exception ex)
            {
                Logger.Error($"Error during mod unloading: {ex}");
                throw; // 重新抛出以确保tModLoader知道卸载失败
            }
        }

        public override object Call(params object[] args)
        {
            try
            {
                if (args is not { Length: > 0 } || args[0] is not string op)
                {
                    return new TagCompound
                    {
                        ["ok"] = false,
                        ["error"] = "missing_op",
                    };
                }

                switch (op)
                {
                    case "Tuning.ApiVersion":
                        return LuxTuning.ApiVersion;
                    case "Tuning.Path":
                        return LuxTuning.FilePath;
                    case "Tuning.List":
                        return LuxTuning.List(args.Length >= 2 ? args[1] as string : null);
                    case "Tuning.Get":
                    {
                        if (args.Length < 2 || args[1] is not string key)
                            return new TagCompound { ["ok"] = false, ["error"] = "missing_key" };
                        LuxTuning.TryGet(key, out TagCompound info);
                        return info;
                    }
                    case "Tuning.Set":
                    {
                        if (args.Length < 3 || args[1] is not string key)
                            return new TagCompound { ["ok"] = false, ["error"] = "missing_key_or_value" };
                        object value = args[2];
                        bool ok = LuxTuning.TrySet(key, value, out string error);
                        return new TagCompound
                        {
                            ["ok"] = ok,
                            ["key"] = key,
                            ["error"] = error ?? string.Empty,
                        };
                    }
                    case "Tuning.Reset":
                    {
                        if (args.Length < 2 || args[1] is not string key)
                            return new TagCompound { ["ok"] = false, ["error"] = "missing_key" };
                        bool ok = LuxTuning.TryReset(key, out string error);
                        return new TagCompound
                        {
                            ["ok"] = ok,
                            ["key"] = key,
                            ["error"] = error ?? string.Empty,
                        };
                    }
                    case "Tuning.Reload":
                    {
                        bool ok = LuxTuning.ReloadFromDisk(out string error);
                        return new TagCompound
                        {
                            ["ok"] = ok,
                            ["path"] = LuxTuning.FilePath,
                            ["error"] = error ?? string.Empty,
                        };
                    }
                    case "Tuning.Save":
                    {
                        bool ok = LuxTuning.SaveOverridesToDisk(out string error);
                        return new TagCompound
                        {
                            ["ok"] = ok,
                            ["path"] = LuxTuning.FilePath,
                            ["error"] = error ?? string.Empty,
                        };
                    }
                    default:
                        return new TagCompound
                        {
                            ["ok"] = false,
                            ["error"] = "unknown_op",
                            ["op"] = op,
                        };
                }
            }
            catch (Exception ex)
            {
                return new TagCompound
                {
                    ["ok"] = false,
                    ["error"] = ex.GetType().Name,
                    ["message"] = ex.Message,
                };
            }
        }

        // 自定义Gore类
        public class GoldenGuardGore : ModGore
        {
            private readonly string _texturePath;
            private readonly int _index;

            public GoldenGuardGore(string texturePath, int index)
            {
                _texturePath = texturePath;
                _index = index;
            }

            public override void SetStaticDefaults()
            {
                Terraria.ID.GoreID.Sets.SpecialAI[Type] = 0;
            }

            public override string Texture => _texturePath;

            public override string Name => $"GoldenGuardGore_{_index}";
        }
    }
}
