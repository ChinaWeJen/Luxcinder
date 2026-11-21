using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.Vfx;

/// <summary>Portable resource-free definition. SpriteAsset is a mod asset path; textures are borrowed at playback.</summary>
public sealed record VfxRecipe(string Name,VfxPreset Preset,VfxOptions Options,string SpriteAsset=null);

public static class VfxCatalog
{
    public static string[] Names => new[]{"impact","charge","rift","beam","fork","dissolve","reassemble","barrier","sigil","plasma","voidrift","sunburst"};
    public static bool TryGet(string name,out VfxRecipe recipe)
    {
        recipe=null;
        VfxPreset preset;
        var options=new VfxOptions();
        switch (name?.ToLowerInvariant())
        {
            case "impact": preset=VfxPresets.AbyssImpact; break;
            case "charge": preset=VfxPresets.AetherCharge; break;
            case "rift": preset=VfxPresets.SpatialRift; break;
            case "beam": preset=VfxPresets.ArcBeam; options=options with { Beam=new(new(-150,40),new(0,-120),new(150,40),10,0) }; break;
            case "fork": preset=VfxPresets.ForkedLightning; options=options with { Beam=new(new(-150,40),new(0,-120),new(150,40),10,75) }; break;
            case "dissolve": preset=VfxPresets.PhaseDissolve; break;
            case "reassemble": preset=VfxPresets.PhaseDissolve with { Kind=VfxKind.Reassemble }; break;
            case "barrier": preset=VfxPresets.PrismaticBarrier; options=options with { Surface=VfxSurfaces.PrismaticGlass }; break;
            case "sigil": preset=VfxPresets.ArcaneSigil; options=options with { Surface=VfxSurfaces.ArcaneGold }; break;
            case "plasma": preset=VfxPresets.AetherCharge with { Primary=new Color(255,140,45),Secondary=new Color(210,45,85),NoiseScale=1.6f,FlowSpeed=.75f };
                options=options with { Surface=VfxSurfaces.MoltenPlasma }; break;
            case "voidrift": preset=VfxPresets.SpatialRift with { Primary=new Color(140,90,230),Secondary=new Color(60,100,180),FlowSpeed=.65f };
                options=options with { Surface=VfxSurfaces.VoidEnergy }; break;
            case "sunburst": preset=VfxPresets.AbyssImpact with { Primary=new Color(255,195,80),Secondary=new Color(255,95,40),Glow=.8f };
                options=options with { Surface=VfxSurfaces.ArcaneGold }; break;
            default: return false;
        }
        bool sprite=preset.Kind is VfxKind.Dissolve or VfxKind.Reassemble;
        // Item_1 is a static atlas-free vanilla pickaxe. Its actual bounds are resolved at playback.
        if (sprite) options=options with { SpriteSize=new Vector2(96) };
        recipe=new(name.ToLowerInvariant(),preset,options,sprite?"Terraria/Images/Item_1":null); return true;
    }
}

public static class VfxRecipeCodec
{
    public const int SchemaVersion=1;
    public const int MaximumBytes=65536;
    private sealed record Document(int SchemaVersion,VfxRecipe Recipe);
    private static readonly JsonSerializerOptions Json=CreateOptions();
    private static JsonSerializerOptions CreateOptions()
    {
        var options=new JsonSerializerOptions { PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true,
            UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=16 };
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues:false));
        options.Converters.Add(new VectorConverter()); options.Converters.Add(new ColorConverter());
        options.Converters.Add(new RectangleConverter()); options.Converters.Add(new CurveConverter());
        return options;
    }
    public static string Encode(VfxRecipe recipe)
    {
        if (!Valid(recipe)) throw new ArgumentException("Invalid VFX recipe.");
        return JsonSerializer.Serialize(new Document(SchemaVersion,recipe),Json);
    }
    public static bool TryDecode(string json,out VfxRecipe recipe,out string error)
    {
        recipe=null; error=null;
        if (json==null || json.Length>MaximumBytes || Encoding.UTF8.GetByteCount(json)>MaximumBytes)
        { error="Preset exceeds the 64 KiB limit."; return false; }
        try
        {
            using var parsed=JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth=16 });
            if (DuplicateProperties(parsed.RootElement)) throw new JsonException("Duplicate preset fields are not allowed.");
            Document data=JsonSerializer.Deserialize<Document>(json,Json);
            if (data==null || data.SchemaVersion!=SchemaVersion) { error="Unsupported preset schema version."; return false; }
            if (!Valid(data.Recipe)) { error="Preset values are invalid or outside playback limits."; return false; }
            recipe=data.Recipe; return true;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or OverflowException or NotSupportedException)
        { error="Invalid preset JSON: "+ex.Message; return false; }
    }
    private static bool DuplicateProperties(JsonElement node)
    {
        if (node.ValueKind==JsonValueKind.Object)
        {
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in node.EnumerateObject()) if (!names.Add(property.Name) || DuplicateProperties(property.Value)) return true;
        }
        else if (node.ValueKind==JsonValueKind.Array) foreach (var value in node.EnumerateArray()) if (DuplicateProperties(value)) return true;
        return false;
    }
    internal static bool Valid(VfxRecipe recipe)
    {
        if (recipe==null || string.IsNullOrWhiteSpace(recipe.Name) || recipe.Name.Length>64 || recipe.Name.Any(char.IsControl)
            || !VfxMath.Valid(recipe.Preset,Vector2.Zero,recipe.Options,requireTexture:false)) return false;
        bool sprite=recipe.Preset.Kind is VfxKind.Dissolve or VfxKind.Reassemble;
        string path=recipe.SpriteAsset;
        return !sprite && path==null || path!=null && path.Length<=240 && !path.Split('/').Any(p=>p is "" or "." or "..")
            && Regex.IsMatch(path,@"^[A-Za-z0-9_]+/[A-Za-z0-9_./-]+$");
    }
    private static float[] Floats(ref Utf8JsonReader reader,int count)
    {
        var values=JsonSerializer.Deserialize<float[]>(ref reader);
        if (values==null || values.Length!=count || values.Any(v=>!float.IsFinite(v))) throw new JsonException("Invalid numeric tuple.");
        return values;
    }
    private sealed class VectorConverter : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o) { var a=Floats(ref r,2); return new(a[0],a[1]); }
        public override void Write(Utf8JsonWriter w,Vector2 v,JsonSerializerOptions o) { w.WriteStartArray(); w.WriteNumberValue(v.X); w.WriteNumberValue(v.Y); w.WriteEndArray(); }
    }
    private sealed class ColorConverter : JsonConverter<Color>
    {
        public override Color Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o)
        { var a=Floats(ref r,4); if (a.Any(v=>v<0 || v>255 || v!=(int)v)) throw new JsonException("Colors require four bytes."); return new((int)a[0],(int)a[1],(int)a[2],(int)a[3]); }
        public override void Write(Utf8JsonWriter w,Color v,JsonSerializerOptions o) { w.WriteStartArray(); w.WriteNumberValue(v.R); w.WriteNumberValue(v.G); w.WriteNumberValue(v.B); w.WriteNumberValue(v.A); w.WriteEndArray(); }
    }
    private sealed class RectangleConverter : JsonConverter<Rectangle>
    {
        public override Rectangle Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o)
        {
            var a=JsonSerializer.Deserialize<int[]>(ref r); if (a==null || a.Length!=4) throw new JsonException("Rectangle requires four integers.");
            return new(a[0],a[1],a[2],a[3]);
        }
        public override void Write(Utf8JsonWriter w,Rectangle v,JsonSerializerOptions o) { w.WriteStartArray(); w.WriteNumberValue(v.X); w.WriteNumberValue(v.Y); w.WriteNumberValue(v.Width); w.WriteNumberValue(v.Height); w.WriteEndArray(); }
    }
    private sealed class CurveConverter : JsonConverter<VfxCurve>
    {
        private sealed record CurveData(VfxEase Ease,VfxKeyframe[] Keys);
        public override VfxCurve Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o)
        { var data=JsonSerializer.Deserialize<CurveData>(ref r,o); if (data==null) throw new JsonException("Missing curve."); return new(data.Ease,data.Keys); }
        public override void Write(Utf8JsonWriter w,VfxCurve v,JsonSerializerOptions o) => JsonSerializer.Serialize(w,new CurveData(v.Ease,v.Keys.ToArray()),o);
    }
}

/// <summary>Atomic preset persistence. Only simple names are accepted; malformed files never replace live state.</summary>
public sealed class VfxRecipeStore
{
    private readonly string _directory;
    public VfxRecipeStore(string directory) => _directory=Path.GetFullPath(directory);
    public string[] List() => !Directory.Exists(_directory) ? Array.Empty<string>() : Directory.EnumerateFiles(_directory,"*.json")
        .Select(Path.GetFileNameWithoutExtension).Where(SafeName).OrderBy(n=>n,StringComparer.Ordinal).Take(128).ToArray();
    private static bool SafeName(string name) => name!=null && Regex.IsMatch(name,@"\A[A-Za-z0-9_-]{1,48}\z");
    public bool TrySave(string name,VfxRecipe recipe,out string error)
    {
        error=null; string temporary=null;
        if (!SafeName(name)) { error="Use 1..48 letters, digits, underscores or hyphens for the file name."; return false; }
        try
        {
            string json=VfxRecipeCodec.Encode(recipe);
            Directory.CreateDirectory(_directory);
            string destination=Path.Combine(_directory,name+".json");
            if (!File.Exists(destination) && List().Length>=128) { error="The preset folder already contains 128 entries."; return false; }
            temporary=Path.Combine(_directory,"."+Guid.NewGuid().ToString("N")+".tmp");
            File.WriteAllText(temporary,json,new UTF8Encoding(false));
            File.Move(temporary,destination,true); return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { error=ex.Message; return false; }
        finally { if (temporary!=null && File.Exists(temporary)) try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }
    public bool TryLoad(string name,out VfxRecipe recipe,out string error)
    {
        recipe=null; error=null;
        if (!SafeName(name)) { error="Invalid preset file name."; return false; }
        try
        {
            string path=Path.Combine(_directory,name+".json");
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if (file.Length>VfxRecipeCodec.MaximumBytes) { error="Preset exceeds the 64 KiB limit."; return false; }
            using var reader=new StreamReader(file,Encoding.UTF8,true);
            return VfxRecipeCodec.TryDecode(reader.ReadToEnd(),out recipe,out error);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { error=ex.Message; return false; }
    }
}
