using System.Text;
using Luxcinder.Functions.AuthoritySkill;
using LuxcinderDevTools.Reload;
using ReLogic.Content;
using ReLogic.Content.Readers;
using ReLogic.Content.Sources;
int count=0;
void Check(bool value,string label){if(!value)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
void Reject(Action action,string label){try{action();}catch{Check(true,label);return;}throw new Exception(label);}
Check(AquariusTuning.Parse("{}").LaserVolume==.6f,"omitted tuning retains defaults");
Check(AquariusTuning.Parse("{\"laservolume\":0.2,}").LaserVolume==.2f,"tuning supports case-insensitive trailing commas");
Check(AquariusTuning.Parse("\uFEFF{\"LaserVolume\":0.3}").LaserVolume==.3f,"tuning accepts UTF-8 BOM from editors");
foreach(string json in new[]{"null","{", "{\"LaserVolume\":2}","{\"GrabRadius\":0}","{\"PillarFollowSmoothing\":-1}","{\"Typo\":1}"})Reject(()=>AquariusTuning.Parse(json),"invalid tuning rejected: "+json);
AssetRepository.SetMainThread();
var fieldKeys = AquariusTuning.Fields.Select(f => f.Key).ToArray();
var propertyKeys = typeof(AquariusTuning).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Select(p => p.Name).ToArray();
Check(fieldKeys.Distinct().Count() == fieldKeys.Length && fieldKeys.Order().SequenceEqual(propertyKeys.Order()), "every editable tuning property has one validation and UI definition");
foreach (var field in AquariusTuning.Fields)
{
    string json = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, float> { [field.Key] = field.Max + 1 });
    Reject(() => AquariusTuning.Parse(json), "out of range tuning rejected: " + field.Key);
}
var multiplayer = AquariusTuning.Parse("{\"FenceRounds\":6,\"LockRaySpeed\":300,\"EffectScale\":2}");
multiplayer.PreserveGameplayFrom(new AquariusTuning());
Check(multiplayer.FenceRounds == 2 && multiplayer.LockRaySpeed == 160 && multiplayer.EffectScale == 2, "multiplayer keeps gameplay defaults but allows cosmetic preview tuning");
AquariusTuning.Attack = AquariusTuning.Current;
AquariusTuning.Current = AquariusTuning.Parse("{\"FenceRounds\":5}");
Check(AquariusTuning.Attack.FenceRounds == 2, "active attack timing remains stable after tuning replacement");
AquariusTuning.Current = new();
if (args.Contains("--tuning-only")) { Console.WriteLine($"{count} focused tuning checks passed."); return; }
var readers=new AssetReaderCollection();readers.RegisterReader(new ProbeReader(),".probe");
var original=new ReloadContentSource("Content/Test.probe",Encoding.UTF8.GetBytes("original"));
var replacement=new ReloadContentSource("Content/Test.probe",Encoding.UTF8.GetBytes("replacement"));
using(var repo=new AssetRepository(readers,new[]{original})){
 var asset=repo.Request<Probe>("Content/Test",AssetRequestMode.ImmediateLoad);var old=asset.Value;
 Check(old.Text=="original","native repository loads packaged baseline");
 repo.SetSources(new[]{replacement,original},AssetRequestMode.ImmediateLoad);
 Check(ReferenceEquals(asset,repo.Request<Probe>("Content/Test",AssetRequestMode.ImmediateLoad)),"native asset handle survives replacement");
 Check(asset.Value.Text=="replacement","existing asset handle reads new value");
 Check(old.Disposed,"replaced value is disposed by native repository");
 var current=asset.Value;
 repo.SetSources(new[]{replacement,original},AssetRequestMode.ImmediateLoad);
 Check(ReferenceEquals(current,asset.Value),"unchanged source does not reload unrelated assets");
 Reject(()=>{using var s=new MemoryStream(Encoding.UTF8.GetBytes("invalid"));using var test=repo.CreateUntracked<Probe>(s,"test.probe",AssetRequestMode.ImmediateLoad);},"invalid candidate fails preflight");
 Check(ReferenceEquals(current,asset.Value)&&!current.Disposed,"invalid preflight preserves last good value");
 repo.SetSources(new[]{original},AssetRequestMode.ImmediateLoad);Check(asset.Value.Text=="original","reset restores packaged baseline");
 Check(typeof(AssetRepository).GetProperty("_sources",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!=null,"installed ReLogic source getter is supported");
}
string root=args.Length>0?args[0]:throw new ArgumentException("Pass the Luxcinder source directory.");
Check(ShaderCompiler.ReadNoPreshaders(Path.Combine(root,"Assets/Shaders/AncientPortalTear.fxbuild.json")),
 "portal compilation preserves its no-preshader profile");
string profileTest=Path.Combine(Path.GetTempPath(),"LuxVfx-profile-"+Guid.NewGuid().ToString("N")+".json");
try
{
 Check(!ShaderCompiler.ReadNoPreshaders(profileTest),"absent shader build profile retains compiler defaults");
 File.WriteAllText(profileTest,"{\"NoPreshaders\":false}");
 Check(!ShaderCompiler.ReadNoPreshaders(profileTest),"shader profile can explicitly keep preshaders");
 foreach(string invalid in new[]{"null","[]","{\"NoPreshaders\":1}","{\"Typo\":true}"})
 {
  File.WriteAllText(profileTest,invalid);
  Reject(()=>ShaderCompiler.ReadNoPreshaders(profileTest),"invalid shader build profile rejected: "+invalid);
 }
}
finally {if(File.Exists(profileTest))File.Delete(profileTest);}
byte[] template=File.ReadAllBytes(Path.Combine(root,"Assets/Shaders/AquariusPrismBeam.xnb"));
byte[] payload={1,2,3,4,5};byte[] packed=ShaderCompiler.WrapEffect(template,payload);
Check(BitConverter.ToInt32(packed,6)==packed.Length&&packed[^5..].SequenceEqual(payload),"XNB wrapping fixes size and writes new bytecode");
Reject(()=>ShaderCompiler.WrapEffect(new byte[10],payload),"invalid XNB rejected");
var compressed=(byte[])template.Clone();compressed[5]|=0x80;Reject(()=>ShaderCompiler.WrapEffect(compressed,payload),"compressed XNB rejected");
byte[] EffectCode(byte[] xnb)
{
 using var reader=new BinaryReader(new MemoryStream(xnb));
 reader.BaseStream.Position=10;
 int readers=reader.Read7BitEncodedInt();
 for(int i=0;i<readers;i++){reader.ReadString();reader.ReadInt32();}
 if(reader.Read7BitEncodedInt()!=0)throw new InvalidDataException("Shared resources unsupported.");
 reader.Read7BitEncodedInt();
 int size=reader.ReadInt32();byte[] code=reader.ReadBytes(size);
 if(code.Length!=size)throw new InvalidDataException("Truncated effect.");
 // XNA's legacy effect envelope is optional; compare the actual FXO program.
 if(code.Length>=16&&BitConverter.ToUInt32(code,0)==0xBCF00BCF)
 {
  int offset=BitConverter.ToInt32(code,4);
  if(offset<16||offset>code.Length-4)throw new InvalidDataException("Invalid effect envelope.");
  code=code[offset..];
 }
 if(code.Length<4||BitConverter.ToUInt32(code,0)!=0xFEFF0901)throw new InvalidDataException("Invalid FXO signature.");
 return code;
}
if (args.Length > 1)
{
 Directory.CreateDirectory(args[1]);
 var sources=Directory.GetFiles(Path.Combine(root,"Assets/Shaders"),"*.fx").OrderBy(x=>x).AsEnumerable();
 if (args.Length>3 && args[2]=="--shader")
 {
  sources=sources.Where(path=>Path.GetFileNameWithoutExtension(path)==args[3]).ToArray();
  if (!sources.Any()) throw new ArgumentException("Requested shader source was not found.");
 }
 foreach (string source in sources)
 {
  string name=Path.GetFileNameWithoutExtension(source);
  string relative="Assets/Shaders/"+name;
  byte[] compiled=ShaderCompiler.Compile(root,relative+".fx",args[1],File.ReadAllBytes(Path.Combine(root,relative+".xnb")));
  File.WriteAllBytes(Path.Combine(args[1],name+".xnb"),compiled);
  Check(compiled.Length>200&&BitConverter.ToInt32(compiled,6)==compiled.Length,"fxc compiles and wraps "+name);
  Check(EffectCode(compiled).SequenceEqual(EffectCode(File.ReadAllBytes(Path.Combine(root,relative+".xnb")))),"packaged XNB matches source: "+name);
 }
}
Console.WriteLine($"{count} hot reload checks passed.");
sealed class Probe(string text):IDisposable{public string Text=>text;public bool Disposed;public void Dispose()=>Disposed=true;}
sealed class ProbeReader:IAssetReader{
 public ValueTask<T> FromStream<T>(Stream stream,MainThreadCreationContext context) where T:class{
  string text=new StreamReader(stream).ReadToEnd();if(text=="invalid")throw new InvalidDataException("bad candidate");
  return ValueTask.FromResult((T)(object)new Probe(text));
 }
}
