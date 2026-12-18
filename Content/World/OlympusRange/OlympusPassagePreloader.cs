using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Luxcinder.Configs;
using SubworldLibrary;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusPassagePreloader : ModSystem
{
    private const string WorkerSwitch = "-luxolympusprewarm";
    private const string RequestFile = "olympus-parent.dat";
    private const string GeneratedWorld = "Olympus.wld";
    private const string TargetKey = "Luxcinder:VoyageTarget";
    private const BindingFlags SubworldFields = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly Type Library = typeof(SubworldSystem);
    private static readonly FieldInfo Parent = Library.GetField("main", SubworldFields);
    private static readonly FieldInfo Current = Library.GetField("current", SubworldFields);
    private static readonly FieldInfo CopiedData = Library.GetField("copiedData", SubworldFields);
    private static readonly MethodInfo CopyParent = Library.GetMethod("CopyMainWorldData", SubworldFields);
    private static readonly MethodInfo Generate = Library.GetMethod("LoadSubworld", SubworldFields,
        [typeof(string), typeof(bool)]);
    private static readonly PropertyInfo ModFile = typeof(Mod).GetProperty("File", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo ModPath = ModFile?.PropertyType.GetField("path", BindingFlags.Instance | BindingFlags.Public);

    private (Guid Parent, Subworld Target) _attempted;
    private string _destination;
    private Task<string> _generation;
    private CancellationTokenSource _cancellation;

    public override void Load()
    {
        if (Main.dedServ && Terraria.Program.LaunchParameters.ContainsKey(WorkerSwitch))
            On_Main.DedServ_PostModLoad += RunWorker;
    }

    public override void Unload()
    {
        On_Main.DedServ_PostModLoad -= RunWorker;
        Cancel();
    }

    private static WorldFileData ParentWorld => SubworldSystem.Current == null
        ? Main.ActiveWorldFileData : Parent?.GetValue(null) as WorldFileData;

    internal void Prepare()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !LuxcinderWorldGenConfig.Instance.EnableOlympusRange)
            return;

        Subworld target = SubworldSystem.Current switch
        {
            null when !GetInstance<OlympusVoyage>().IsLegacyRoute() => OlympusVoyage.MainlandVoyageTarget,
            OlympusVoyageSea => GetInstance<OlympusMountainIsland>(),
            OlympusMountainIsland => GetInstance<OlympusVoyageSea>(),
            _ => null
        };
        var parent = ParentWorld;
        if (target == null || parent == null || parent.UniqueId == Guid.Empty || (parent.UniqueId, target) == _attempted)
            return;

        Cancel();
        _attempted = (parent.UniqueId, target);
        if (target is OlympusVoyageSea or OlympusConnectedIsland)
            GetInstance<OlympusSeaVoyages>().PrepareFirst(parent.Seed, OlympusDarkSea.SeaWidth, target.Height);
        if (parent.IsCloudSave || Parent == null || Current == null || CopiedData == null ||
            CopyParent == null || Generate == null || ModPath == null)
            return;

        _destination = Path.Combine(Main.WorldPath, parent.UniqueId.ToString(), target.FileName + ".wld");
        if (ExistingWorld(_destination)) return;

        try
        {
            var mods = new List<(string Name, string Path)>();
            foreach (Mod mod in ModLoader.Mods)
            {
                object file = ModFile.GetValue(mod);
                if (file == null) continue;
                string path = (string)ModPath.GetValue(file);
                if (!File.Exists(path)) return;
                mods.Add((mod.Name, Path.GetFullPath(path)));
            }
            if (!mods.Exists(mod => mod.Name == Mod.Name)) return;

            var tag = new TagCompound { [TargetKey] = target.Name };
            object formerParent = Parent.GetValue(null);
            object formerData = CopiedData.GetValue(null);
            try
            {
                Parent.SetValue(null, parent);
                CopiedData.SetValue(null, tag);
                CopyParent.Invoke(null, null);
                tag["Luxcinder:VoyageCrimson"] = WorldGen.crimson;
            }
            finally
            {
                CopiedData.SetValue(null, formerData);
                Parent.SetValue(null, formerParent);
            }

            string stage = Path.Combine(Main.WorldPath, ".olympus-prewarm-" + Guid.NewGuid().ToString("N"));
            string configs = Path.Combine(Main.SavePath, "ModConfigs");
            _cancellation = new CancellationTokenSource();
            CancellationToken token = _cancellation.Token;
            _generation = Task.Run(() => GenerateInWorker(stage, configs, tag, mods, token));
        }
        catch (Exception error) { Mod.Logger.Warn("[Olympus voyage] Could not start background generation.", error); }
    }

    public override void PostUpdateEverything()
    {
        if (_generation?.IsCompleted != true || Main.gameMenu ||
            GetInstance<OlympusVoyage>().Sailing) return;
        Publish();
    }

    internal void BeforeDeparture(Subworld target)
    {
        if (_attempted.Target != target) return;
        if (_generation?.IsCompleted == true) Publish();
        else Cancel();
    }

    private void Publish()
    {
        string stage = null;
        try
        {
            stage = _generation.GetAwaiter().GetResult();
            if (stage == null || ParentWorld?.UniqueId != _attempted.Parent || ExistingWorld(_destination))
                return;

            string world = Path.Combine(stage, GeneratedWorld);
            string modData = Path.ChangeExtension(_destination, ".twld");
            Directory.CreateDirectory(Path.GetDirectoryName(_destination));
            // The .wld is the file SubworldLibrary checks before generating.
            File.Move(Path.ChangeExtension(world, ".twld"), modData);
            try { File.Move(world, _destination); }
            catch
            {
                if (!File.Exists(_destination)) File.Delete(modData);
                throw;
            }
            Mod.Logger.Info($"[Olympus voyage] {_attempted.Target.Name} generated before departure.");
        }
        catch (Exception error) { Mod.Logger.Warn("[Olympus voyage] Background generation unavailable.", error); }
        finally
        {
            if (stage != null) _ = Task.Run(() => RemoveStage(stage));
            _generation = null;
            _cancellation?.Dispose();
            _cancellation = null;
        }
    }

    private void Cancel()
    {
        if (_generation == null) return;
        Task<string> job = _generation;
        CancellationTokenSource cancellation = _cancellation;
        _generation = null;
        _cancellation = null;
        cancellation.Cancel();
        _ = job.ContinueWith(completed =>
        {
            if (completed.IsCompletedSuccessfully && completed.Result is string stage) RemoveStage(stage);
            if (completed.IsFaulted) Mod.Logger.Warn("[Olympus voyage] Background generation ended.", completed.Exception);
            cancellation.Dispose();
        }, TaskScheduler.Default);
    }

    private static bool ExistingWorld(string path)
    {
        string data = Path.ChangeExtension(path, ".twld");
        return File.Exists(path) || File.Exists(path + ".bak") || File.Exists(data) || File.Exists(data + ".bak");
    }

    private static async Task<string> GenerateInWorker(string stage, string configs, TagCompound tag,
        List<(string Name, string Path)> mods, CancellationToken token)
    {
        bool complete = false;
        try
        {
            string modDir = Path.Combine(stage, "Mods");
            string configDir = Path.Combine(stage, "ModConfigs");
            Directory.CreateDirectory(modDir);
            Directory.CreateDirectory(configDir);
            var enabled = new List<string>();
            foreach (var (name, path) in mods)
            {
                token.ThrowIfCancellationRequested();
                File.Copy(path, Path.Combine(modDir, name + ".tmod"));
                enabled.Add(name);
            }
            if (Directory.Exists(configs))
                foreach (string config in Directory.EnumerateFiles(configs, "*.json"))
                    File.Copy(config, Path.Combine(configDir, Path.GetFileName(config)));
            File.WriteAllText(Path.Combine(modDir, "enabled.json"), JsonSerializer.Serialize(enabled));
            TagIO.ToFile(tag, Path.Combine(stage, RequestFile));
            token.ThrowIfCancellationRequested();

            var start = new ProcessStartInfo(Environment.ProcessPath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = AppContext.BaseDirectory
            };
            if (string.Equals(Path.GetFileNameWithoutExtension(start.FileName), "dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(Assembly.GetEntryAssembly().Location);
            foreach (string argument in new[] { "-server", "-nosteam", "-tmlsavedirectory", stage, WorkerSwitch })
                start.ArgumentList.Add(argument);

            using Process worker = Process.Start(start);
            try
            {
                await worker.WaitForExitAsync(token).WaitAsync(TimeSpan.FromMinutes(3), token);
                string world = Path.Combine(stage, GeneratedWorld);
                if (worker.ExitCode != 0 || !File.Exists(world) || !File.Exists(Path.ChangeExtension(world, ".twld")))
                    throw new IOException("The background server did not produce both world files.");
                complete = true;
                return stage;
            }
            finally
            {
                if (!worker.HasExited)
                {
                    worker.Kill();
                    await worker.WaitForExitAsync();
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return null; }
        finally
        {
            if (!complete) RemoveStage(stage);
        }
    }

    private static void RemoveStage(string stage)
    {
        try { Directory.Delete(stage, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void RunWorker(On_Main.orig_DedServ_PostModLoad orig, Main game, out bool reloadMods)
    {
        reloadMods = false;
        try
        {
            string stage = Main.SavePath;
            var tag = TagIO.FromFile(Path.Combine(stage, RequestFile));
            Main.netMode = NetmodeID.Server;
            WorldGen.crimson = tag.GetBool("Luxcinder:VoyageCrimson");
            Parent.SetValue(null, new WorldFileData());
            CopiedData.SetValue(null, tag);
            if (!Mod.TryFind<Subworld>(tag.GetString(TargetKey), out var target) ||
                target is not (OlympusVoyageSea or OlympusMountainIsland or OlympusConnectedIsland))
                throw new InvalidDataException("Unknown Olympus world for generation.");
            Current.SetValue(null, target);
            Generate.Invoke(null, [Path.Combine(stage, GeneratedWorld), false]);
            Environment.Exit(0);
        }
        catch (Exception error)
        {
            Mod.Logger.Error("[Olympus voyage] Background server generation failed.", error);
            Environment.Exit(1);
        }
    }
}
