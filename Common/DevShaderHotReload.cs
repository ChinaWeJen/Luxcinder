#if !LUXCINDER_PRODUCTION
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;

namespace Luxcinder.Common;

/// <summary>
/// 开发期 shader 热重载（只在非 Production 构建存在）。
/// <para>
/// 改完 <c>Assets/Shaders/XXX.fx</c> 存盘，进游戏按 <b>F9</b>：
/// 用 fxc 现编成 .fxo → <c>new Effect(device, bytes)</c> → 直接替换 <see cref="LuxShader"/> 上的引用。
/// 不需要重启、不需要打包、也不需要 xnb。
/// </para>
/// </summary>
public sealed class DevShaderHotReload : ModSystem
{
    private static string _fxc;
    private static string _shaderDir;
    private static KeyboardState _prevKeys;
    private static bool _prevValid;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        _fxc = Path.Combine(Path.GetTempPath(), "opencode", "fxc", "fxc.exe");
        _shaderDir = Path.Combine(ModLoader.ModPath, "..", "ModSources", "Luxcinder", "Assets", "Shaders");
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || !Main.instance.IsActive)
            return;

        KeyboardState keys = Main.keyState;
        bool pressed = keys.IsKeyDown(Keys.F9)
            && (!_prevValid || _prevKeys.IsKeyUp(Keys.F9));
        _prevKeys = keys;
        _prevValid = true;
        if (!pressed)
            return;

        ReloadAll();
        _prevKeys = keys;
    }

    /// <summary>把所有能编的 .fx 现编并替换引用，返回成功数量。</summary>
    private void ReloadAll()
    {
        if (!Directory.Exists(_shaderDir) || !File.Exists(_fxc))
        {
            Mod.Logger.Warn($"[ShaderHotReload] fxc 或源目录不存在: fxc={_fxc} dir={_shaderDir}");
            return;
        }

        GraphicsDevice device = Main.instance.GraphicsDevice;
        int ok = 0;
        int fail = 0;

        foreach (PropertyInfo prop in typeof(LuxShader).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (prop.PropertyType != typeof(Effect) || prop.SetMethod is null)
                continue;

            string fx = Path.Combine(_shaderDir, prop.Name + ".fx");
            if (!File.Exists(fx))
                continue;

            string fxo = Path.Combine(Path.GetTempPath(), "opencode", "fxc", prop.Name + ".hot.fxo");
            try
            {
                var psi = new ProcessStartInfo(_fxc, $"/T fx_2_0 /nologo /Fo \"{fxo}\" \"{fx}\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                using (Process proc = Process.Start(psi))
                    proc.WaitForExit(15000);

                if (!File.Exists(fxo))
                {
                    fail++;
                    Mod.Logger.Warn($"[ShaderHotReload] {prop.Name}: fxc 没有产出 fxo");
                    continue;
                }

                byte[] bytes = File.ReadAllBytes(fxo);
                if (bytes.Length < 16)
                {
                    fail++;
                    continue;
                }

                var fresh = new Effect(device, bytes);
                prop.SetValue(null, fresh);
                ok++;
            }
            catch (Exception ex)
            {
                fail++;
                Mod.Logger.Warn($"[ShaderHotReload] {prop.Name}: {ex.Message}");
            }
        }

        Mod.Logger.Info($"[ShaderHotReload] 重新编译完成 ok={ok} fail={fail}");
        return;
    }
}
#endif
