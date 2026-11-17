using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Runtime.InteropServices;

if (args.Length < 3) throw new ArgumentException("Pass the Luxcinder source, tModLoader install, and production DLL paths.");
string mod = Path.GetFullPath(args[0]), install = Path.GetFullPath(args[1]);
string tool = Path.Combine(mod, "Tools/LuxcinderDevTools");
string targetDll = args.Length > 3 ? Path.GetFullPath(args[3]) : Path.Combine(mod, "bin/DevToolsBuild/Development/Luxcinder.dll");
string toolDll = args.Length > 4 ? Path.GetFullPath(args[4]) : Path.Combine(tool, "bin/DevToolsBuild/Development/LuxcinderDevTools.dll");
int checks = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception(label); checks++; Console.WriteLine("PASS " + label); }
void InspectIsolation(string path, bool production)
{
    using var file = File.OpenRead(path); using var pe = new PEReader(file); var md = pe.GetMetadataReader();
    string[] names = md.TypeDefinitions.Select(h => md.GetTypeDefinition(h)).Select(t => md.GetString(t.Namespace) + "." + md.GetString(t.Name)).ToArray();
    string[] refs = md.AssemblyReferences.Select(h => md.GetString(md.GetAssemblyReference(h).Name)).ToArray();
    Check(!refs.Any(n => n is "LuxcinderDevTools" or "HEROsMod" || (!production && n == "Luxcinder")), production ? "production has no tooling assembly dependency" : "tool has no gameplay or HERO assembly dependency");
    if (!production) return;
    Check(!names.Any(n => n.Contains("DevelopmentBridge") || n.EndsWith(".HotReloadSystem") || n.EndsWith(".ShaderCompiler") || n.EndsWith(".HotReloadCommand")), "production contains no development bridge, watcher or compiler types");
    var entry = md.TypeDefinitions.Select(h => md.GetTypeDefinition(h)).Single(t => md.GetString(t.Namespace) == "Luxcinder" && md.GetString(t.Name) == "Luxcinder");
    Check(!entry.GetMethods().Any(h => md.GetString(md.GetMethodDefinition(h).Name) == "Call"), "production excludes development Mod.Call entry");
}
InspectIsolation(Path.GetFullPath(args[2]), true); InspectIsolation(toolDll, false);
var dlls = Directory.GetFiles(install, "*.dll", SearchOption.AllDirectories).Concat(new[]{targetDll, toolDll})
    .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
AssemblyLoadContext.Default.Resolving += (ctx, name) => dlls.TryGetValue(name.Name!, out var p) ? ctx.LoadFromAssemblyPath(p) : null;
var fna = Assembly.LoadFrom(dlls["FNA"]);
NativeLibrary.SetDllImportResolver(fna, (n,a,p) => { string path=install+"/Libraries/Native/Windows/"+n+(n.EndsWith(".dll")?"":".dll"); return File.Exists(path)?NativeLibrary.Load(path):IntPtr.Zero; });
var tml=Assembly.LoadFrom(install+"/tModLoader.dll"); var lux=Assembly.LoadFrom(targetDll); var tools=Assembly.LoadFrom(toolDll);
const BindingFlags flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
string root=Path.Combine(Path.GetTempPath(),"LuxDevToolsTests",Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root); File.WriteAllText(root+"/Luxcinder.csproj","test");
var main=tml.GetType("Terraria.Main")!; var program=tml.GetType("Terraria.Program")!;
program.GetField("SavePath",flags)!.SetValue(null,root);
program.GetField("<MainThread>k__BackingField",flags)!.SetValue(null,Thread.CurrentThread);
main.GetField("gameMenu",flags)!.SetValue(null,true); main.GetField("netMode",flags)!.SetValue(null,0);
var modType=tml.GetType("Terraria.ModLoader.Mod")!;
var owner=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(lux.GetType("Luxcinder.Luxcinder")!);
var toolOwner=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(tools.GetType("LuxcinderDevTools.LuxcinderDevTools")!);
modType.GetProperty("SourceFolder",flags)!.SetValue(owner,root);
var logic=Assembly.LoadFrom(dlls["ReLogic"]); var repoType=logic.GetType("ReLogic.Content.AssetRepository")!;
repoType.GetMethod("SetMainThread",flags)!.Invoke(null,null);
var readers=Activator.CreateInstance(logic.GetType("ReLogic.Content.AssetReaderCollection")!)!;
var sources=Array.CreateInstance(logic.GetType("ReLogic.Content.Sources.IContentSource")!,0);
var repo=Activator.CreateInstance(repoType,new[]{readers,sources})!; modType.GetProperty("Assets",flags)!.SetValue(owner,repo);
var logger=Assembly.LoadFrom(dlls["log4net"]).GetType("log4net.LogManager")!.GetMethod("GetLogger",new[]{typeof(string)})!.Invoke(null,new object[]{"DevToolsTest"});
foreach(var instance in new[]{owner,toolOwner}) modType.GetProperty("Logger",flags)!.SetValue(instance,logger);
var client=tools.GetType("LuxcinderDevTools.Adapters.BridgeClient")!;
var call=owner.GetType().GetMethod("Call")!;
string Call(params object[] args)=>(string)call.Invoke(owner,new object[]{args})!;
bool Ok(string json)=>System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("ok").GetBoolean();
const string protocol="Luxcinder.Dev.v1";
Check(Ok(Call(protocol,"hello")),"development bridge negotiates protocol v1");
Check(!Ok(Call("OtherProtocol","hello")),"bridge rejects foreign protocol");
Check(!Ok(Call(protocol,"not-a-command")),"bridge rejects unknown commands");
Check(!Ok(Call(protocol,"tuning.apply",123)),"bridge rejects invalid payload type");
Check(!Ok(Task.Run(()=>Call(protocol,"tuning.apply","{}")).GetAwaiter().GetResult()),"bridge rejects background-thread mutations");
Check(!Ok(Call(protocol,"boss.spawn")),"gameplay command is rejected outside a world");
var type=tools.GetType("LuxcinderDevTools.Reload.HotReloadSystem")!; var system=Activator.CreateInstance(type)!;
tml.GetType("Terraria.ModLoader.ModType")!.GetProperty("Mod",flags)!.SetValue(system,toolOwner);
var tuning=lux.GetType("Luxcinder.Functions.AuthoritySkill.AquariusTuning")!;
float Value(string key)=>(float)tuning.GetProperty(key)!.GetValue(tuning.GetProperty("Current")!.GetValue(null))!;
var gameTime=Activator.CreateInstance(fna.GetType("Microsoft.Xna.Framework.GameTime")!)!;
void Tick()=>type.GetMethod("UpdateUI",flags)!.Invoke(system,new[]{gameTime});
void Until(Func<bool> condition,string label) { var until=DateTime.UtcNow.AddSeconds(6); while(!condition()&&DateTime.UtcNow<until){Tick();Thread.Sleep(20);} Check(condition(),label); }
string path=Path.Combine(root,"LuxcinderDevTools/Profiles/AquariusMirus.json");
Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path,"{\"LaserVolume\":0.25}");
try
{
    var registry=(System.Collections.IDictionary)tml.GetType("Terraria.ModLoader.ModLoader")!.GetField("modsByName",flags)!.GetValue(null)!;
    Check(!(bool)client.GetMethod("Connect",flags)!.Invoke(null,null)!,"tool handles an absent gameplay mod");
    var releaseContext=new AssemblyLoadContext("production-check",true);
    releaseContext.Resolving+=(context,name)=>AssemblyLoadContext.Default.Assemblies.FirstOrDefault(a=>a.GetName().Name==name.Name);
    var release=releaseContext.LoadFromAssemblyPath(Path.GetFullPath(args[2]));
    var releaseOwner=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(release.GetType("Luxcinder.Luxcinder")!);
    registry["Luxcinder"]=releaseOwner;
    Check(!(bool)client.GetMethod("Connect",flags)!.Invoke(null,null)!,"tool handles the actual production Mod.Call fallback without throwing");
    Check(((string)client.GetProperty("Status",flags)!.GetValue(null)!).Contains("本体缺少开发桥接"),"production connection reports the missing bridge explicitly");
    registry["Luxcinder"]=owner;
    int decodeExceptions=0;
    EventHandler<System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs> observe=(_,e)=>{if(e.Exception.Message=="Invalid bridge response.")decodeExceptions++;};
    AppDomain.CurrentDomain.FirstChanceException+=observe;
    foreach(object candidate in new object[]{null,123,"{}","[]","{\"ok\":true,\"message\":\"\"}"})
    {
        object[] decoded={candidate,null};
        Check(!(bool)client.GetMethod("TryDecode",flags)!.Invoke(null,decoded)!,"incompatible bridge response is rejected: "+(candidate?.ToString()??"null"));
    }
    AppDomain.CurrentDomain.FirstChanceException-=observe;
    Check(decodeExceptions==0,"expected missing-bridge responses emit no Invalid bridge response exception");
    Task.Run(()=>type.GetMethod("PostSetupContent")!.Invoke(system,null)).GetAwaiter().GetResult();
    Check(!(bool)client.GetProperty("Connected",flags)!.GetValue(null)!&&!(bool)type.GetProperty("Enabled")!.GetValue(system)!,"worker-thread PostSetupContent defers bridge and resource initialization");
    Tick();
    Check((bool)client.GetProperty("Connected",flags)!.GetValue(null)!&&(bool)type.GetProperty("Enabled")!.GetValue(system)!,"first game-thread UI update connects the bridge and starts watching");
    Until(()=>Value("LaserVolume")==.25f,"automatic startup reads independent profile through worker queue");
    File.WriteAllText(path,"{\"LaserVolume\":0.35}");
    Until(()=>Value("LaserVolume")==.35f,"real file watcher applies profile without rebuilding");
    int Failures()=>(int)type.GetField("_failures",flags)!.GetValue(system)!;
    File.WriteAllText(path,"{\"LaserVolume\":9}"); Until(()=>Failures()>0,"invalid profile reaches validation");
    Check(Value("LaserVolume")==.35f,"invalid profile preserves last good tuning");
    main.GetField("netMode",flags)!.SetValue(null,1);
    File.WriteAllText(path,"{\"LaserVolume\":0.45,\"GrabRadius\":100,\"BossHoverOffsetY\":-300}");
    Until(()=>Value("LaserVolume")==.45f,"multiplayer client accepts cosmetic tuning");
    Check(Value("GrabRadius")==42f&&Value("BossHoverOffsetY")==-170f,"multiplayer client cannot change gameplay parameters");
    Check(!Ok(Call(protocol,"boss.ritual")),"multiplayer gameplay command is rejected");
    main.GetField("netMode",flags)!.SetValue(null,0);
    string source=Path.Combine(root,"Content/test.luxscript"); Directory.CreateDirectory(Path.GetDirectoryName(source)!); File.WriteAllText(source,"test");
    var endpoint=lux.GetType("Luxcinder.DevelopmentBridge.DevEndpoint")!;
    object Source(string name)=>endpoint.GetMethod("LiveSourcePath",flags)!.Invoke(null,new object[]{name});
    Check((string)Source("Content/test.luxscript")==Path.GetFullPath(source),"source override resolves existing local source");
    Check(Source("../outside.json")==null,"source override rejects path traversal");
    var lifetime=Activator.CreateInstance(lux.GetType("Luxcinder.DevelopmentBridge.DevelopmentBridgeLifetime")!)!;
    lifetime.GetType().GetMethod("OnWorldUnload")!.Invoke(lifetime,null);
    Check(Value("LaserVolume")==.6f,"world unload resets gameplay tuning");
    File.WriteAllText(path,"{\"LaserVolume\":0.55}"); type.GetMethod("OnWorldLoad")!.Invoke(system,null);
    Until(()=>Value("LaserVolume")==.55f,"next world reloads independent saved profile");
    type.GetMethod("SaveCurrentTuning")!.Invoke(system,null);
    Check(File.ReadAllText(path).Contains("0.55"),"panel save persists current profile");
    type.GetMethod("Disable")!.Invoke(system,null);
    Check(Value("LaserVolume")==.6f&&!(bool)type.GetProperty("Enabled")!.GetValue(system)!,"disable stops watching and restores tuning defaults");
    Check(Source("Content/test.luxscript")==null,"disable detaches local source overrides");
    type.GetMethod("Enable")!.Invoke(system,null); Until(()=>Value("LaserVolume")==.55f,"watcher can re-enable after disable");
    File.WriteAllText(path,"{\"LaserVolume\":0.15}"); Thread.Sleep(700); Tick(); type.GetMethod("Disable")!.Invoke(system,null); Thread.Sleep(100); Tick();
    Check(Value("LaserVolume")==.6f,"generation guard discards pending work after disable");
    type.GetMethod("Enable")!.Invoke(system,null); Until(()=>Value("LaserVolume")==.15f,"watcher restores saved profile before failure-path check");
    type.GetField("_target",flags)!.SetValue(system,null);
    bool restoreFailed=false;
    try { type.GetMethod("Disable")!.Invoke(system,null); }
    catch (TargetInvocationException ex) when (ex.InnerException is NullReferenceException) { restoreFailed=true; }
    Check(restoreFailed&&Value("LaserVolume")==.6f&&!(bool)type.GetProperty("Enabled")!.GetValue(system)!,"asset restoration failure still detaches tuning and stops watchers");
    Console.WriteLine($"{checks} development tool runtime and isolation checks passed.");
}
finally
{
    type.GetMethod("Unload")!.Invoke(system,null); ((IDisposable)repo).Dispose();
    Directory.Delete(root,true);
}
