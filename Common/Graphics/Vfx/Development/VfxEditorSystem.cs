#if !LUXCINDER_PRODUCTION
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Common.Graphics.Vfx.Development;

public sealed class VfxEditorSystem : ModSystem
{
    internal static VfxEditorSystem Instance { get; private set; }
    private UserInterface _interface;
    private VfxEditorPanel _panel;
    private bool _visible;
    private GameTime _time;
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;
    public override void Load() { Instance=this; }
    internal void Toggle()
    {
        if (Main.gameMenu) return;
        if (_visible) { Close(); return; }
        _interface??=new UserInterface(); _panel??=new VfxEditorPanel();
        _panel.Activate(); _panel.Open(); _interface.SetState(_panel); _visible=true;
    }
    internal void Close() { _panel?.Stop(); _visible=false; _interface?.SetState(null); }
    public override void UpdateUI(GameTime time)
    {
        _time=time;
        if (Main.gameMenu) { if (_visible) Close(); return; }
        if (_visible) _interface.Update(time);
    }
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!_visible) return;
        int index=layers.FindIndex(layer=>layer.Name=="Vanilla: Mouse Text");
        layers.Insert(index<0?layers.Count:index,new LegacyGameInterfaceLayer("Luxcinder: VFX Editor",()=>{
            _interface.Draw(Main.spriteBatch,_time??new GameTime()); return true;
        },InterfaceScaleType.UI));
    }
    public override void OnWorldUnload() => Close();
    public override void Unload() { Close(); Instance=null; _panel=null; _interface=null; }
}

internal sealed class VfxEditorPanel : UIState
{
    private readonly VfxRecipeStore _store=new(Path.Combine(Main.SavePath,"Luxcinder","VfxPresets"));
    private VfxRecipe _recipe;
    private VfxHandle _handle;
    private string[] _saved=Array.Empty<string>();
    private string _name="my-effect",_message="选择效果后播放，拖动参数可修改正在播放的实例。";
    private bool _typing,_pressed,_wasLeft;
    private int _page,_curve,_galleryPage,_surfaceIndex;
    private bool _materialPage;
    private string _dragSlider;
    private float _hue=0.56f;
    private Vector2 _mouse;
    private Rectangle _window;
    private SpriteBatch _batch;
    internal void Open()
    {
        if (_recipe==null) VfxCatalog.TryGet("rift",out _recipe);
        SyncLabels();
        _wasLeft=Main.mouseLeft; _typing=false; _dragSlider=null;
        Refresh();
    }
    private void Refresh()
    { try { _saved=_store.List(); _page=Math.Clamp(_page,0,Math.Max(0,(_saved.Length-1)/6)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _message=ex.Message; } }
    private void SyncLabels()
    {
        _hue=Main.rgbToHsl(_recipe.Preset.Primary).X;
        VfxAnimation a=_recipe.Options.Animation;
        _curve=a.Scale==null && a.Intensity==null && a.Rotation==null && a.Glow==null && a.Distortion==null && a.ScreenDistortion==null ? 0 : -1;
    }
    internal void Stop() { _handle.Stop(0); _handle=default; _typing=false; _dragSlider=null; }
    public override void Update(GameTime time)
    {
        _mouse=Main.MouseScreen/Main.UIScale;
        _pressed=Main.mouseLeft&&!_wasLeft;
        _wasLeft=Main.mouseLeft;
        if (!Main.mouseLeft) _dragSlider=null;
        if (_window.Contains(_mouse.ToPoint())) Main.LocalPlayer.mouseInterface=true;
        if (_typing)
        {
            PlayerInput.WritingText=true; Main.instance.HandleIME(); _name=Main.GetInputText(_name);
            if (_name.Length>48) _name=_name[..48];
            if (Main.keyState.IsKeyDown(Keys.Enter) || Main.keyState.IsKeyDown(Keys.Escape)) _typing=false;
        }
        base.Update(time);
    }
    protected override void DrawSelf(SpriteBatch batch)
    {
        if (_recipe==null) return;
        _batch=batch;
        int width=(int)Math.Min(800,Main.screenWidth/Main.UIScale-24);
        int height=(int)Math.Min(700,Main.screenHeight/Main.UIScale-24);
        if (width<640 || height<600)
        {
            _window=new Rectangle(12,12,Math.Max(180,width),110); Fill(_window,new Color(17,25,38,248));
            Text("请降低界面缩放或扩大窗口以使用特效编辑器。",24,26,0.7f);
            Button(new(24,65,100,30),"关闭",()=>VfxEditorSystem.Instance.Close()); return;
        }
        // Two columns keep every action available down to a 600-pixel-high UI area.
        _window=new(12,12,width,height); Fill(_window,new Color(17,25,38,248));
        Fill(new(_window.X,_window.Y,width,40),new Color(35,60,85));
        Text("Luxcinder · 特效图鉴与编辑器",26,22,0.92f);
        Button(new(_window.Right-72,18,60,28),"关闭",()=>VfxEditorSystem.Instance.Close());
        int x=26,y=65,left=180,right=x+left+14,rightWidth=width-left-42;
        string[] labels={"深渊冲击","能量蓄力","空间裂隙","曲线光束","分叉光束","精灵溶解","精灵重组","棱光屏障","秘法法阵","熔融等离子","虚空裂隙","日冕冲击"};
        string[] names=VfxCatalog.Names;
        for (int slot=0;slot<7;slot++) { int i=_galleryPage*7+slot; if (i<names.Length) { string key=names[i]; Button(new(x,y,left,27),labels[i],()=>{ Stop(); VfxCatalog.TryGet(key,out _recipe); SyncLabels(); _message="已选择 "+key; }); } y+=30; }
        Text("已保存预设",x,y+4,0.76f); y+=30;
        int pageSize=Math.Clamp((_window.Bottom-190-y)/29,1,6);
        _page=Math.Clamp(_page,0,Math.Max(0,(_saved.Length-1)/pageSize));
        for (int i=_page*pageSize;i<Math.Min(_saved.Length,_page*pageSize+pageSize);i++)
        { string name=_saved[i]; Button(new(x,y,left,26),name,()=>{ if (_store.TryLoad(name,out var recipe,out var error)) { Stop(); _recipe=recipe; _name=name; SyncLabels(); _message="预设已载入。"; } else _message=error; }); y+=29; }
        Button(new(x,Math.Min(y+4,_window.Bottom-104),84,25),"上一页",()=>{ _page=Math.Max(0,_page-1); });
        Button(new(x+90,Math.Min(y+4,_window.Bottom-104),90,25),"下一页",()=>{ _page=Math.Min(Math.Max(0,(_saved.Length-1)/pageSize),_page+1); });
        Button(new(x,_window.Bottom-140,left,27),"图鉴分页 "+(_galleryPage+1)+" / 2",()=>{ _galleryPage=1-_galleryPage; });
        Button(new(x,_window.Bottom-108,left,27),_materialPage?"切换基础参数":"切换高级材质",()=>{ _materialPage=!_materialPage; _dragSlider=null; });
        Button(new(x,_window.Bottom-76,left,27),"风格："+(VfxSystem.Settings.ArtStyle switch { VfxArtStyle.Pixel=>"像素融合",VfxArtStyle.Cinematic=>"二维演出",_=>"旧版材质" }),()=>{
            VfxSystem.PreviewOverride=VfxSystem.Settings with { ArtStyle=(VfxArtStyle)(((int)VfxSystem.Settings.ArtStyle+1)%3) };
        });
        y=65;
        Button(new(right,y,rightWidth,28),(_typing?"名称 ▌ ":"名称 ")+_name,()=>{ _typing=!_typing; }); y+=36;
        Text("名称可用字母、数字、下划线和短横线",right,y,0.62f); y+=24;
        float row=Math.Min(32,(_window.Height-248)/13f);
        if (!_materialPage)
        {
        Slider("radius","半径",right,ref y,row,rightWidth,_recipe.Preset.Radius,32,800,v=>Edit(_recipe with { Preset=_recipe.Preset with { Radius=v } }));
        Slider("duration","时长 / ticks",right,ref y,row,rightWidth,_recipe.Preset.DurationTicks,15,300,v=>{
            if (_handle.IsActive) { _message="时长将在下次播放时生效。"; }
            _recipe=_recipe with { Preset=_recipe.Preset with { DurationTicks=(int)v } };
        });
        Slider("scale","缩放",right,ref y,row,rightWidth,_recipe.Options.Scale,0.1f,3,v=>Edit(_recipe with { Options=_recipe.Options with { Scale=v } }));
        Slider("intensity","亮度",right,ref y,row,rightWidth,_recipe.Options.Intensity,0,3,v=>Edit(_recipe with { Options=_recipe.Options with { Intensity=v } }));
        Slider("glow","辉光",right,ref y,row,rightWidth,_recipe.Preset.Glow,0,3,v=>Edit(_recipe with { Preset=_recipe.Preset with { Glow=v } }));
        Slider("distortion","局部形变",right,ref y,row,rightWidth,_recipe.Preset.Distortion,0,2,v=>Edit(_recipe with { Preset=_recipe.Preset with { Distortion=v } }));
        Slider("rotation","旋转",right,ref y,row,rightWidth,_recipe.Options.Rotation,-MathHelper.Pi,MathHelper.Pi,v=>Edit(_recipe with { Options=_recipe.Options with { Rotation=v } }));
        Slider("refraction","屏幕折射",right,ref y,row,rightWidth,_recipe.Options.ScreenDistortion,0,2,v=>Edit(_recipe with { Options=_recipe.Options with { ScreenDistortion=v } }));
        Slider("hue","主色相",right,ref y,row,rightWidth,_hue,0,1,v=>{ _hue=v; Edit(_recipe with { Preset=_recipe.Preset with {
            Primary=Main.hslToRgb(v,0.85f,0.65f),Secondary=Main.hslToRgb((v+0.18f)%1,0.8f,0.6f) } }); });
        bool beam=_recipe.Preset.Kind is VfxKind.CurveBeam or VfxKind.ForkBeam;
        if (beam)
        {
            Slider("width","光束宽度",right,ref y,row,rightWidth,_recipe.Options.Beam.Width,1,40,v=>Edit(_recipe with { Options=_recipe.Options with { Beam=_recipe.Options.Beam with { Width=v } } }));
            Slider("spread","分支范围",right,ref y,row,rightWidth,_recipe.Options.Beam.Spread,0,150,v=>Edit(_recipe with { Options=_recipe.Options with { Beam=_recipe.Options.Beam with { Spread=v } } }));
        }
        else y+=(int)(row*2);
        }
        else
        {
            VfxSurface s=_recipe.Options.Surface.Enabled?_recipe.Options.Surface:new VfxSurface();
            void Material(VfxSurface surface) => Edit(_recipe with { Options=_recipe.Options with { Surface=surface with { Enabled=true } } });
            Button(new(right,y,rightWidth,26),"材质："+(_recipe.Options.Surface.Enabled?"已启用（点击恢复旧版）":"旧版（点击启用）"),()=>Edit(_recipe with {
                Options=_recipe.Options with { Surface=_recipe.Options.Surface.Enabled?default:new VfxSurface { Enabled=true } } })); y+=(int)row;
            Slider("roughness","旧版粗糙度",right,ref y,row,rightWidth,s.Roughness,.05f,1,v=>Material(s with { Roughness=v }));
            Slider("rim","旧版菲涅耳",right,ref y,row,rightWidth,s.RimPower,1,8,v=>Material(s with { RimPower=v }));
            Slider("detail","细节强度",right,ref y,row,rightWidth,s.DetailStrength,0,1,v=>Material(s with { DetailStrength=v }));
            Slider("detailScale","细节密度",right,ref y,row,rightWidth,s.DetailScale,2,24,v=>Material(s with { DetailScale=v }));
            Slider("flowX","细节流动 X",right,ref y,row,rightWidth,s.Flow.X,-3,3,v=>Material(s with { Flow=new(v,s.Flow.Y) }));
            Slider("flowY","细节流动 Y",right,ref y,row,rightWidth,s.Flow.Y,-3,3,v=>Material(s with { Flow=new(s.Flow.X,v) }));
            Slider("exposure","曝光",right,ref y,row,rightWidth,s.Exposure,.1f,2,v=>Material(s with { Exposure=v }));
            Slider("saturation","饱和度",right,ref y,row,rightWidth,s.Saturation,0,1.5f,v=>Material(s with { Saturation=v }));
            Slider("softness","边缘柔度",right,ref y,row,rightWidth,s.EdgeSoftness,.5f,2,v=>Material(s with { EdgeSoftness=v }));
            string[] styles={"棱光玻璃","秘法金","虚空能量","熔融等离子"};
            Button(new(right,y,rightWidth,26),"应用材质方案："+styles[_surfaceIndex],()=>{
                Material(_surfaceIndex switch { 0=>VfxSurfaces.PrismaticGlass,1=>VfxSurfaces.ArcaneGold,2=>VfxSurfaces.VoidEnergy,_=>VfxSurfaces.MoltenPlasma });
                _surfaceIndex=(_surfaceIndex+1)%4;
            }); y+=(int)row;
        }
        Button(new(right,y,rightWidth,27),"曲线："+(_curve switch { 0=>"无",1=>"呼吸循环",2=>"淡出",3=>"生长",_=>"自定义 JSON" }),()=>{
            _curve=(_curve+1)%4;
            var animation=_curve switch { 1=>new VfxAnimation { Intensity=VfxCurve.Pulse(),LoopTicks=90 },
                2=>new VfxAnimation { Intensity=VfxCurve.Linear(1,0) },3=>new VfxAnimation { Scale=VfxCurve.Linear(0.1f,1) },_=>default };
            Edit(_recipe with { Options=_recipe.Options with { Animation=animation } });
        }); y+=31;
        Button(new(right,y,rightWidth/2-3,27),"层："+(_recipe.Options.Layer==VfxLayer.AfterTiles?"瓦片之后":"世界前景"),()=>Edit(_recipe with { Options=_recipe.Options with {
            Layer=_recipe.Options.Layer==VfxLayer.AfterTiles?VfxLayer.OverWorld:VfxLayer.AfterTiles } }));
        Button(new(right+rightWidth/2+3,y,rightWidth/2-3,27),"遮罩："+(_recipe.Options.Mask.Shape switch {
            VfxMaskShape.Ellipse=>"椭圆",VfxMaskShape.Rectangle=>"矩形",_=>"无" }),()=>{
            var shape=(VfxMaskShape)(((int)_recipe.Options.Mask.Shape+1)%3);
            Edit(_recipe with { Options=_recipe.Options with { Mask=new(shape,new Vector2(0.7f),0.08f) } });
        });
        int bottom=_window.Bottom-91,buttonWidth=(rightWidth-18)/4;
        Button(new(right,bottom,buttonWidth,30),"播放",()=>Play(false));
        Button(new(right+buttonWidth+6,bottom,buttonWidth,30),"保持",()=>Play(true));
        Button(new(right+(buttonWidth+6)*2,bottom,buttonWidth,30),"停止",Stop);
        Button(new(right+(buttonWidth+6)*3,bottom,buttonWidth,30),"保存",()=>{
            if (_store.TrySave(_name,_recipe with { Name=_name },out var error)) { _message="预设已保存至 Luxcinder/VfxPresets。"; Refresh(); }
            else _message=error;
        });
        string state=_handle.IsActive?"播放中":"已停止";
        string status=state+" · "+_message;
        while (status.Length>4 && FontAssets.MouseText.Value.MeasureString(status).X*0.64f>width-28) status=status[..^2]+"…";
        Text(status,26,_window.Bottom-46,0.64f);
        Text("本地预览；保持支持蓄力、裂隙、光束、屏障与法阵。关闭面板会停止预览。",26,_window.Bottom-24,0.6f);
        _pressed=false;
    }
    private void Edit(VfxRecipe candidate)
    {
        if (candidate.Preset.Kind is VfxKind.CurveBeam or VfxKind.ForkBeam)
        {
            var p=candidate.Options.Beam;
            float radius=Math.Max(p.Start.Length(),Math.Max(p.Control.Length(),p.End.Length()))+p.Width+p.Spread;
            candidate=candidate with { Preset=candidate.Preset with { Radius=Math.Max(candidate.Preset.Radius,radius) } };
        }
        if (!VfxRecipeCodec.Valid(candidate)) { _message="参数组合超出绘制范围，未应用。"; return; }
        var p2=candidate.Preset; var o=candidate.Options;
        if (_handle.IsActive && !_handle.Update(new VfxUpdate { Radius=p2.Radius,Primary=p2.Primary,Secondary=p2.Secondary,
            NoiseScale=p2.NoiseScale,FlowSpeed=p2.FlowSpeed,Glow=p2.Glow,Distortion=p2.Distortion,Scale=o.Scale,Intensity=o.Intensity,
            Rotation=o.Rotation,ScreenDistortion=o.ScreenDistortion,Mask=o.Mask,Layer=o.Layer,Beam=o.Beam,Animation=o.Animation,Surface=o.Surface }))
        { _message="运行中实例拒绝此参数，未应用。"; return; }
        _recipe=candidate; _message="参数已应用；播放进度保持不变。";
    }
    private void Play(bool sustained)
    {
        Stop();
        _handle=LuxVfx.Play(_recipe,Main.LocalPlayer.Center+new Vector2(300,-120),sustained);
        _message=_handle.IsActive?"预览位于玩家右上方。":"播放被拒绝，请检查参数、资源和画质预算。";
    }
    private void Slider(string id,string label,int x,ref int y,float row,int width,float value,float min,float max,Action<float> change)
    {
        Text(label+"  "+value.ToString("0.##"),x,y+2,0.67f);
        var bar=new Rectangle(x+140,y+6,Math.Max(30,width-148),12);
        Fill(bar,new Color(42,57,75));
        Fill(new(bar.X,bar.Y,(int)(bar.Width*Math.Clamp((value-min)/(max-min),0,1)),bar.Height),new Color(78,165,225));
        var hit=new Rectangle(bar.X,bar.Y-6,bar.Width,24);
        if (_pressed && hit.Contains(_mouse.ToPoint())) { _dragSlider=id; _typing=false; }
        if (_dragSlider==id && Main.mouseLeft) change(MathHelper.Lerp(min,max,Math.Clamp((_mouse.X-bar.X)/bar.Width,0,1)));
        y+=(int)row;
    }
    private void Button(Rectangle rect,string label,Action click)
    {
        bool hover=rect.Contains(_mouse.ToPoint()); Fill(rect,hover?new Color(51,92,120):new Color(33,48,68));
        while (label.Length>3 && FontAssets.MouseText.Value.MeasureString(label).X*0.68f>rect.Width-12) label=label[..^2]+"…";
        Text(label,rect.X+6,rect.Y+5,0.68f);
        if (hover && _pressed) { _pressed=false; click(); }
    }
    private void Fill(Rectangle rect,Color color) => _batch.Draw(TextureAssets.MagicPixel.Value,rect,color);
    private void Text(string text,int x,int y,float scale) => _batch.DrawString(FontAssets.MouseText.Value,text,new Vector2(x,y),Color.LightSteelBlue,0,Vector2.Zero,scale,SpriteEffects.None,0);
}
#endif
