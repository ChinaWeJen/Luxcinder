using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;

if (args.Length == 0) throw new ArgumentException("probe | watch <response-file> <project-root> <session-directory>");
if (args[0] == "probe") { Probe(); return; }
if (args[0] == "verify-session")
{
    string folder = Path.GetFullPath(args[1]);
    var context = new System.Runtime.Loader.AssemblyLoadContext("LuxcinderDeltaCheck", isCollectible: true);
    using var pe = File.OpenRead(Path.Combine(folder, "Luxcinder.dll"));
    using var probeSymbols = File.OpenRead(Path.Combine(folder, "Luxcinder.pdb"));
    var assembly = context.LoadFromStream(pe, probeSymbols);
    var method = assembly.GetType("Luxcinder.DevelopmentBridge.CodeReloadProbe").GetMethod("Value", BindingFlags.NonPublic | BindingFlags.Static);
    var auxiliary = assembly.GetType("AuxiliaryProbe").GetMethod("Value", BindingFlags.NonPublic | BindingFlags.Static);
    if ((int)method.Invoke(null, null) != 1) throw new Exception("Unexpected probe baseline.");
    string probePath = Path.Combine(folder, "Probe.cs");
    string statusPath = Path.Combine(folder, "status.json");
    string source = File.ReadAllText(probePath);
    void SetProbe(string body) => File.WriteAllText(probePath, source.Replace("Value() => 1", "Value() => " + body));

    SetProbe("MissingName");
    WaitForStatus(0, false, "CS0103");
    if ((int)method.Invoke(null, null) != 1) throw new Exception("An invalid edit replaced the baseline.");

    string auxiliaryPath = Path.Combine(folder, "Auxiliary.cs");
    DateTime rejectedAt = File.GetLastWriteTimeUtc(statusPath);
    File.WriteAllText(auxiliaryPath, File.ReadAllText(auxiliaryPath).Replace("=> 10", "=> 20"));
    WaitForStatus(0, false, "CS0103", rejectedAt);
    SetProbe("2");
    Apply(1);
    if ((int)method.Invoke(null, null) != 2 || (int)auxiliary.Invoke(null, null) != 20)
        throw new Exception("A save made during the compile error was lost.");
    Console.WriteLine("PASS compile errors preserve the loaded methods and retry all pending source edits.");

    File.WriteAllText(probePath, source.Replace("Value() => 1;", "Value() => 2;\n    internal static int NewField;"));
    WaitForStatus(1, false, "Only existing ordinary method bodies");
    if ((int)method.Invoke(null, null) != 2) throw new Exception("A structural edit replaced the current method.");
    SetProbe("3");
    Apply(2);
    if ((int)method.Invoke(null, null) != 3) throw new Exception("Second Luxcinder method update did not execute.");
    Console.WriteLine("PASS structural rejection and two acknowledged updates to the full Luxcinder assembly.");
    return;

    void Apply(int expected)
    {
        WaitForStatus(expected, true, "");
        using var manifest = ReadSharedJson(Path.Combine(folder, "delta.json"));
        if (manifest.RootElement.GetProperty("generation").GetInt32() != expected ||
            manifest.RootElement.GetProperty("mvid").GetGuid() != assembly.ManifestModule.ModuleVersionId)
            throw new Exception("The emitted delta did not match the expected generation or MVID.");

        MetadataUpdater.ApplyUpdate(assembly, File.ReadAllBytes(Path.Combine(folder, $"{expected}.metadata")),
            File.ReadAllBytes(Path.Combine(folder, $"{expected}.il")), File.ReadAllBytes(Path.Combine(folder, $"{expected}.pdb")));
        string ack = Path.Combine(folder, "ack.json");
        File.WriteAllText(ack + ".tmp", JsonSerializer.Serialize(new { generation = expected, ok = true }));
        File.Move(ack + ".tmp", ack, true);
    }

    void WaitForStatus(int expected, bool ok, string diagnostic, DateTime after = default)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(45);
        string last = "";
        while (DateTime.UtcNow < deadline)
        {
            using var status = ReadSharedJson(statusPath);
            if (status != null)
            {
                last = status.RootElement.GetRawText();
                if (status.RootElement.GetProperty("generation").GetInt32() == expected &&
                    status.RootElement.GetProperty("ok").GetBoolean() == ok &&
                    status.RootElement.GetProperty("message").GetString().Contains(diagnostic) &&
                    File.GetLastWriteTimeUtc(statusPath) > after)
                    return;
            }
            Thread.Sleep(100);
        }
        throw new Exception($"Timed out waiting for compiler status {expected} (ok={ok}): {last}");
    }
}
if (args.Length != 4 || args[0] != "watch") throw new ArgumentException("watch requires response-file, project-root and session-directory");
Console.OutputEncoding = Encoding.UTF8;
string root = Path.GetFullPath(args[2]), session = Path.GetFullPath(args[3]);
Directory.CreateDirectory(session);
var parsed = CSharpCommandLineParser.Default.Parse(File.ReadAllLines(args[1]), root, null);
if (parsed.Errors.Any(d => d.Severity == DiagnosticSeverity.Error)) throw new Exception(string.Join("\n", parsed.Errors));
var stamps = parsed.SourceFiles.ToDictionary(s => s.Path, s => File.GetLastWriteTimeUtc(s.Path));
var trees = parsed.SourceFiles.Select(s => ReadTree(s.Path, parsed.ParseOptions)).ToArray();
var references = parsed.MetadataReferences.Select(r => MetadataReference.CreateFromFile(
    Path.IsPathRooted(r.Reference) ? r.Reference : Path.Combine(root, r.Reference), r.Properties)).ToArray();
var compilation = CSharpCompilation.Create("Luxcinder", trees, references,
    parsed.CompilationOptions.WithOptimizationLevel(OptimizationLevel.Debug));
string dll = Path.Combine(session, "Luxcinder.dll"), pdb = Path.Combine(session, "Luxcinder.pdb");
using var image = new MemoryStream(); using var symbols = new MemoryStream();
var emitted = compilation.Emit(image, symbols, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
if (!emitted.Success) throw new Exception(string.Join("\n", emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
File.WriteAllBytes(dll, image.ToArray()); File.WriteAllBytes(pdb, symbols.ToArray());
using var module = ModuleMetadata.CreateFromImage(image.ToArray());
var baseline = EmitBaseline.CreateInitialBaseline(compilation, module, _ => default, _ => default, true);
Guid mvid = module.GetMetadataReader().GetGuid(module.GetMetadataReader().GetModuleDefinition().Mvid);
WriteJson("baseline.json", new { mvid, dll, pdb, process = Environment.ProcessId });
int generation = 0;
var pending = new HashSet<string>();
string ackPath = Path.Combine(session, "ack.json");
Console.WriteLine($"Baseline ready: {mvid}. Package this DLL with -eac, then keep this process running.");
while (true)
{
    Thread.Sleep(700);
    // Do not advance until the game acknowledges this exact delta.
    if (generation > 0)
    {
        using var ack = ReadSharedJson(ackPath);
        if (ack == null) continue;
        if (ack.RootElement.GetProperty("generation").GetInt32() != generation) continue;
        if (!ack.RootElement.GetProperty("ok").GetBoolean()) { Console.WriteLine("Runtime rejected delta. Restart the code session with a fresh baseline."); break; }
    }
    bool sourceSaved = false;
    foreach (var tree in compilation.SyntaxTrees)
    {
        string path = tree.FilePath;
        DateTime stamp = File.GetLastWriteTimeUtc(path);
        if (stamp == stamps[path]) continue;
        stamps[path] = stamp;
        pending.Add(path);
        sourceSaved = true;
    }
    // Keep rejected edits pending so fixing one file retries the whole batch.
    if (!sourceSaved) continue;
    try
    {
        var next = compilation;
        var pairs = new List<(SyntaxTree Old, SyntaxTree New)>();
        foreach (var old in compilation.SyntaxTrees.Where(t => pending.Contains(t.FilePath)))
        {
            var tree = ReadTree(old.FilePath, parsed.ParseOptions);
            var error = tree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
            if (error != null) throw new InvalidOperationException(error.ToString());
            if (!SameShape(old, tree)) throw new InvalidOperationException("Only existing ordinary method bodies can change: " + old.FilePath);
            pairs.Add((old, tree)); next = next.ReplaceSyntaxTree(old, tree);
        }
        var edits = new List<SemanticEdit>();
        foreach (var pair in pairs)
        {
            var oldMethods = pair.Old.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
            var newMethods = pair.New.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
            for (int i = 0; i < oldMethods.Length; i++)
            {
                if (oldMethods[i].IsEquivalentTo(newMethods[i])) continue;
                if (oldMethods[i].Modifiers.Any(SyntaxKind.AsyncKeyword) || oldMethods[i].DescendantNodes().Concat(newMethods[i].DescendantNodes()).Any(n => n is AnonymousFunctionExpressionSyntax or YieldStatementSyntax or LocalFunctionStatementSyntax))
                    throw new InvalidOperationException("Async, iterator and lambda edits need the debugger workflow: " + newMethods[i].Identifier);
                edits.Add(new SemanticEdit(SemanticEditKind.Update,
                    compilation.GetSemanticModel(pair.Old).GetDeclaredSymbol(oldMethods[i]),
                    next.GetSemanticModel(pair.New).GetDeclaredSymbol(newMethods[i]), syntaxMap: null, preserveLocalVariables: false));
            }
        }
        if (edits.Count > 0)
        {
            using var md = new MemoryStream(); using var il = new MemoryStream(); using var pd = new MemoryStream();
            var result = next.EmitDifference(baseline, edits, _ => false, md, il, pd, default);
            if (!result.Success)
                throw new InvalidOperationException(string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
            int nextGeneration = generation + 1;
            File.WriteAllBytes(Path.Combine(session, $"{nextGeneration}.metadata"), md.ToArray());
            File.WriteAllBytes(Path.Combine(session, $"{nextGeneration}.il"), il.ToArray());
            File.WriteAllBytes(Path.Combine(session, $"{nextGeneration}.pdb"), pd.ToArray());
            WriteJson("delta.json", new { mvid, generation = nextGeneration });
            generation = nextGeneration;
            baseline = result.Baseline;
            Console.WriteLine($"Delta {generation}: {edits.Count} method(s); awaiting game acknowledgement.");
        }
        compilation = next;
        pending.Clear();
        WriteJson("status.json", new { ok = true, message = edits.Count > 0 ? $"差量 {generation} 已生成，等待游戏应用" : "没有方法体变化", generation });
    }
    catch (Exception ex)
    {
        WriteJson("status.json", new { ok = false, message = ex.Message, generation });
        Console.WriteLine(ex.Message);
    }
}

void WriteJson(string name, object value)
{
    string path = Path.Combine(session, name);
    File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value)); File.Move(path + ".tmp", path, true);
}
static SyntaxTree ReadTree(string path, CSharpParseOptions options) => CSharpSyntaxTree.ParseText(
    SourceText.From(File.ReadAllText(path), Encoding.UTF8), options, path);
static JsonDocument ReadSharedJson(string path)
{
    try
    {
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return JsonDocument.Parse(stream);
    }
    catch (IOException) { return null; }
}
static bool SameShape(SyntaxTree a, SyntaxTree b)
{
    var stripper = new BodyStripper();
    return stripper.Visit(a.GetRoot()).IsEquivalentTo(stripper.Visit(b.GetRoot()));
}
static void Probe()
{
    if (!MetadataUpdater.IsSupported) throw new InvalidOperationException("MetadataUpdater disabled. Launch with DOTNET_MODIFIABLE_ASSEMBLIES=debug and runtime support enabled.");
    var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p));
    SyntaxTree Tree(int value) => CSharpSyntaxTree.ParseText(SourceText.From($"public sealed class Sample {{ public int Value() => {value}; }}", Encoding.UTF8));
    var original = CSharpCompilation.Create("ReloadProbe", new[] { Tree(1) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Debug));
    using var pe = new MemoryStream(); using var pdb = new MemoryStream();
    var emit = original.Emit(pe, pdb, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
    if (!emit.Success) throw new Exception(string.Join("\n", emit.Diagnostics));
    var context = new System.Runtime.Loader.AssemblyLoadContext("CollectibleReloadProbe", isCollectible: true);
    pe.Position = pdb.Position = 0;
    var assembly = context.LoadFromStream(pe, pdb);
    var instance = Activator.CreateInstance(assembly.GetType("Sample"));
    var method = assembly.GetType("Sample").GetMethod("Value");
    Console.WriteLine("Before: " + method.Invoke(instance, null));
    using var module = ModuleMetadata.CreateFromImage(pe.ToArray());
    var baseline = EmitBaseline.CreateInitialBaseline(original, module, _ => default, _ => default, true);
    var next = original.ReplaceSyntaxTree(original.SyntaxTrees.Single(), Tree(2));
    IMethodSymbol Symbol(CSharpCompilation c) => (IMethodSymbol)c.GetTypeByMetadataName("Sample").GetMembers("Value").Single();
    using var md = new MemoryStream(); using var il = new MemoryStream(); using var pd = new MemoryStream();
    var delta = next.EmitDifference(baseline, new[] { new SemanticEdit(SemanticEditKind.Update, Symbol(original), Symbol(next), null, false) }, _ => false, md, il, pd, default);
    if (!delta.Success) throw new Exception(string.Join("\n", delta.Diagnostics));
    MetadataUpdater.ApplyUpdate(assembly, md.ToArray(), il.ToArray(), pd.ToArray());
    int result = (int)method.Invoke(instance, null);
    Console.WriteLine("After, same instance: " + result);
    if (result != 2) throw new Exception("Update was not executed.");
    Console.WriteLine("PASS real C# metadata delta updates an already-created instance in a collectible load context.");
    if (!SameShape(Tree(1), Tree(2)) || SameShape(Tree(1), CSharpSyntaxTree.ParseText("public sealed class Sample { public int Field; public int Value() => 2; }")))
        throw new Exception("Method-body structural guard failed.");
    Console.WriteLine("PASS structural edits are rejected while method-body edits are allowed.");
    var third = next.ReplaceSyntaxTree(next.SyntaxTrees.Single(), Tree(3));
    using var md2 = new MemoryStream(); using var il2 = new MemoryStream(); using var pd2 = new MemoryStream();
    var delta2 = third.EmitDifference(delta.Baseline, new[] { new SemanticEdit(SemanticEditKind.Update, Symbol(next), Symbol(third), null, false) }, _ => false, md2, il2, pd2, default);
    if (!delta2.Success) throw new Exception(string.Join("\n", delta2.Diagnostics));
    MetadataUpdater.ApplyUpdate(assembly, md2.ToArray(), il2.ToArray(), pd2.ToArray());
    if ((int)method.Invoke(instance, null) != 3) throw new Exception("Second generation failed.");
    Console.WriteLine("PASS sequential generations update the same live object again.");
}
sealed class BodyStripper : CSharpSyntaxRewriter
{
    public override SyntaxNode VisitMethodDeclaration(MethodDeclarationSyntax node)
        => node.WithBody(null).WithExpressionBody(null).WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
}
