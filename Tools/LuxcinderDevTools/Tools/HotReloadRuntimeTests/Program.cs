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
    Check(entry.GetMethods().Any(h => md.GetString(md.GetMethodDefinition(h).Name) == "Call")
        && !entry.GetMethods().Any(h => md.GetString(md.GetMethodDefinition(h).Name) == "CallDevelopment"),
        "production retains the public VFX Mod.Call route and excludes its development handler");
}
InspectIsolation(Path.GetFullPath(args[2]), true); InspectIsolation(toolDll, false);
var dlls = Directory.GetFiles(install, "*.dll", SearchOption.AllDirectories).Concat(new[]{targetDll, toolDll})
    .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
AssemblyLoadContext.Default.Resolving += (ctx, name) => dlls.TryGetValue(name.Name!, out var p) ? ctx.LoadFromAssemblyPath(p) : null;
var fna = Assembly.LoadFrom(dlls["FNA"]);
NativeLibrary.SetDllImportResolver(fna, (n,a,p) => { string path=install+"/Libraries/Native/Windows/"+n+(n.EndsWith(".dll")?"":".dll"); return File.Exists(path)?NativeLibrary.Load(path):IntPtr.Zero; });
var tml=Assembly.LoadFrom(install+"/tModLoader.dll"); var lux=Assembly.LoadFrom(targetDll); var tools=Assembly.LoadFrom(toolDll);
const BindingFlags flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
string root=Path.Combine(args.Length>6?Path.GetFullPath(args[6]):Path.Combine(AppContext.BaseDirectory,"runtime-checks"),Guid.NewGuid().ToString("N"));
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
var vfxReply=(IDictionary<string,object>)call.Invoke(owner,new object[]{new object[]{"LuxVfx",1,"Capabilities"}})!;
Check(vfxReply["ok"] is true,"development Mod.Call negotiates VFX without intercepting the development bridge");
var productionContext=new AssemblyLoadContext("ProductionVfx",isCollectible:true);
productionContext.Resolving+=(context,name)=>AssemblyLoadContext.Default.Assemblies.FirstOrDefault(a=>a.GetName().Name==name.Name)
    ?? (dlls.TryGetValue(name.Name!,out var dependency)?AssemblyLoadContext.Default.LoadFromAssemblyPath(dependency):null);
try
{
    var productionAssembly=productionContext.LoadFromAssemblyPath(Path.GetFullPath(args[2]));
    var productionOwner=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(productionAssembly.GetType("Luxcinder.Luxcinder")!);
    var productionCall=productionOwner.GetType().GetMethod("Call")!;
    var reply=(IDictionary<string,object>)productionCall.Invoke(productionOwner,new object[]{new object[]{"LuxVfx",1,"Capabilities"}})!;
    Check(reply["ok"] is true,"actual obfuscated production Mod.Call negotiates the public VFX protocol");
    reply=(IDictionary<string,object>)productionCall.Invoke(productionOwner,new object[]{new object[]{"LuxVfx",1,"Emit","charge",Activator.CreateInstance(fna.GetType("Microsoft.Xna.Framework.Vector2")!)!}})!;
    Check(reply["ok"] is false && reply["error"] is string,"actual production playback rejects a menu call without graphics resources");
    if (args.Length>5)
    {
        string json=File.ReadAllText(args[5]);
        var codec=productionAssembly.GetType("Luxcinder.Common.Graphics.Vfx.VfxRecipeCodec")!;
        object[] input={json,null,null};
        Check((bool)codec.GetMethod("TryDecode")!.Invoke(null,input)!,"actual production codec reads a complete animated recipe after obfuscation");
        string saved=(string)codec.GetMethod("Encode")!.Invoke(null,new[]{input[1]})!;
        Check(System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(json),System.Text.Json.Nodes.JsonNode.Parse(saved)),
            "production recipe serialization preserves stable names, curves and values");
    }
}
finally { productionContext.Unload(); }
Check(!Ok(Call("OtherProtocol","hello")),"bridge rejects foreign protocol");
Check(!Ok(Call(protocol,"not-a-command")),"bridge rejects unknown commands");
Check(!Ok(Call(protocol,"tuning.apply",123)),"bridge rejects invalid payload type");
Check(!Ok(Task.Run(()=>Call(protocol,"tuning.apply","{}")).GetAwaiter().GetResult()),"bridge rejects background-thread mutations");
Check(!Ok(Call(protocol,"boss.spawn")),"gameplay command is rejected outside a world");
Check(!Ok(Call(protocol,"toolbox.portal-reset")),"toolbox refuses portal reset outside a world");
Check(!Ok(Call(protocol,"toolbox.building")),"toolbox refuses item grants outside a world");
Check(!Ok(Task.Run(()=>Call(protocol,"toolbox.missions")).GetAwaiter().GetResult()),"toolbox refuses background-thread UI changes");
Check(tools.GetType("LuxcinderDevTools.Items.DevelopmentToolbox") != null,"independent tool assembly contains the unified toolbox item");
Check(!Ok(Call(protocol,"workbench.place","{\"id\":\"invalid\"}")),"workbench refuses building placement outside a world");
Check(!Ok(Call(protocol,"workbench.reset-all")),"workbench refuses story reset outside a world");
Check(!Ok(Call(protocol,"workbench.boss-replay","{\"id\":\"lock\"}")),"boss replay refuses execution outside a world");
Check(!Ok(Call(protocol,"workbench.preview","{\"id\":\"particles\"}")),"particle preview refuses execution outside a world");
Check(!Ok(Call(protocol,"workbench.test-replay","{}")),"building test replay refuses execution outside a world");
Check(Ok(Call(protocol,"tuning.fields")),"bridge exposes tuning metadata without a gameplay assembly reference from tools");

// Tile is a world handle, not a detached value. Snapshot tests use actual tML tile data buffers.
var tilemapType=tml.GetType("Terraria.Tilemap")!;
object tilemap=Activator.CreateInstance(tilemapType,flags,null,new object[]{(ushort)64,(ushort)64},null)!;
main.GetField("tile",flags)!.SetValue(null,tilemap);
var tileTypeData=tml.GetType("Terraria.TileTypeData")!;
var tileData=(Array)tilemapType.GetMethod("GetData")!.MakeGenericMethod(tileTypeData).Invoke(tilemap,null)!;
void SetTileType(int x,int y,ushort value)
{
    object data=Activator.CreateInstance(tileTypeData)!;
    tileTypeData.GetField("Type")!.SetValue(data,value); tileData.SetValue(data,y+x*64);
}
ushort TileTypeAt(int x,int y)=>(ushort)tileTypeData.GetField("Type")!.GetValue(tileData.GetValue(y+x*64))!;
SetTileType(10,10,42); SetTileType(11,10,53); SetTileType(0,0,77);
var area=lux.GetType("Luxcinder.DevelopmentBridge.BuildingTestArea")!;
area.GetMethod("Capture",flags)!.Invoke(null,new object[]{10,10,3,3});
Check(TileTypeAt(0,0)==77,"test area capture never aliases or overwrites world tile zero");
SetTileType(10,10,8); SetTileType(11,10,9); SetTileType(30,30,99);
area.GetMethod("Restore",flags)!.Invoke(null,null);
Check(TileTypeAt(10,10)==42&&TileTypeAt(11,10)==53,"test area restores distinct original tile values");
Check(TileTypeAt(30,30)==99&&TileTypeAt(0,0)==77,"test area restoration leaves outside cells untouched");
Check(!(bool)area.GetProperty("Active",flags)!.GetValue(null)!,"test area restore releases its snapshot");
var previewType=lux.GetType("Luxcinder.DevelopmentBridge.DevelopmentPreviewSystem")!;
var zeroPosition=Activator.CreateInstance(fna.GetType("Microsoft.Xna.Framework.Vector2")!)!;
previewType.GetMethod("Start",flags)!.Invoke(null,new[]{(object)"particles",zeroPosition});
bool invalidPreview=false;
try { previewType.GetMethod("Start",flags)!.Invoke(null,new[]{(object)"unknown",zeroPosition}); }
catch (TargetInvocationException ex) when (ex.InnerException is ArgumentException) { invalidPreview=true; }
Check(invalidPreview && (string)previewType.GetProperty("Kind",flags)!.GetValue(null)! == "particles","invalid preview selection preserves the current preview");
previewType.GetMethod("Stop",flags)!.Invoke(null,null);
Check((string)previewType.GetProperty("Kind",flags)!.GetValue(null)! == "","preview stop clears the loop selection");
Check(!Ok(Task.Run(()=>Call(protocol,"workbench.catalog")).GetAwaiter().GetResult()),"workbench refuses background-thread catalog access");

// Exercise the same input gate used by the runtime detour, without a graphics device.
var panelType=tools.GetType("LuxcinderDevTools.UI.DevPanelSystem")!;
var panel=Activator.CreateInstance(panelType)!;
var windowType=tools.GetType("LuxcinderDevTools.UI.DevPanel")!;
var window=Activator.CreateInstance(windowType)!;
windowType.GetField("_tick",flags)!.SetValue(window,2);
var layout=windowType.GetField("_layout",flags)!.GetValue(window)!;
float Position(string key)=>(float)layout.GetType().GetProperty(key)!.GetValue(layout)!;
main.GetField("screenWidth",flags)!.SetValue(null,1400);
main.GetField("screenHeight",flags)!.SetValue(null,1000);
void WindowInput(int x,int y,bool down)
{
    main.GetField("mouseX",flags)!.SetValue(null,x); main.GetField("mouseY",flags)!.SetValue(null,y);
    main.GetField("mouseLeft",flags)!.SetValue(null,down);
    windowType.GetMethod("Update")!.Invoke(window,new[]{Activator.CreateInstance(fna.GetType("Microsoft.Xna.Framework.GameTime")!)});
}
WindowInput(100,90,true); WindowInput(200,190,true);
Check(Position("X")==180&&Position("Y")==170,"title drag uses the same UI coordinates as rendered window");
WindowInput(200,190,false);
WindowInput(890,780,true); WindowInput(990,880,true);
Check(Position("Width")==820&&Position("Height")==720,"resize tracks UI pointer without duplicate scale conversion");
WindowInput(990,880,false);
var uiType=tml.GetType("Terraria.UI.UserInterface")!;
var timeType=fna.GetType("Microsoft.Xna.Framework.GameTime")!;
var originalType=typeof(Action<,>).MakeGenericType(uiType,timeType);
int updates=0;
Action countUpdate=()=>updates++;
var original=System.Linq.Expressions.Expression.Lambda(originalType,
    System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(countUpdate)),
    System.Linq.Expressions.Expression.Parameter(uiType),System.Linq.Expressions.Expression.Parameter(timeType)).Compile();
var gate=panelType.GetMethod("GuardInterface",flags)!;
object ownedUi=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(uiType);
panelType.GetField("_interface",flags)!.SetValue(panel,ownedUi);
panelType.GetProperty("Visible",flags)!.SetValue(panel,true);
main.GetField("gameMenu",flags)!.SetValue(null,false);
gate.Invoke(panel,new object[]{original,null,null});
Check(updates==0,"visible workbench blocks lower UserInterface updates");
gate.Invoke(panel,new object[]{original,ownedUi,null});
Check(updates==1,"visible workbench still updates its own interface");
panelType.GetProperty("Visible",flags)!.SetValue(panel,false);
panelType.GetField("_releaseGuard",flags)!.SetValue(panel,true);
gate.Invoke(panel,new object[]{original,null,null});
Check(updates==1,"close-click release guard prevents input leaking to lower interfaces");
panelType.GetField("_releaseGuard",flags)!.SetValue(panel,false);
gate.Invoke(panel,new object[]{original,null,null});
Check(updates==2,"closed workbench restores normal interface updates");
main.GetField("dedServ",flags)!.SetValue(null,true);
try
{
    panelType.GetMethod("Load")!.Invoke(panel,null);
    panelType.GetProperty("Visible",flags)!.SetValue(panel,true);
    object blockedUi=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(uiType);
    // An uninitialized interface would fail inside the original Update. The installed hook must skip it.
    uiType.GetMethod("Update")!.Invoke(blockedUi,new object[]{null});
    Check(true,"actual runtime detour installs and blocks lower interface updates");
}
finally
{
    (panelType.GetField("_inputHook",flags)!.GetValue(panel) as IDisposable)?.Dispose();
    (panelType.GetField("_layerHook",flags)!.GetValue(panel) as IDisposable)?.Dispose();
    panelType.GetProperty("Visible",flags)!.SetValue(panel,false);
    main.GetField("dedServ",flags)!.SetValue(null,false);
}
main.GetField("gameMenu",flags)!.SetValue(null,true);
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
    Check(!Ok(Call(protocol,"toolbox.portal-reset")),"toolbox cannot reset multiplayer world flags");
    main.GetField("netMode",flags)!.SetValue(null,0);
    string source=Path.Combine(root,"Content/test.luxscript"); Directory.CreateDirectory(Path.GetDirectoryName(source)!); File.WriteAllText(source,"test");
    var endpoint=lux.GetType("Luxcinder.DevelopmentBridge.DevEndpoint")!;
    object Source(string name)=>endpoint.GetMethod("LiveSourcePath",flags)!.Invoke(null,new object[]{name});
    Check((string)Source("Content/test.luxscript")==Path.GetFullPath(source),"source override resolves existing local source");
    Check(Source("../outside.json")==null,"source override rejects path traversal");
    string dialoguePath="Content/test.luxscript2";
    string dialogueFile=Path.Combine(root,dialoguePath);
    string validDialogue="begin start\n=== start ===\nsay\n  zh: Reload test\n";
    File.WriteAllText(dialogueFile,validDialogue);
    Check(Ok(Call(protocol,"dialogue.reload",dialoguePath)),"dialogue reload accepts local luxscript2 source");
    var loader=lux.GetType("Luxcinder.Content.MainDialogueSystem.Scripting.DialogueScriptLoader")!;
    var cache=(System.Collections.IDictionary)loader.GetField("_cache",flags)!.GetValue(null)!;
    object goodScript=cache["Content/test"]!;
    Check(goodScript!=null,"dialogue cache normalizes extension and extensionless paths");
    File.WriteAllText(dialogueFile,"begin missing\n=== start ===\nsay\n  zh: Invalid link\n");
    Check(!Ok(Call(protocol,"dialogue.reload",dialoguePath)),"dialogue reload rejects unresolved begin target");
    Check(ReferenceEquals(goodScript,cache["Content/test"]),"rejected dialogue preserves last good cached script");
    File.WriteAllText(dialogueFile,validDialogue.Replace("Reload test","Watcher updated"));
    Until(()=>!ReferenceEquals(goodScript,cache["Content/test"]),"real watcher applies luxscript2 edits without rebuilding");
    File.WriteAllText(dialogueFile,validDialogue+"\n=== next ===\nsay\n  zh: Second paragraph\n");
    Check(Ok(Call(protocol,"dialogue.reload",dialoguePath)),"dialogue reload accepts an added paragraph");
    var api=lux.GetType("Luxcinder.Content.MainDialogueSystem.Runtime.DialogueAPI")!;
    string observedParagraph="";
    var changedEvent=api.GetEvent("OnParagraphChanged")!;
    var paragraphType=lux.GetType("Luxcinder.Content.MainDialogueSystem.Core.DialogueParagraph")!;
    var paragraphParameter=System.Linq.Expressions.Expression.Parameter(paragraphType);
    Action<string> observeParagraph=name=>observedParagraph=name;
    var handler=System.Linq.Expressions.Expression.Lambda(changedEvent.EventHandlerType!,
        System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(observeParagraph),
            System.Linq.Expressions.Expression.Property(paragraphParameter,"Name")),paragraphParameter).Compile();
    changedEvent.AddEventHandler(null,handler);
    try
    {
        Check((bool)api.GetMethod("StartAt",flags)!.Invoke(null,new object[]{cache["Content/test"]!,null,"next",1,"zh"})!,"explicit replay starts without restoring an old checkpoint");
        Check(observedParagraph=="next","replay notifications see the intended paragraph on the first frame");
        api.GetMethod("JumpTo",flags)!.Invoke(null,new object[]{"start",0});
        Check(observedParagraph=="start","paragraph jump notifies progress and UI consumers");
    }
    finally { changedEvent.RemoveEventHandler(null,handler); api.GetProperty("State")!.SetValue(null,null); }
    File.WriteAllText(Path.Combine(root,"Content/test.json"),"{}");
    bool HasOutcome(string file,string outcome)=>((System.Collections.IEnumerable)type.GetProperty("Events")!.GetValue(system)!).Cast<object>()
        .Any(e => (string)e.GetType().GetProperty("File")!.GetValue(e)! == file && (string)e.GetType().GetProperty("Outcome")!.GetValue(e)! == outcome);
    Until(()=>HasOutcome("Content/test.json","已检测，待读取"),"JSON detection never claims an existing entity was updated");
    File.WriteAllText(Path.Combine(root,"Content/test.cs"),"// rebuild required");
    Until(()=>HasOutcome("Content/test.cs","需要构建加载"),"code changes report the exact path and rebuild requirement");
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
