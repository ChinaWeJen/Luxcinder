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

    private sealed record Preload(Guid Parent, string Destination, Task<string> Generation, CancellationTokenSource Cancellation);
    private readonly Dictionary<Subworld, Preload> _jobs = [];
    private readonly HashSet<Subworld> _attempted = [];
    private Guid _parent;

    public override void Load()
    {
        if (Main.dedServ && Terraria.Program.LaunchParameters.ContainsKey(WorkerSwitch))
            On_Main.DedServ_PostModLoad += RunWorker;
    }

    public override void Unload()
    {
        On_Main.DedServ_PostModLoad -= RunWorker;
        CancelAll();
    }

    private static WorldFileData ParentWorld => SubworldSystem.Current == null
        ? Main.ActiveWorldFileData : Parent?.GetValue(null) as WorldFileData;

    internal void Prepare()
    {
        if (OlympusMainWorld.Active || Main.netMode != NetmodeID.SinglePlayer || !LuxcinderWorldGenConfig.Instance.EnableOlympusRange)
            return;

        WorldFileData parent = ParentWorld;
        if (parent == null || parent.UniqueId == Guid.Empty) return;
        if (_parent != parent.UniqueId)
        {
            CancelAll();
            _attempted.Clear();
            _parent = parent.UniqueId;
        }

        if (SubworldSystem.Current == null && !GetInstance<OlympusVoyage>().IsLegacyRoute())
        {
            Subworld crossing = OlympusVoyage.MainlandVoyageTarget;
            PrepareTarget(parent, crossing);
            if (crossing is OlympusVoyageSea) PrepareTarget(parent, GetInstance<OlympusMountainIsland>());
        }
        else if (SubworldSystem.Current is OlympusVoyageSea)
            PrepareTarget(parent, GetInstance<OlympusMountainIsland>());
        else if (SubworldSystem.Current is OlympusMountainIsland)
            PrepareTarget(parent, GetInstance<OlympusVoyageSea>());
    }

    private void PrepareTarget(WorldFileData parent, Subworld target)
    {
        if (!_attempted.Add(target)) return;
        if (target is OlympusVoyageSea or OlympusConnectedIsland)
            GetInstance<OlympusSeaVoyages>().PrepareFirst(parent.Seed, OlympusDarkSea.SeaWidth, target.Height);
        if (parent.IsCloudSave || Parent == null || Current == null || CopiedData == null ||
            CopyParent == null || Generate == null || ModPath == null)
            return;

        string destination = Path.Combine(Main.WorldPath, parent.UniqueId.ToString(), target.FileName + ".wld");
        if (ExistingWorld(destination)) return;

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
            var cancellation = new CancellationTokenSource();
            CancellationToken token = cancellation.Token;
            var generation = Task.Run(() => GenerateInWorker(stage, configs, tag, mods, token));
            _jobs.Add(target, new Preload(parent.UniqueId, destination, generation, cancellation));
        }
        catch (Exception error) { Mod.Logger.Warn("[Olympus voyage] Could not start background generation.", error); }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || GetInstance<OlympusVoyage>().Sailing) return;
        foreach (var (target, job) in _jobs)
        {
            if (!job.Generation.IsCompleted) continue;
            Publish(target, job);
            return;
        }
    }

    internal bool IsPreparing(Subworld target) =>
        _jobs.TryGetValue(target, out Preload job) && !job.Generation.IsCompleted && ParentWorld?.UniqueId == job.Parent;

    internal void BeforeDeparture(Subworld target)
    {
        if (!_jobs.TryGetValue(target, out Preload job)) return;
        if (job.Generation.IsCompleted) Publish(target, job);
        else Cancel(target, job);
    }

    private void Publish(Subworld target, Preload job)
    {
        _jobs.Remove(target);
        string stage = null;
        try
        {
            stage = job.Generation.GetAwaiter().GetResult();
            if (stage == null || ParentWorld?.UniqueId != job.Parent || ExistingWorld(job.Destination))
                return;

            string world = Path.Combine(stage, GeneratedWorld);
            string modData = Path.ChangeExtension(job.Destination, ".twld");
            Directory.CreateDirectory(Path.GetDirectoryName(job.Destination));
            // The .wld is the file SubworldLibrary checks before generating.
            File.Move(Path.ChangeExtension(world, ".twld"), modData);
            try { File.Move(world, job.Destination); }
            catch
            {
                if (!File.Exists(job.Destination)) File.Delete(modData);
                throw;
            }
            Mod.Logger.Info($"[Olympus voyage] {target.Name} generated before departure.");
        }
        catch (Exception error) { Mod.Logger.Warn("[Olympus voyage] Background generation unavailable.", error); }
        finally
        {
            if (stage != null) _ = Task.Run(() => RemoveStage(stage));
            job.Cancellation.Dispose();
        }
    }

    private void CancelAll()
    {
        foreach (var (target, job) in _jobs.ToArray())
            Cancel(target, job);
    }

    private void Cancel(Subworld target, Preload job)
    {
        _jobs.Remove(target);
        // Cancel can run the process-wait continuation inline. Keep shutdown and cleanup off the game thread.
        _ = Task.Run(async () =>
        {
            try
            {
                job.Cancellation.Cancel();
                if (await job.Generation is string stage) RemoveStage(stage);
            }
            catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested) { }
            catch (Exception error) { Mod.Logger.Warn("[Olympus voyage] Background generation ended.", error); }
            finally { job.Cancellation.Dispose(); }
        });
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
                    worker.Kill(entireProcessTree: true);
                }
                await worker.WaitForExitAsync();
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
            // LoadSubworld raises OnWorldLoad. This worker only writes a save and never hosts players.
            GetInstance<SubworldLibrary.Config>().PreloadSubservers = false;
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
