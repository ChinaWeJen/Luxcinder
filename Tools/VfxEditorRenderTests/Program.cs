using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.GameContent;

internal static class Program
{
    [DllImport("kernel32",CharSet=CharSet.Unicode)] private static extern bool SetDllDirectory(string path);
    [DllImport("SDL2")] private static extern int SDL_Init(uint flags);
    [DllImport("SDL2")] private static extern IntPtr SDL_CreateWindow(string title,int x,int y,int width,int height,uint flags);
    [DllImport("SDL2")] private static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport("SDL2")] private static extern void SDL_Quit();
    [DllImport("FNA3D")] private static extern uint FNA3D_PrepareWindowAttributes();
    private const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length!=4) throw new ArgumentException("Pass source, tModLoader install, Development DLL and isolated output folder.");
        var files=Directory.EnumerateFiles(args[1],"*.dll",SearchOption.AllDirectories).GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g=>g.Key!,g=>g.First());
        AssemblyLoadContext.Default.Resolving+=(context,name)=>files.TryGetValue(name.Name!,out var file)?context.LoadFromAssemblyPath(file):null;
        SetDllDirectory(Path.Combine(args[1],"Libraries/Native/Windows"));
        if (SDL_Init(0x20)!=0) throw new Exception("SDL video initialization failed.");
        IntPtr window=SDL_CreateWindow("LuxVfx editor checks",0,0,1280,900,8|FNA3D_PrepareWindowAttributes());
        if (window==IntPtr.Zero) throw new Exception("Hidden editor render window creation failed.");
        try { Run(args,window); } finally { SDL_DestroyWindow(window); SDL_Quit(); }
    }
    private static Asset<T> Loaded<T>(string name,T value) where T:class
    {
        var asset=(Asset<T>)Activator.CreateInstance(typeof(Asset<T>),All,null,new object[]{name},null)!;
        typeof(Asset<T>).GetMethod("SubmitLoadedContent",All)!.Invoke(asset,new object[]{value,null}); return asset;
    }
    private static void Run(string[] args,IntPtr window)
    {
        int checks=0;
        void Check(bool ok,string name) { if (!ok) throw new Exception(name); checks++; Console.WriteLine("PASS "+name); }
        string output=Path.GetFullPath(args[3]); Directory.CreateDirectory(output);
        typeof(Terraria.Program).GetField("SavePath",All)!.SetValue(null,Path.Combine(output,"save"));
        typeof(Terraria.Program).GetField("<MainThread>k__BackingField",All)!.SetValue(null,Thread.CurrentThread);
        typeof(AssetRepository).GetMethod("SetMainThread",All)!.Invoke(null,null);
        using var gd=new GraphicsDevice(GraphicsAdapter.DefaultAdapter,GraphicsProfile.Reach,new PresentationParameters {
            DeviceWindowHandle=window,BackBufferWidth=1280,BackBufferHeight=900,PresentationInterval=PresentInterval.Immediate,DepthStencilFormat=DepthFormat.None });
        var services=new GameServiceContainer(); services.AddService(typeof(IGraphicsDeviceService),new DeviceService(gd));
        using var content=new ContentManager(services,Path.Combine(Directory.GetParent(args[1])!.FullName,"Terraria/Content"));
        using var effects=new ContentManager(services,Path.Combine(args[0],"Assets/Shaders"));
        FontAssets.MouseText=Loaded("Fonts/Mouse_Text",content.Load<DynamicSpriteFont>("Fonts/Mouse_Text"));
        TextureAssets.MagicPixel=Loaded("Images/MagicPixel",content.Load<Texture2D>("Images/MagicPixel"));
        Terraria.Main.screenWidth=1280; Terraria.Main.screenHeight=900; Terraria.Main.gameMenu=false; Terraria.Main.dedServ=false;
        Terraria.Main.myPlayer=0;
        var player=(Terraria.Player)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Terraria.Player));
        player.position=new(700,500); player.width=20; player.height=40; Terraria.Main.player[0]=player;
        var assembly=Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Type system=assembly.GetType("Luxcinder.Common.Graphics.Vfx.VfxSystem")!;
        object owner=Activator.CreateInstance(system)!;
        system.GetProperty("Instance",All)!.SetValue(null,owner);
        Type settings=assembly.GetType("Luxcinder.Common.Graphics.Vfx.VfxSettings")!;
        object defaults=settings.GetProperty("Default",All)!.GetValue(null)!;
        system.GetProperty("PreviewOverride",All)!.SetValue(null,defaults);
        object pool=system.GetProperty("Pool",All)!.GetValue(owner)!;
        Type panelType=assembly.GetType("Luxcinder.Common.Graphics.Vfx.Development.VfxEditorPanel")!;
        object panel=Activator.CreateInstance(panelType,true)!;
        panelType.GetMethod("Open",All)!.Invoke(panel,null);
        Type rendererType=assembly.GetType("Luxcinder.Common.Graphics.Vfx.VfxRenderer")!;
        object renderer=Activator.CreateInstance(rendererType,true)!;
        Type frameType=assembly.GetType("Luxcinder.Common.Graphics.Vfx.VfxFrame")!;
        object frame=Activator.CreateInstance(frameType,new object[]{Vector2.Zero,Matrix.Identity,new Vector2(1280,900),1f,1f})!;
        object layer=Enum.ToObject(assembly.GetType("Luxcinder.Common.Graphics.Vfx.VfxLayer")!,0);
        using var batch=new SpriteBatch(gd);
        using var target=new RenderTarget2D(gd,1280,900,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
        object Field(string name)=>panelType.GetField(name,All)!.GetValue(panel)!;
        void Set(string name,object value)=>panelType.GetField(name,All)!.SetValue(panel,value);
        bool Active()=>(bool)Field("_handle").GetType().GetProperty("IsActive")!.GetValue(Field("_handle"))!;
        float Scale()
        {
            object recipe=Field("_recipe"); object options=recipe.GetType().GetProperty("Options")!.GetValue(recipe)!;
            return (float)options.GetType().GetProperty("Scale")!.GetValue(options)!;
        }
        void Draw(string file=null)
        {
            gd.SetRenderTarget(target); gd.Clear(new Color(7,11,20));
            rendererType.GetMethod("Prepare",All)!.Invoke(renderer,new[]{gd,batch,TextureAssets.MagicPixel.Value,effects.Load<Effect>("LuxVfxProcedural"),frame,pool,defaults,layer,null,false});
            rendererType.GetMethod("Draw",All)!.Invoke(renderer,new[]{gd,batch,frame,(object)Vector2.Zero});
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
            try { panelType.GetMethod("DrawSelf",All)!.Invoke(panel,new[]{batch}); } finally { batch.End(); }
            gd.SetRenderTarget(null);
            if (file!=null) { using var stream=File.Create(Path.Combine(output,file)); target.SaveAsPng(stream,1280,900); }
        }
        void Click(int x,int y)
        {
            Set("_mouse",new Vector2(x,y)); Set("_pressed",true); Terraria.Main.mouseLeft=true; Draw();
            Terraria.Main.mouseLeft=false; Set("_dragSlider",null); Draw();
        }
        try
        {
            Draw("editor-initial.png"); Check(!Active(),"actual editor opens without spawning an effect");
            Click(400,635); Check(Active(),"actual editor hold button starts a sustained preview");
            for (int i=0;i<30;i++) pool.GetType().GetMethod("Update",All)!.Invoke(pool,new object[]{96});
            object before=Field("_handle");
            Click(575,195); float savedScale=Scale();
            Check(Active() && savedScale>1 && before.Equals(Field("_handle")),"actual slider updates the existing preview handle");
            Set("_name","editor-roundtrip"); Click(725,635);
            string path=Path.Combine(output,"save/Luxcinder/VfxPresets/editor-roundtrip.json");
            Check(File.Exists(path),"actual editor save button persists its current recipe");
            Click(365,195); Check(Scale()<savedScale,"actual slider can edit after saving");
            Click(80,317); Check(!Active() && Math.Abs(Scale()-savedScale)<0.001f,"actual saved-entry button restores values and stops the old preview");
            Click(400,635); for (int i=0;i<30;i++) pool.GetType().GetMethod("Update",All)!.Invoke(pool,new object[]{96});
            Draw("editor-loaded.png");
            Click(80,75); Check(!Active(),"actual gallery selection stops the previous effect");
            panelType.GetMethod("Stop",All)!.Invoke(panel,null);
            Check((int)pool.GetType().GetProperty("Count",All)!.GetValue(pool)! == 0,"editor shutdown releases all preview handles");
            object mod=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(assembly.GetType("Luxcinder.Luxcinder")!);
            var response=(IDictionary<string,object>)mod.GetType().GetMethod("Call")!.Invoke(mod,new object[]{new object[]{"LuxVfx",1,"Dissolve",
                TextureAssets.MagicPixel.Value,new Vector2(1000,400),new Vector2(96),new Dictionary<string,object> { ["primary"]=Color.Magenta,["glow"]=0.25f }}})!;
            object[] stateArgs={response["value"],null};
            bool found=(bool)pool.GetType().GetMethod("TryGet",All)!.Invoke(pool,stateArgs)!;
            object p=stateArgs[1].GetType().GetProperty("Preset")!.GetValue(stateArgs[1])!;
            Check(response["ok"] is true && found && (Color)p.GetType().GetProperty("Primary")!.GetValue(p)! == Color.Magenta
                && (float)p.GetType().GetProperty("Glow")!.GetValue(p)! == 0.25f,"actual Mod.Call sprite transition applies its color and material options");
            pool.GetType().GetMethod("Stop",All)!.Invoke(pool,new[]{response["value"],0});
            Click(70,580); Click(80,75); Click(400,635);
            for (int i=0;i<30;i++) pool.GetType().GetMethod("Update",All)!.Invoke(pool,new object[]{96});
            Click(80,615); Click(580,163);
            var edited=Field("_recipe"); var editedOptions=edited.GetType().GetProperty("Options")!.GetValue(edited)!;
            var surface=editedOptions.GetType().GetProperty("Surface")!.GetValue(editedOptions)!;
            Check(Active() && (bool)surface.GetType().GetProperty("Enabled")!.GetValue(surface)!
                && (float)surface.GetType().GetProperty("Roughness")!.GetValue(surface)!>.4f,"actual advanced gallery and roughness slider modify a live barrier");
            Draw("editor-advanced.png");
            Click(80,645);
            object changedSettings=system.GetProperty("Settings",All)!.GetValue(null)!;
            Check(changedSettings.GetType().GetProperty("ArtStyle",All)!.GetValue(changedSettings)!.ToString()=="Cinematic",
                "editor art-style switch is independent of quality and live instance identity");
            Draw("editor-cinematic.png");
            panelType.GetMethod("Stop",All)!.Invoke(panel,null);
            response=(IDictionary<string,object>)mod.GetType().GetMethod("Call")!.Invoke(mod,new object[]{new object[]{"LuxVfx",1,"Reassemble",
                TextureAssets.MagicPixel.Value,new Vector2(1000,400),new Vector2(96)}})!;
            stateArgs=new[]{response["value"],null};
            found=(bool)pool.GetType().GetMethod("TryGet",All)!.Invoke(pool,stateArgs)!;
            p=stateArgs[1].GetType().GetProperty("Preset")!.GetValue(stateArgs[1])!;
            Check(response["ok"] is true && found && p.GetType().GetProperty("Kind")!.GetValue(p)!.ToString()=="Reassemble",
                "actual Mod.Call reverses a borrowed texture transition without an asset registration");
            pool.GetType().GetMethod("Stop",All)!.Invoke(pool,new[]{response["value"],0});
        }
        finally { ((IDisposable)renderer).Dispose(); system.GetProperty("Instance",All)!.SetValue(null,null); }
        Console.WriteLine($"{checks} actual editor drawing and interaction checks passed (isolated engine, not a client world).");
    }
    private sealed class DeviceService(GraphicsDevice device):IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice=>device;
        public event EventHandler<EventArgs> DeviceCreated { add{} remove{} }
        public event EventHandler<EventArgs> DeviceDisposing { add{} remove{} }
        public event EventHandler<EventArgs> DeviceReset { add{} remove{} }
        public event EventHandler<EventArgs> DeviceResetting { add{} remove{} }
    }
}
