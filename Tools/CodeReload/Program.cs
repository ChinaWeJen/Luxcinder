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
    WaitForStatus(1, false, "Source declarations changed", rebuildRequired: true);
    if ((int)method.Invoke(null, null) != 2) throw new Exception("A structural edit replaced the current method.");
    SetProbe("3");
    File.WriteAllText(auxiliaryPath, File.ReadAllText(auxiliaryPath)
        .Replace("=> 30", "=> 40").Replace("return 50", "return 60")
        .Replace("index + 70", "index + 80").Replace("=> 90", "=> 100").TrimEnd() + "\n\n");
    Apply(2);
    if ((int)method.Invoke(null, null) != 3) throw new Exception("Second Luxcinder method update did not execute.");
    var type = auxiliary.DeclaringType;
    if ((int)type.GetProperty("Computed", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) != 40 ||
        (int)type.GetProperty("Block", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) != 60)
        throw new Exception("Property updates did not execute.");
    var memberProbe = assembly.GetType("MemberProbe");
    var instance = Activator.CreateInstance(memberProbe);
    if ((int)memberProbe.GetProperty("Item").GetValue(instance, new object[] { 3 }) != 83 ||
        (int)memberProbe.GetMethod("op_Addition").Invoke(null, new[] { instance, instance }) != 100)
        throw new Exception("Indexer or operator updates did not execute.");
    Console.WriteLine("PASS structural rebuild detection and live property, indexer and operator updates.");

    string added = Path.Combine(folder, "Sources", "Added.cs");
    File.WriteAllText(added, "internal class Added {}");
    WaitForStatus(2, false, "Added:", rebuildRequired: true);
    File.Delete(added);
    WaitForStatus(2, true, "没有方法体变化");
    File.Delete(auxiliaryPath);
    WaitForStatus(2, false, "Removed:", rebuildRequired: true);
    Console.WriteLine("PASS added and removed source files trigger the rebuild path.");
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

    void WaitForStatus(int expected, bool ok, string diagnostic, DateTime after = default, bool rebuildRequired = false)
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
                    rebuildRequired == (status.RootElement.TryGetProperty("rebuildRequired", out var rebuild) && rebuild.GetBoolean()) &&
                    status.RootElement.GetProperty("message").GetString().Contains(diagnostic) &&
                    File.GetLastWriteTimeUtc(statusPath) > after)
                    return;
            }
            Thread.Sleep(100);
        }
        throw new Exception($"Timed out waiting for compiler status {expected} (ok={ok}): {last}");
    }
}
if (args.Length is not (4 or 6) || args[0] != "watch")
    throw new ArgumentException("watch requires response-file, project-root and session-directory, with optional test source directory and replaced source path");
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
using var worker = System.Diagnostics.Process.GetCurrentProcess();
WriteJson("baseline.json", new { mvid, dll, pdb, process = Environment.ProcessId, startedUtc = worker.StartTime.ToUniversalTime() });
int generation = 0;
var pending = new HashSet<string>();
string ackPath = Path.Combine(session, "ack.json");
var watchedPaths = stamps.Keys.Select(Path.GetFullPath).ToHashSet(
    OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
var sourceFiles = new SourceInventory(root, watchedPaths,
    args.Length == 6 ? Path.GetFullPath(args[4]) : null, args.Length == 6 ? Path.GetFullPath(args[5]) : null);
string lastInventoryChange = "";
using var sourceChanged = new AutoResetEvent(false);
using var watcher = new FileSystemWatcher(root, "*.cs")
{
    IncludeSubdirectories = true,
    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
};
void Signal(string path)
{
    if (watchedPaths.Contains(Path.GetFullPath(path)) || sourceFiles.Includes(path)) sourceChanged.Set();
}
watcher.Changed += (_, change) => Signal(change.FullPath);
watcher.Created += (_, change) => Signal(change.FullPath);
watcher.Deleted += (_, change) => Signal(change.FullPath);
watcher.Renamed += (_, change) => { Signal(change.OldFullPath); Signal(change.FullPath); };
watcher.Error += (_, _) => sourceChanged.Set();
watcher.EnableRaisingEvents = true;
int acknowledgedGeneration = 0;
bool scan = true;
Console.WriteLine($"Baseline ready: {mvid}. Package this DLL with -eac, then keep this process running.");
while (true)
{
    // Do not advance until the game acknowledges this exact delta.
    if (acknowledgedGeneration < generation)
    {
        using var ack = File.Exists(ackPath) ? ReadSharedJson(ackPath) : null;
        if (ack == null || ack.RootElement.GetProperty("generation").GetInt32() != generation)
        {
            Thread.Sleep(75);
            continue;
        }
        if (!ack.RootElement.GetProperty("ok").GetBoolean()) { Console.WriteLine("Runtime rejected delta. Restart the code session with a fresh baseline."); break; }
        acknowledgedGeneration = generation;
        scan = true;
    }

    if (!scan && sourceChanged.WaitOne(2000))
    {
        // Editors can produce several writes or replace the file during a single save.
        var debounce = System.Diagnostics.Stopwatch.StartNew();
        while (sourceChanged.WaitOne(100) && debounce.ElapsedMilliseconds < 350) { }
    }
    scan = false;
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
    string inventoryChange = sourceFiles.FindChanges();
    if (inventoryChange != lastInventoryChange)
    {
        lastInventoryChange = inventoryChange;
        sourceSaved = true;
    }
    // Keep rejected edits pending so fixing one file retries the whole batch.
    if (!sourceSaved) continue;
    DateTime detectedUtc = DateTime.UtcNow;
    try
    {
        if (inventoryChange.Length != 0) throw new RebuildRequiredException(inventoryChange);
        var next = compilation;
        var pairs = new List<(SyntaxTree Old, SyntaxTree New)>();
        foreach (var old in compilation.SyntaxTrees.Where(t => pending.Contains(t.FilePath)))
        {
            var tree = ReadTree(old.FilePath, parsed.ParseOptions);
            var error = tree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
            if (error != null) throw new InvalidOperationException(error.ToString());
            if (!SameShape(old, tree)) throw new RebuildRequiredException("Source declarations changed: " + old.FilePath);
            pairs.Add((old, tree)); next = next.ReplaceSyntaxTree(old, tree);
        }
        var edits = new List<SemanticEdit>();
        foreach (var pair in pairs)
        {
            var oldMethods = ReloadableMembers(pair.Old).ToArray();
            var newMethods = ReloadableMembers(pair.New).ToArray();
            var oldModel = compilation.GetSemanticModel(pair.Old);
            var newModel = next.GetSemanticModel(pair.New);
            for (int i = 0; i < oldMethods.Length; i++)
            {
                if (SameTokens(oldMethods[i], newMethods[i])) continue;
                IMethodSymbol oldMethod = GetMethod(oldModel, oldMethods[i]);
                IMethodSymbol newMethod = GetMethod(newModel, newMethods[i]);
                if (oldMethod.IsAsync || newMethod.IsAsync ||
                    oldMethods[i].DescendantNodes().Concat(newMethods[i].DescendantNodes()).Any(n => n is AnonymousFunctionExpressionSyntax or YieldStatementSyntax or LocalFunctionStatementSyntax) ||
                    newMethod.Name is "Load" or "Unload" or "SetStaticDefaults" or "PostSetupContent" or "SetupContent" or "AddRecipes" or "PostAddRecipes" or "AddRecipeGroups")
                    throw new RebuildRequiredException($"Method requires a fresh mod load: {newMethod.ToDisplayString()}");
                edits.Add(new SemanticEdit(SemanticEditKind.Update, oldMethod, newMethod, syntaxMap: null, preserveLocalVariables: false));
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
            DateTime savedUtc = pending.Select(path => stamps[path]).Where(stamp => stamp.Year > 1601).DefaultIfEmpty(detectedUtc).Max();
            DateTime emittedUtc = DateTime.UtcNow;
            WriteJson("delta.json", new { mvid, generation = nextGeneration, savedUtc, detectedUtc, emittedUtc, methods = edits.Count });
            generation = nextGeneration;
            baseline = result.Baseline;
            Console.WriteLine($"Delta {generation}: {edits.Count} method(s), save-to-detect ≈ {(detectedUtc - savedUtc).TotalMilliseconds:F0} ms, detect-to-emit {(emittedUtc - detectedUtc).TotalMilliseconds:F0} ms; awaiting game acknowledgement.");
        }
        compilation = next;
        pending.Clear();
        WriteJson("status.json", new { ok = true, message = edits.Count > 0 ? $"差量 {generation} 已生成，等待游戏应用" : "没有方法体变化", generation });
    }
    catch (RebuildRequiredException ex)
    {
        WriteJson("status.json", new { ok = false, rebuildRequired = true, message = ex.Message, generation });
        Console.WriteLine(ex.Message);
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
    var oldRoot = a.GetRoot();
    var newRoot = b.GetRoot();
    return SameTokens(stripper.Visit(oldRoot), stripper.Visit(newRoot)) &&
        ActiveDirectives(oldRoot).SequenceEqual(ActiveDirectives(newRoot));
}

static bool SameTokens(SyntaxNode a, SyntaxNode b) =>
    a.DescendantTokens().Select(token => (token.RawKind, token.Text, token.IsMissing))
        .SequenceEqual(b.DescendantTokens().Select(token => (token.RawKind, token.Text, token.IsMissing)));

static IEnumerable<string> ActiveDirectives(SyntaxNode root) => root.DescendantTrivia(descendIntoTrivia: true)
    .Where(trivia => trivia.HasStructure && trivia.GetStructure() is DirectiveTriviaSyntax { IsActive: true })
    .Select(trivia => trivia.ToString().Trim());
static IEnumerable<SyntaxNode> ReloadableMembers(SyntaxTree tree) => tree.GetRoot().DescendantNodes().Where(node =>
    node is MethodDeclarationSyntax or OperatorDeclarationSyntax or ConversionOperatorDeclarationSyntax or
        AccessorDeclarationSyntax { Body: not null } or AccessorDeclarationSyntax { ExpressionBody: not null } or
        PropertyDeclarationSyntax { ExpressionBody: not null } or IndexerDeclarationSyntax { ExpressionBody: not null });

static IMethodSymbol GetMethod(SemanticModel model, SyntaxNode node) => model.GetDeclaredSymbol(node) switch
{
    IMethodSymbol method => method,
    IPropertySymbol property => property.GetMethod,
    _ => throw new RebuildRequiredException("Could not resolve the edited member: " + node.GetLocation().GetLineSpan())
};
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

    public override SyntaxNode VisitOperatorDeclaration(OperatorDeclarationSyntax node)
        => node.WithBody(null).WithExpressionBody(null).WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));

    public override SyntaxNode VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node)
        => node.WithBody(null).WithExpressionBody(null).WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));

    public override SyntaxNode VisitAccessorDeclaration(AccessorDeclarationSyntax node)
        => node.Body == null && node.ExpressionBody == null ? node :
            node.WithBody(SyntaxFactory.Block()).WithExpressionBody(null).WithSemicolonToken(default);

    public override SyntaxNode VisitPropertyDeclaration(PropertyDeclarationSyntax node)
        => node.ExpressionBody == null ? base.VisitPropertyDeclaration(node) :
            node.WithExpressionBody(SyntaxFactory.ArrowExpressionClause(SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)));

    public override SyntaxNode VisitIndexerDeclaration(IndexerDeclarationSyntax node)
        => node.ExpressionBody == null ? base.VisitIndexerDeclaration(node) :
            node.WithExpressionBody(SyntaxFactory.ArrowExpressionClause(SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)));
}

sealed class RebuildRequiredException(string message) : Exception(message);
